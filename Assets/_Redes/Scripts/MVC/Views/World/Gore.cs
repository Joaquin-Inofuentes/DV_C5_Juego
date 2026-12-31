using System.Collections.Generic;
using Redes.Art;
using Redes.Maps;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// MVC - VIEW. Piezas que vuelan: cabeza, brazos y piernas de un enemigo que cae, gotas de sangre con su mancha
    /// en el piso y el escupitajo. Solo adorno: cada equipo simula las suyas y siempre se reciclan las mismas.
    /// </summary>
    public class Gore : MonoBehaviour
    {
        private class Piece
        {
            public Transform Body;
            public Vector3 Velocity, Spin, From, To;
            public float Born, Life, Floor;
            public bool Flying, Arc, Stains;
        }

        private const int Max = 140;
        private static readonly Color Blood = new Color(0.75f, 0.02f, 0.04f);
        private static readonly Dictionary<Color, Material> Paints = new Dictionary<Color, Material>();
        private static Mesh _cube;
        private static Gore _instance;
        private readonly Piece[] _pieces = new Piece[Max];
        private int _next;

        private static Gore I => _instance != null ? _instance : _instance = new GameObject("[Gore]").AddComponent<Gore>();

        /// <summary>El enemigo se desarma: cabeza, dos brazos, dos piernas y un reguero de sangre.</summary>
        public static void Burst(Vector3 at, Color skin, float size)
        {
            Color cloth = Color.Lerp(skin, new Color(0.15f, 0.15f, 0.22f), 0.55f);
            Gore g = I;
            g.Throw(at + Vector3.up * 2.4f * size, Vector3.one * 0.55f * size, skin, 1.3f);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Throw(at + new Vector3(s * 0.5f * size, 1.7f * size, 0f), new Vector3(0.22f, 0.8f, 0.22f) * size, skin, 1f);
                g.Throw(at + new Vector3(s * 0.25f * size, 0.7f * size, 0f), new Vector3(0.28f, 0.85f, 0.28f) * size, cloth, 0.85f);
            }
            for (int i = 0; i < 12; i++) g.Throw(at + Vector3.up * (1.2f + Random.value) * size, Vector3.one * Random.Range(0.1f, 0.24f) * size, Blood, 1.2f, true);
        }

        /// <summary>Un escupitajo que va en arco desde la boca hasta donde cae.</summary>
        public static void Spit(Vector3 from, Vector3 to, Color color)
        {
            Piece p = I.Take(Vector3.one * 0.55f, color);
            p.From = from;
            p.To = to;
            p.Arc = true;
            p.Life = 0.45f;
            p.Body.position = from;
        }

        private Piece Take(Vector3 size, Color color)
        {
            Piece p = _pieces[_next] ?? (_pieces[_next] = Make());
            _next = (_next + 1) % Max;
            p.Body.gameObject.SetActive(true);
            p.Body.localScale = size;
            p.Body.rotation = Random.rotation;
            p.Body.GetComponent<MeshRenderer>().sharedMaterial = Paint(color);
            p.Born = Time.time;
            p.Flying = true;
            p.Arc = p.Stains = false;
            return p;
        }

        private void Throw(Vector3 from, Vector3 size, Color color, float force, bool stains = false)
        {
            Piece p = Take(size, color);
            p.Body.position = from;
            Vector2 side = Random.insideUnitCircle * 6f * force;
            p.Velocity = new Vector3(side.x, Random.Range(5f, 10f) * force, side.y);
            p.Spin = Random.insideUnitSphere * 720f;
            p.Life = stains ? Random.Range(1.6f, 2.6f) : 2.2f;
            p.Floor = 0.08f;
            p.Stains = stains;
        }

        private Piece Make()
        {
            var go = new GameObject("Piece", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            if (_cube == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cube = temp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temp);
            }
            go.GetComponent<MeshFilter>().sharedMesh = _cube;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return new Piece { Body = go.transform };
        }

        private static Material Paint(Color color)
        {
            if (!Paints.TryGetValue(color, out Material material) || material == null) Paints[color] = material = MeshKit.Glow(color);
            return material;
        }

        private void Update()
        {
            float delta = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (Piece p in _pieces)
            {
                if (p == null || !p.Body.gameObject.activeSelf) continue;
                float age = Time.time - p.Born;
                if (age >= p.Life) { p.Body.gameObject.SetActive(false); continue; }
                if (p.Arc)
                {
                    float k = age / p.Life;
                    p.Body.position = Vector3.Lerp(p.From, p.To, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2f;
                    continue;
                }
                if (!p.Flying) continue;
                p.Velocity.y -= 24f * delta;
                Vector3 at = p.Body.position + p.Velocity * delta;
                p.Body.Rotate(p.Spin * delta, Space.World);
                if (at.y <= p.Floor)
                {
                    at.y = p.Floor;
                    if (p.Stains)   // la gota queda como mancha
                    {
                        p.Flying = false;
                        p.Body.rotation = Quaternion.identity;
                        float wide = p.Body.localScale.x * 3f;
                        p.Body.localScale = new Vector3(wide, 0.03f, wide);
                        at.y = 0.03f;
                    }
                    else
                    {
                        p.Velocity = new Vector3(p.Velocity.x * 0.55f, -p.Velocity.y * 0.4f, p.Velocity.z * 0.55f);
                        p.Spin *= 0.5f;
                    }
                }
                p.Body.position = at;
            }
        }
    }
}
