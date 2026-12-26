using System.Collections.Generic;
using UnityEngine;

namespace Redes.Maps
{
    /// <summary>Modela por codigo: junta cajas y cilindros de colores en una sola malla (un solo dibujo).</summary>
    public class MeshKit
    {
        private readonly List<Vector3> _positions = new List<Vector3>(), _normals = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();

        private static Material _solid;
        public static Material Solid => _solid != null ? _solid : _solid = Resources.Load<Material>("MapSolid");

        private static readonly Dictionary<Color, Material> Glows = new Dictionary<Color, Material>();

        /// <summary>Material que brilla con su propio color (lava, laser, luces).</summary>
        public static Material Glow(Color color)
        {
            if (Glows.TryGetValue(color, out Material m) && m != null) return m;
            m = new Material(Solid) { color = Color.black };
            m.SetColor("_EmissionColor", color);
            Glows[color] = m;
            return m;
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color32 color)
        {
            int i = _positions.Count;
            _positions.Add(a); _positions.Add(b); _positions.Add(c); _positions.Add(d);
            for (int k = 0; k < 4; k++) { _normals.Add(normal); _colors.Add(color); }
            _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2);
            _triangles.Add(i); _triangles.Add(i + 2); _triangles.Add(i + 3);
        }

        public MeshKit Box(Vector3 center, Vector3 size, Color color, float yaw = 0f)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 x = q * new Vector3(size.x / 2f, 0f, 0f), y = new Vector3(0f, size.y / 2f, 0f), z = q * new Vector3(0f, 0f, size.z / 2f);
            Vector3 c = center;
            Quad(c - x + y - z, c - x + y + z, c + x + y + z, c + x + y - z, Vector3.up, color);
            Quad(c - x - y - z, c - x + y - z, c + x + y - z, c + x - y - z, -z.normalized, color);
            Quad(c + x - y + z, c + x + y + z, c - x + y + z, c - x - y + z, z.normalized, color);
            Quad(c - x - y + z, c - x + y + z, c - x + y - z, c - x - y - z, -x.normalized, color);
            Quad(c + x - y - z, c + x + y - z, c + x + y + z, c + x - y + z, x.normalized, color);
            return this;
        }

        public MeshKit Cylinder(Vector3 baseCenter, float radius, float height, Color color, int sides = 10)
        {
            Vector3 up = new Vector3(0f, height, 0f);
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides, b = (s + 1) * Mathf.PI * 2f / sides;
                Vector3 p = baseCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                Vector3 r = baseCenter + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * radius;
                Vector3 n = new Vector3(Mathf.Cos((a + b) / 2f), 0f, Mathf.Sin((a + b) / 2f));
                Quad(p, p + up, r + up, r, n, color);
                Quad(baseCenter + up, r + up, p + up, baseCenter + up, Vector3.up, color);
            }
            return this;
        }

        /// <summary>Destruye un objeto armado con Build junto con sus mallas (Unity no las libera solas).</summary>
        public static void Dispose(GameObject go)
        {
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true)) Object.Destroy(filter.sharedMesh);
            Object.Destroy(go);
        }

        public GameObject Build(string name, Transform parent, Material material = null)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_positions);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material != null ? material : Solid;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }
    }
}
