using System.Collections.Generic;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// Efectos del juego: unos pocos sistemas de particulas que emiten a pedido (un dibujo por sistema, apto para
    /// telefonos) con texturas hechas por codigo. Los tiempos, tamanos y colores salen de la libreria de efectos de
    /// Strategic Point, rehechos para WebGL.
    /// </summary>
    public class Fx : MonoBehaviour
    {
        private enum Sys { Glow, Fire, Smoke, Spark, Chunk, Drop, Ring, Decal, Star, Slash, Rise }

        private static Fx _instance;
        private readonly ParticleSystem[] _systems = new ParticleSystem[11];
        private readonly List<TextMesh> _texts = new List<TextMesh>();
        private readonly List<float> _born = new List<float>(), _life = new List<float>();
        private static Material _trail;

        private static Fx I
        {
            get
            {
                if (_instance != null) return _instance;
                if (VFXManager.Instance == null || VFXManager.Instance.ParticleMaterial == null) return null;
                _instance = new GameObject("[Fx]").AddComponent<Fx>();
                _instance.Build(VFXManager.Instance.ParticleMaterial);
                return _instance;
            }
        }

        // ---------------------------------------------------------------- armado

        private void Build(Material basic)
        {
            Texture2D soft = Make((x, y) => Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)));
            Texture2D puff = Make((x, y) => Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)) * (0.55f + 0.9f * Mathf.PerlinNoise(x * 3f + 7f, y * 3f + 3f)));
            Texture2D streak = Make((x, y) => Mathf.Clamp01(1f - Mathf.Abs(x) * 4f) * Mathf.Clamp01(1f - Mathf.Abs(y)));
            Texture2D square = Make((x, y) => Mathf.Abs(x) < 0.7f && Mathf.Abs(y) < 0.7f ? 1f : 0f);
            Texture2D ring = Make((x, y) => Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.86f) * 9f));
            Texture2D star = Make((x, y) => Mathf.Clamp01(1f - (Mathf.Abs(x * y) * 14f + (x * x + y * y))));
            Texture2D crescent = Make((x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(x, y) * Mathf.Rad2Deg;
                return Mathf.Clamp01(1.6f - Mathf.Abs(d - 0.68f) * 5f) * Mathf.Clamp01((90f - Mathf.Abs(a)) / 35f);
            });

            //                     textura    gravedad  tamano al final  modo
            Add(Sys.Glow, basic, soft, 0f, 0.4f);
            Add(Sys.Fire, basic, puff, -0.15f, 2.4f);
            Add(Sys.Smoke, basic, puff, -0.08f, 2.6f);
            Add(Sys.Spark, basic, streak, 1f, 0.2f, ParticleSystemRenderMode.Stretch);
            Add(Sys.Chunk, basic, square, 1.6f, 0.7f);
            Add(Sys.Drop, basic, soft, 1f, 0.35f);
            Add(Sys.Ring, basic, ring, 0f, 3.6f, ParticleSystemRenderMode.HorizontalBillboard);
            Add(Sys.Decal, basic, puff, 0f, 1f, ParticleSystemRenderMode.HorizontalBillboard);
            Add(Sys.Star, basic, star, 0f, 0.1f);
            Add(Sys.Slash, basic, crescent, 0f, 1.25f, ParticleSystemRenderMode.HorizontalBillboard);
            Add(Sys.Rise, basic, star, -0.35f, 0.3f);
        }

        private static Texture2D Make(System.Func<float, float, float> alpha)
        {
            const int n = 48;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f)) * 255f));
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(pixels);
            t.Apply(false, true);
            return t;
        }

        private void Add(Sys id, Material basic, Texture2D texture, float gravity, float endSize, ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard)
        {
            var go = new GameObject(id.ToString());
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = id == Sys.Decal ? 90 : 320;
            main.gravityModifier = gravity;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(Mathf.Max(1f, endSize), AnimationCurve.EaseInOut(0f, Mathf.Min(1f, 1f / Mathf.Max(1f, endSize)), 1f, Mathf.Min(1f, endSize)));
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, id == Sys.Decal ? 0.75f : 0.35f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = new Material(basic) { mainTexture = texture };
            renderer.renderMode = mode;
            if (mode == ParticleSystemRenderMode.Stretch) { renderer.velocityScale = 0.06f; renderer.lengthScale = 1.5f; }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.maxParticleSize = 3f;
            system.Play();
            _systems[(int)id] = system;
        }

        private static void Emit(Sys id, Vector3 at, Vector3 velocity, Color color, float size, float life, float rotation = 0f)
        {
            Fx fx = I;
            if (fx == null) return;
            var p = new ParticleSystem.EmitParams { position = at, velocity = velocity, startColor = color, startSize = size, startLifetime = life, rotation = rotation };
            fx._systems[(int)id].Emit(p, 1);
        }

        private static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
        private static Vector3 Jit(float r) => Random.insideUnitSphere * r;
        private static Vector3 Flat(float r)
        {
            Vector2 c = Random.insideUnitCircle * r;
            return new Vector3(c.x, 0f, c.y);
        }

        private static void Burst(Sys id, int count, Vector3 at, float minSpeed, float maxSpeed, float up, Color color, float size, float life)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * up;
                Emit(id, at + Jit(0.15f), way * Random.Range(minSpeed, maxSpeed), color, size * Random.Range(0.7f, 1.3f), life * Random.Range(0.7f, 1.2f), Random.value * 360f);
            }
        }

        // ---------------------------------------------------------------- efectos

        public static void Muzzle(Vector3 at, Vector3 forward, float scale, Color tint)
        {
            Emit(Sys.Glow, at, forward * 2f, Color.Lerp(C(1f, 0.8f, 0.4f), tint, 0.4f), 1.6f * scale, 0.12f);
            Emit(Sys.Star, at, Vector3.zero, C(1f, 0.95f, 0.8f), 1.4f * scale, 0.09f, Random.value * 360f);
            for (int i = 0; i < 4; i++) Emit(Sys.Spark, at, (forward + Jit(0.3f)) * Random.Range(8f, 18f), tint, 0.18f * scale, 0.2f);
            for (int i = 0; i < 2; i++) Emit(Sys.Smoke, at, forward * (3f + i) + Jit(0.5f), C(0.62f, 0.6f, 0.57f, 0.45f), 0.4f * scale, 0.7f, Random.value * 360f);
        }

        public static void Casing(Vector3 at, Vector3 side) =>
            Emit(Sys.Chunk, at, side * Random.Range(1.5f, 3f) + Vector3.up * Random.Range(2f, 3.5f), C(0.95f, 0.75f, 0.25f), 0.12f, 0.6f, Random.value * 360f);

        public static void Impact(Vector3 at)
        {
            Emit(Sys.Glow, at, Vector3.zero, C(1f, 0.85f, 0.5f), 1.1f, 0.12f);
            Emit(Sys.Smoke, at, Vector3.up * 0.5f, C(0.55f, 0.52f, 0.48f, 0.5f), 0.45f, 0.5f);
            Burst(Sys.Spark, 7, at, 3f, 9f, 1f, C(1f, 0.85f, 0.45f), 0.14f, 0.35f);
            Burst(Sys.Chunk, 3, at, 2f, 4f, 1.2f, C(0.5f, 0.45f, 0.4f), 0.1f, 0.5f);
        }

        public static void Blood(Vector3 at, Vector3 way, float amount, Color color)
        {
            int drops = Mathf.RoundToInt(8 * amount);
            for (int i = 0; i < drops; i++)
                Emit(Sys.Drop, at, (way * 0.8f + Random.onUnitSphere * 0.7f + Vector3.up * 0.5f) * Random.Range(2f, 6f), color, Random.Range(0.09f, 0.2f), Random.Range(0.5f, 1f));
            for (int i = 0; i < 3; i++) Emit(Sys.Smoke, at, way * 1.5f + Jit(0.6f), new Color(color.r, color.g, color.b, 0.55f), 0.35f * amount, 0.35f);
            Emit(Sys.Decal, new Vector3(at.x, 0.05f + Random.value * 0.01f, at.z) + Flat(0.8f), Vector3.zero, new Color(color.r * 0.7f, color.g * 0.7f, color.b * 0.7f, 0.7f), Random.Range(0.8f, 1.4f) * Mathf.Min(2f, amount), 9f, Random.value * 360f);
        }

        public static void Gibs(Vector3 at, Color skin, float size)
        {
            Burst(Sys.Chunk, Mathf.RoundToInt(9 * size), at, 2.2f, 6.5f, 1.4f, skin, 0.22f * size, 0.9f);
            Burst(Sys.Smoke, 4, at, 0.5f, 2f, 0.6f, C(0.35f, 0.08f, 0.08f, 0.5f), 0.7f * size, 0.6f);
            Emit(Sys.Ring, new Vector3(at.x, 0.12f, at.z), Vector3.zero, C(0.8f, 0.1f, 0.08f, 0.8f), 0.7f * size, 0.45f);
        }

        public static void SpawnDust(Vector3 at, float size)
        {
            for (int i = 0; i < 6; i++) Emit(Sys.Smoke, at + Flat(size * 0.6f) + Vector3.up * 0.2f, Vector3.up * Random.Range(0.6f, 1.6f), C(0.42f, 0.34f, 0.26f, 0.65f), 0.55f * size, 0.8f, Random.value * 360f);
            Burst(Sys.Chunk, 6, at + Vector3.up * 0.1f, 1.5f, 3.5f, 1.5f, C(0.4f, 0.32f, 0.24f), 0.14f, 0.6f);
        }

        public static void Explosion(Vector3 at, float radius)
        {
            at += Vector3.up * 0.5f;
            for (int i = 0; i < 6; i++) Emit(Sys.Fire, at + Jit(radius * 0.3f), Jit(1.5f) + Vector3.up, C(1f, 0.55f, 0.12f), radius * 0.6f, 0.55f, Random.value * 360f);
            for (int i = 0; i < 3; i++) Emit(Sys.Fire, at + Jit(radius * 0.2f), Jit(1f), C(1f, 0.85f, 0.35f), radius * 0.45f, 0.4f, Random.value * 360f);
            Emit(Sys.Glow, at, Vector3.zero, C(1f, 0.9f, 0.7f), radius * 2.6f, 0.12f);
            for (int i = 0; i < 4; i++) Emit(Sys.Smoke, at + Flat(radius * 0.4f), Vector3.up * Random.Range(0.8f, 1.6f), C(0.2f, 0.18f, 0.16f, 0.75f), radius * 0.55f, Random.Range(1.4f, 2.2f), Random.value * 360f);
            Burst(Sys.Spark, 22, at, 6f, 14f, 1.3f, C(1f, 0.78f, 0.4f), 0.22f, 0.6f);
            Burst(Sys.Chunk, 10, at, 3f, 8f, 1.6f, C(0.3f, 0.24f, 0.2f), 0.24f, 0.9f);
            Emit(Sys.Ring, new Vector3(at.x, 0.15f, at.z), Vector3.zero, C(1f, 0.8f, 0.5f, 0.9f), radius * 0.6f, 0.45f);
            Emit(Sys.Decal, new Vector3(at.x, 0.04f, at.z), Vector3.zero, C(0.06f, 0.04f, 0.03f, 0.8f), radius * 1.7f, 12f, Random.value * 360f);
        }

        /// <summary>Tajo: medialuna en el piso hacia donde se golpea, con chispas en el filo.</summary>
        public static void Slash(Vector3 at, float yaw, float range, Color color)
        {
            Emit(Sys.Slash, at + Vector3.up * 1.2f, Vector3.zero, color, range * 2.6f, 0.38f, yaw);
            Emit(Sys.Slash, at + Vector3.up * 1.3f, Vector3.zero, color, range * 2.4f, 0.32f, yaw);
            Emit(Sys.Slash, at + Vector3.up * 1.0f, Vector3.zero, new Color(1f, 1f, 1f, 1f), range * 2.1f, 0.24f, yaw);
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, Mathf.Lerp(-65f, 65f, i / 7f), 0f) * forward;
                Emit(Sys.Spark, at + Vector3.up * 1.2f + way * range * 0.8f, Vector3.Cross(Vector3.up, way) * 6f, color, 0.3f, 0.3f);
            }
        }

        public static void Heal(Vector3 at)
        {
            for (int i = 0; i < 18; i++) Emit(Sys.Rise, at + Flat(1.2f) + Vector3.up * Random.value, Vector3.up * Random.Range(1.25f, 2.5f), C(0.3f, 1f, 0.45f), Random.Range(0.18f, 0.4f), 0.8f);
            Emit(Sys.Ring, at + Vector3.up * 0.15f, Vector3.zero, C(0.3f, 1f, 0.45f, 0.8f), 0.7f, 0.55f);
        }

        public static void Sparkle(Vector3 at, Color color, int count = 26)
        {
            for (int i = 0; i < count; i++) Emit(Sys.Rise, at + Flat(0.3f) + Vector3.up, Flat(3.5f) + Vector3.up * Random.Range(1.25f, 2.5f), color, Random.Range(0.18f, 0.4f), Random.Range(0.5f, 0.8f));
        }

        public static void Ring(Vector3 at, Color color, float size, float life = 0.55f) => Emit(Sys.Ring, new Vector3(at.x, 0.14f, at.z), Vector3.zero, color, size, life);
        public static void Flash(Vector3 at, Color color, float size, float life = 0.1f) => Emit(Sys.Glow, at, Vector3.zero, color, size, life);
        public static void Mote(Vector3 at, Vector3 velocity, Color color, float size, float life) => Emit(Sys.Glow, at, velocity, color, size, life);
        public static void Flame(Vector3 at, float size) => Emit(Sys.Fire, at, Vector3.up * Random.Range(1f, 2.2f), C(1f, Random.Range(0.35f, 0.75f), 0.08f, 0.85f), size, 0.55f, Random.value * 360f);
        public static void Bubble(Vector3 at, Color color) => Emit(Sys.Drop, at, Vector3.up * Random.Range(1.2f, 2.5f), color, Random.Range(0.12f, 0.3f), 0.45f);
        public static void Puff(Vector3 at, Color color, float size, float life = 0.6f) => Emit(Sys.Smoke, at, Vector3.up * 0.6f + Jit(0.3f), color, size, life, Random.value * 360f);
        public static void Dust(Vector3 at) => Emit(Sys.Smoke, at + Vector3.up * 0.15f, Vector3.up * 0.3f, C(0.6f, 0.55f, 0.48f, 0.35f), 0.3f, 0.45f, Random.value * 360f);
        public static void Chips(Vector3 at, Color color, int count) => Burst(Sys.Chunk, count, at, 2f, 5f, 1.2f, color, 0.13f, 0.55f);
        public static void Sparks(Vector3 at, Color color, int count) => Burst(Sys.Spark, count, at, 3f, 8f, 1.1f, color, 0.14f, 0.4f);

        public static void Firework(Vector3 at)
        {
            Color c = Color.HSVToRGB(Random.value, 0.8f, 1f);
            Burst(Sys.Spark, 30, at, 5f, 9f, 1f, c, 0.22f, 0.9f);
            Emit(Sys.Glow, at, Vector3.zero, c, 4f, 0.2f);
        }

        // ---------------------------------------------------------------- textos que flotan

        public static void Text(Vector3 at, string message, Color color, float size = 1f, float life = 0.9f)
        {
            Fx fx = I;
            if (fx == null) return;
            int slot = -1;
            for (int i = 0; i < fx._texts.Count; i++)
                if (!fx._texts[i].gameObject.activeSelf) { slot = i; break; }
            if (slot < 0)
            {
                if (fx._texts.Count >= 28) return;
                var mesh = new GameObject("Text").AddComponent<TextMesh>();
                mesh.transform.SetParent(fx.transform, false);
                mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                mesh.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
                mesh.fontSize = 48;
                mesh.fontStyle = FontStyle.Bold;
                mesh.anchor = TextAnchor.MiddleCenter;
                mesh.alignment = TextAlignment.Center;
                fx._texts.Add(mesh);
                fx._born.Add(0f);
                fx._life.Add(0f);
                slot = fx._texts.Count - 1;
            }
            TextMesh t = fx._texts[slot];
            t.gameObject.SetActive(true);
            t.text = message;
            t.color = color;
            t.characterSize = 0.09f * size;
            t.transform.SetPositionAndRotation(at, Quaternion.Euler(60f, 0f, 0f));
            fx._born[slot] = Time.time;
            fx._life[slot] = life;
        }

        private void Update()
        {
            for (int i = 0; i < _texts.Count; i++)
            {
                TextMesh t = _texts[i];
                if (!t.gameObject.activeSelf) continue;
                float k = (Time.time - _born[i]) / _life[i];
                if (k >= 1f) { t.gameObject.SetActive(false); continue; }
                t.transform.position += Vector3.up * Time.deltaTime * 1.4f;
                t.transform.localScale = Vector3.one * (k < 0.15f ? 0.6f + k * 4f : 1.2f - Mathf.Min(0.2f, (k - 0.15f)));
                Color c = t.color;
                c.a = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
                t.color = c;
            }
        }

        /// <summary>Estela de la bala.</summary>
        public static void Tracer(GameObject bullet, bool heavy)
        {
            if (VFXManager.Instance == null || VFXManager.Instance.ParticleMaterial == null) return;
            if (_trail == null) _trail = new Material(VFXManager.Instance.ParticleMaterial) { mainTexture = Texture2D.whiteTexture };
            var trail = bullet.GetComponent<TrailRenderer>();
            if (trail == null) trail = bullet.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _trail;
            trail.time = heavy ? 0.22f : 0.06f;
            trail.startWidth = heavy ? 0.4f : 0.16f;
            trail.endWidth = 0f;
            trail.startColor = heavy ? C(1f, 0.55f, 0.2f) : C(1f, 0.92f, 0.55f);
            trail.endColor = C(1f, 0.6f, 0.1f, 0f);
            trail.Clear();
        }
    }
}
