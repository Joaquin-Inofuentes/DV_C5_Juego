using System.Collections.Generic;
using UnityEngine;
using Redes.Art;

namespace Redes.Maps
{
    /// <summary>
    /// Modela por codigo: junta formas biseladas en una sola malla (un solo dibujo). Todo color se busca en la
    /// tira pastel, asi el juego entero comparte la misma paleta. Cada forma puede ir pegada a un hueso.
    /// </summary>
    public class MeshKit
    {
        private readonly List<Vector3> _positions = new List<Vector3>(), _normals = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>(), _bones = new List<int>();
        private static readonly Color32 Tone = new Color32(255, 255, 255, 255);

        /// <summary>Hueso al que se pegan las formas que se agreguen desde ahora.</summary>
        public int Bone;

        private static Material _solid;
        public static Material Solid
        {
            get
            {
                if (_solid == null) _solid = Resources.Load<Material>("MapSolid");
                if (_solid.mainTexture == null) _solid.mainTexture = Pastel.Sheet;
                return _solid;
            }
        }

        private static Material _walker;
        /// <summary>Como el liso, pero las patas y los brazos se balancean (en el sombreador, sin costo de CPU).</summary>
        public static Material Walker
        {
            get
            {
                if (_walker == null) { _walker = new Material(Solid); _walker.SetFloat("_Walk", 1f); }
                return _walker;
            }
        }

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

        private void Vertex(Vector3 p, Vector3 n, int swatch, float shade)
        {
            _positions.Add(p); _normals.Add(n); _colors.Add(Tone); _bones.Add(Bone);
            _uvs.Add(Pastel.Uv(swatch, shade));
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, int swatch, float ta, float tb, float tc, float td)
        {
            int i = _positions.Count;
            Vertex(a, na, swatch, ta); Vertex(b, nb, swatch, tb); Vertex(c, nc, swatch, tc); Vertex(d, nd, swatch, td);
            _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2);
            _triangles.Add(i); _triangles.Add(i + 2); _triangles.Add(i + 3);
        }

        public MeshKit Box(Vector3 center, Vector3 size, Color color, float yaw = 0f)
        {
            float small = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            return Round(center, size, Pastel.Nearest(color), small < 0.12f ? 0f : Mathf.Min(small * 0.22f, 0.22f), Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>Caja con las aristas biseladas; las normales en el bisel la hacen ver redondeada.</summary>
        public MeshKit Round(Vector3 center, Vector3 size, int swatch, float bevel, Quaternion rotation = default, float shade = -1f)
        {
            if (rotation == default) rotation = Quaternion.identity;
            Vector3 h = size / 2f;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.98f);
            Vector3 i = h - Vector3.one * bevel;
            // shade fijo: para pisos, que no compitan en brillo con lo que esta parado encima.
            float Shade(Vector3 p) => shade >= 0f ? shade : Mathf.Clamp01(p.y / Mathf.Max(0.01f, size.y) + 0.5f);
            Vector3 World(Vector3 p) => center + rotation * p;

            // El punto de una esquina (signos sx, sy, sz) que queda en la cara del eje dado.
            Vector3 P(int axis, float sx, float sy, float sz) => new Vector3(
                sx * (axis == 0 ? h.x : i.x), sy * (axis == 1 ? h.y : i.y), sz * (axis == 2 ? h.z : i.z));
            Vector3 N(int axis, float s) => rotation * (axis == 0 ? new Vector3(s, 0f, 0f) : axis == 1 ? new Vector3(0f, s, 0f) : new Vector3(0f, 0f, s));

            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
            {
                // Se ordena para que mire hacia afuera.
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c + d) < 0f) { (b, d) = (d, b); (nb, nd) = (nd, nb); }
                Quad(World(a), World(b), World(c), World(d), na, nb, nc, nd, swatch, Shade(a), Shade(b), Shade(c), Shade(d));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                Face(P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1), N(0, s), N(0, s), N(0, s), N(0, s));
                Face(P(1, -1, s, -1), P(1, -1, s, 1), P(1, 1, s, 1), P(1, 1, s, -1), N(1, s), N(1, s), N(1, s), N(1, s));
                Face(P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s), N(2, s), N(2, s), N(2, s), N(2, s));
            }
            if (bevel <= 0.001f) return this;

            foreach (float a in new[] { -1f, 1f })
                foreach (float b in new[] { -1f, 1f })
                {
                    Face(P(0, a, b, -1), P(0, a, b, 1), P(1, a, b, 1), P(1, a, b, -1), N(0, a), N(0, a), N(1, b), N(1, b));
                    Face(P(0, a, -1, b), P(0, a, 1, b), P(2, a, 1, b), P(2, a, -1, b), N(0, a), N(0, a), N(2, b), N(2, b));
                    Face(P(1, -1, a, b), P(1, 1, a, b), P(2, 1, a, b), P(2, -1, a, b), N(1, a), N(1, a), N(2, b), N(2, b));
                    foreach (float c in new[] { -1f, 1f })
                    {
                        Vector3 x = P(0, a, b, c), y = P(1, a, b, c), z = P(2, a, b, c);
                        Face(x, y, z, z, N(0, a), N(1, b), N(2, c), N(2, c));
                    }
                }
            return this;
        }

        /// <summary>Esfera o cupula de pocos lados, achatable. from = -1 entera, 0 media.</summary>
        public MeshKit Ball(Vector3 center, Vector3 radius, int swatch, float from = -1f, int sides = 10, int rings = 6)
        {
            float low = Mathf.Asin(Mathf.Clamp(from, -1f, 1f));
            Vector3 Dir(int s, int r)
            {
                float a = s * Mathf.PI * 2f / sides, b = Mathf.Lerp(low, Mathf.PI / 2f, r / (float)rings);
                return new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
            }
            float T(Vector3 d) => Mathf.InverseLerp(Mathf.Sin(low), 1f, d.y);
            for (int s = 0; s < sides; s++)
                for (int r = 0; r < rings; r++)
                {
                    Vector3 a = Dir(s, r), b = Dir(s, r + 1), c = Dir(s + 1, r + 1), d = Dir(s + 1, r);
                    Quad(center + Vector3.Scale(a, radius), center + Vector3.Scale(b, radius), center + Vector3.Scale(c, radius), center + Vector3.Scale(d, radius),
                         a, b, c, d, swatch, T(a), T(b), T(c), T(d));
                }
            return this;
        }

        public MeshKit Cylinder(Vector3 baseCenter, float radius, float height, Color color, int sides = 10) =>
            Tube(baseCenter, baseCenter + Vector3.up * height, radius, radius, Pastel.Nearest(color), sides);

        /// <summary>Cilindro o cono entre dos puntos, con tapas.</summary>
        public MeshKit Tube(Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int swatch, int sides = 8)
        {
            Vector3 up = (to - from).normalized;
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, other = Vector3.Cross(side, up);
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides, b = (s + 1) * Mathf.PI * 2f / sides;
                Vector3 na = side * Mathf.Cos(a) + other * Mathf.Sin(a), nb = side * Mathf.Cos(b) + other * Mathf.Sin(b);
                Vector3 p = from + na * radiusFrom, q = to + na * radiusTo, r = to + nb * radiusTo, w = from + nb * radiusFrom;
                Quad(p, q, r, w, na, na, nb, nb, swatch, 0.15f, 0.95f, 0.95f, 0.15f);
                Quad(to, r, q, to, up, up, up, up, swatch, 0.9f, 0.9f, 0.9f, 0.9f);
                Quad(from, p, w, from, -up, -up, -up, -up, swatch, 0.1f, 0.1f, 0.1f, 0.1f);
            }
            return this;
        }

        /// <summary>Destruye un objeto armado con Build junto con sus mallas (Unity no las libera solas).</summary>
        public static void Dispose(GameObject go)
        {
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true)) Object.Destroy(filter.sharedMesh);
            Object.Destroy(go);
        }

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_positions.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_positions);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            return mesh;
        }

        /// <summary>Malla con huesos (un hueso por vertice). Los vertices estan en el espacio de su hueso.</summary>
        public Mesh Skinned(string name, int boneCount)
        {
            Mesh mesh = Mesh(name);
            var weights = new BoneWeight[_positions.Count];
            for (int i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = _bones[i], weight0 = 1f };
            mesh.boneWeights = weights;
            var poses = new Matrix4x4[boneCount];
            for (int i = 0; i < boneCount; i++) poses[i] = Matrix4x4.identity;
            mesh.bindposes = poses;
            return mesh;
        }

        private static Material[] _outlined;

        /// <summary>El material de siempre mas un borde oscuro: para soldados y destruibles, que se despeguen del piso.</summary>
        private static Material[] _bright;

        /// <summary>Contorno claro: los soldados se recortan contra los pisos oscuros.</summary>
        public static Material[] Bright
        {
            get
            {
                if (_bright != null && _bright[1] != null) return _bright;
                var rim = new Material(Resources.Load<Shader>("Outline"));
                rim.SetColor("_Color", new Color(1f, 0.97f, 0.86f));
                rim.SetFloat("_Width", 0.055f);
                return _bright = new[] { Solid, rim };
            }
        }

        public static Material[] Outlined
        {
            get
            {
                if (_outlined == null || _outlined[1] == null) _outlined = new[] { Solid, new Material(Resources.Load<Shader>("Outline")) };
                return _outlined;
            }
        }

        public GameObject Build(string name, Transform parent, Material material = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Mesh(name);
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
