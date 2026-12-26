using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// La ciudad son cientos de piezas chicas y cada una es un dibujo. Al compilar WebGL se unen por material y por zona
/// (las de color liso, todas juntas con el color en los vertices). Solo cambia la copia que va al build, no la escena.
/// </summary>
public class CityMeshMerger : IProcessSceneWithReport
{
    private const float CellSize = 32f;   // zonas: la camara solo dibuja las que ve
    private const int MaxVertices = 65000;

    public int callbackOrder => 100;

    private class Part
    {
        public Material Material;
        public readonly List<Vector3> Positions = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Color32> Colors = new List<Color32>();
        public readonly List<int> Triangles = new List<int>();
    }

    /// <summary>
    /// Caminar contra la malla exacta de cada piso y adorno cuesta caro. Donde la pieza es plana o chica, una caja
    /// choca igual; lo grande e irregular conserva su malla.
    /// </summary>
    private static void SimplifyColliders(Scene scene)
    {
        int boxes = 0, kept = 0;
        foreach (var collider in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshCollider>(true)))
        {
            Mesh mesh = collider.sharedMesh;
            if (mesh == null || collider.isTrigger
                || !GameObjectUtility.AreStaticEditorFlagsSet(collider.gameObject, StaticEditorFlags.BatchingStatic)) continue;

            Vector3 size = Vector3.Scale(mesh.bounds.size, collider.transform.lossyScale);
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            float height = collider.bounds.size.y;
            bool flat = height < 0.35f, small = Mathf.Max(size.x, size.y, size.z) < 1.5f;
            if (!flat && !small) { kept++; continue; }

            var box = collider.gameObject.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;
            box.sharedMaterial = collider.sharedMaterial;
            Object.DestroyImmediate(collider);
            boxes++;
        }
        Debug.Log($"[TABLET] colisionadores: {boxes} mallas -> cajas, {kept} se conservan");
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.WebGL) return;   // en Play no se toca nada

        SimplifyColliders(scene);

        var solid = new Material(Shader.Find("Tablet/VertexColor")) { name = "City solid colors" };
        var open = new Dictionary<(Material, int, int), Part>();
        var parts = new List<Part>();
        var merged = new List<(MeshRenderer, MeshFilter)>();

        foreach (var renderer in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)))
        {
            var filter = renderer.GetComponent<MeshFilter>();
            if (!renderer.enabled || filter == null || filter.sharedMesh == null) continue;
            if (!GameObjectUtility.AreStaticEditorFlagsSet(renderer.gameObject, StaticEditorFlags.BatchingStatic)) continue;

            Mesh mesh = filter.sharedMesh;
            var materials = renderer.sharedMaterials;
            Vector3[] positions = mesh.vertices, normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            Matrix4x4 world = renderer.transform.localToWorldMatrix, forNormals = world.inverse.transpose;
            bool mirrored = world.determinant < 0f;
            Vector3 center = renderer.bounds.center;

            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                Material material = materials[sub];
                if (material == null) continue;

                bool flat = material.shader.name == "Tablet/VertexLit" && material.mainTexture == null
                            && material.GetColor("_EmissionColor").maxColorComponent <= 0f;
                Material target = flat ? solid : material;
                Color32 color = flat ? (Color32)material.color : new Color32(255, 255, 255, 255);

                var key = (target, Mathf.FloorToInt(center.x / CellSize), Mathf.FloorToInt(center.z / CellSize));
                int[] triangles = mesh.GetTriangles(sub);
                if (!open.TryGetValue(key, out Part part) || part.Positions.Count + triangles.Length > MaxVertices)
                {
                    open[key] = part = new Part { Material = target };
                    parts.Add(part);
                }

                var remap = new Dictionary<int, int>();
                for (int i = 0; i < triangles.Length; i += 3)
                    for (int corner = 0; corner < 3; corner++)
                    {
                        // Una pieza espejada (escala negativa) necesita el orden de los triangulos invertido.
                        int source = triangles[i + (mirrored ? (3 - corner) % 3 : corner)];
                        if (!remap.TryGetValue(source, out int index))
                        {
                            remap[source] = index = part.Positions.Count;
                            part.Positions.Add(world.MultiplyPoint3x4(positions[source]));
                            part.Normals.Add(normals.Length > 0 ? forNormals.MultiplyVector(normals[source]).normalized : Vector3.up);
                            part.Uvs.Add(uvs.Length > 0 ? uvs[source] : Vector2.zero);
                            part.Colors.Add(color);
                        }
                        part.Triangles.Add(index);
                    }
            }
            merged.Add((renderer, filter));
        }

        var root = new GameObject("[City merged]");
        SceneManager.MoveGameObjectToScene(root, scene);
        foreach (Part part in parts)
        {
            var mesh = new Mesh { name = "City " + part.Material.name };
            mesh.SetVertices(part.Positions);
            mesh.SetNormals(part.Normals);
            mesh.SetUVs(0, part.Uvs);
            mesh.SetColors(part.Colors);
            mesh.SetTriangles(part.Triangles, 0);

            var go = new GameObject(mesh.name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = part.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // Los objetos quedan (tienen los colisionadores); solo dejan de dibujarse por separado.
        foreach (var (renderer, filter) in merged)
        {
            Object.DestroyImmediate(renderer);
            Object.DestroyImmediate(filter);
        }

        Debug.Log($"[TABLET] ciudad unida: {merged.Count} piezas -> {parts.Count} mallas");
    }
}
