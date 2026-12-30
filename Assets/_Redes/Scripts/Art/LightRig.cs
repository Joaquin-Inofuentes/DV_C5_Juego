using UnityEngine;

namespace Redes.Art
{
    /// <summary>
    /// La luz de todo el juego, como datos globales de los sombreadores. De dia: cielo lila, suelo calido y sol.
    /// De noche (mapas LANTERN): casi todo oscuro, dos reflectores que barren, faroles que se pueden romper y los
    /// fogonazos, que delatan a quien dispara.
    /// </summary>
    public class LightRig : MonoBehaviour
    {
        private static readonly int Sky = Shader.PropertyToID("_SkyLight"), Ground = Shader.PropertyToID("_GroundLight"),
            SunColor = Shader.PropertyToID("_SunColor"), SunDir = Shader.PropertyToID("_SunDir"), Rim = Shader.PropertyToID("_RimColor"),
            Night = Shader.PropertyToID("_NightColor"), Dark = Shader.PropertyToID("_Dark"), Positions = Shader.PropertyToID("_LPos"), Colors = Shader.PropertyToID("_LCol");

        private static readonly Vector4[] At = new Vector4[5], Tint = new Vector4[5];
        private static float _flashEnd, _flashSeconds = 0.2f, _flashRadius;
        private static Vector3 _flashAt;
        private static Color _flashColor;
        private static Texture2D _lut;

        public static float Darkness { get; private set; }

        private Vector3 _center;
        private bool _night;
        private static LightRig _current;
        private readonly System.Collections.Generic.List<Transform> _lamps = new System.Collections.Generic.List<Transform>();
        private Transform[] _beams;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Day() => Mood(new Color(0.62f, 0.62f, 0.82f), new Color(0.46f, 0.38f, 0.44f), new Color(0.46f, 0.39f, 0.28f), 0f);

        public static void Mood(Color sky, Color ground, Color sun, float dark)
        {
            if (_lut == null) _lut = Pastel.Lut();
            Shader.SetGlobalTexture("_PastelLut", _lut);
            Shader.SetGlobalFloat("_PastelOn", 1f);
            Shader.SetGlobalColor(Sky, sky);
            Shader.SetGlobalColor(Ground, ground);
            Shader.SetGlobalColor(SunColor, sun);
            Shader.SetGlobalVector(SunDir, new Vector3(0.45f, 0.78f, -0.43f).normalized);
            Shader.SetGlobalColor(Rim, new Color(0.34f, 0.3f, 0.42f));
            Shader.SetGlobalColor(Night, new Color(0.075f, 0.07f, 0.17f));
            Shader.SetGlobalFloat(Dark, dark);
            Darkness = dark;
            for (int i = 0; i < 5; i++) { At[i] = Vector4.zero; Tint[i] = Vector4.zero; }
            Shader.SetGlobalVectorArray(Positions, At);
            Shader.SetGlobalVectorArray(Colors, Tint);
        }

        public static LightRig Create(GameObject host, Vector3 center, bool night)
        {
            var rig = host.AddComponent<LightRig>();
            rig._center = center;
            rig._night = night;
            _current = rig;
            if (night)
            {
                Mood(new Color(0.55f, 0.55f, 0.85f), new Color(0.3f, 0.28f, 0.45f), new Color(0.25f, 0.25f, 0.42f), 0.9f);
                rig._beams = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    var disc = new Redes.Maps.MeshKit().Cylinder(Vector3.zero, 0.55f, 0.3f, Color.white, 12).Build("Searchlight", host.transform,
                        Redes.Maps.MeshKit.Glow(i == 0 ? new Color(1f, 0.93f, 0.7f) : new Color(0.7f, 0.88f, 1f)));
                    rig._beams[i] = disc.transform;
                }
            }
            else Day();
            return rig;
        }

        public void AddLamp(Transform lamp) => _lamps.Add(lamp);

        /// <summary>Fogonazo o explosion: ilumina un instante alrededor.</summary>
        public static void Flash(Vector3 at, float radius, Color color, float seconds = 0.18f)
        {
            if (Time.time < _flashEnd && radius < _flashRadius) return;
            _flashAt = at + Vector3.up * 2f;
            _flashRadius = radius;
            _flashColor = color;
            _flashSeconds = seconds;
            _flashEnd = Time.time + seconds;
        }

        /// <summary>Cuanta luz le llega a un punto (1 de dia).</summary>
        public static float Seen(Vector3 point)
        {
            if (Darkness <= 0f) return 1f;
            float light = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector4 l = At[i];
                if (l.w <= 0f) continue;
                Vector3 d = new Vector3(l.x, l.y, l.z) - point;
                light += Mathf.Clamp01(1f - d.sqrMagnitude / (l.w * l.w)) * (Tint[i].x + Tint[i].y + Tint[i].z) * 0.45f;
            }
            return Mathf.Clamp01(light);
        }

        private void LateUpdate()
        {
            if (_night)
            {
                float t = Time.time;
                for (int i = 0; i < 2; i++)
                {
                    float a = t * (i == 0 ? 0.45f : -0.33f) + i * 2.6f;
                    Vector3 spot = _center + new Vector3(Mathf.Sin(a) * 15f, 0f, Mathf.Sin(a * 2f + i) * 9f);
                    At[i] = new Vector4(spot.x, spot.y + 3f, spot.z, 9.5f);
                    Color c = i == 0 ? new Color(0.85f, 0.7f, 0.42f) : new Color(0.38f, 0.66f, 0.9f);
                    Tint[i] = c;
                    _beams[i].position = spot + Vector3.up * 0.03f;
                }
                // Un tercer haz para el farol encendido mas cercano a la camara.
                At[2] = Vector4.zero;
                Camera view = Camera.main;
                Vector3 look = view != null ? view.transform.position + view.transform.forward * 30f : _center;
                float best = float.MaxValue;
                foreach (Transform lamp in _lamps)
                {
                    if (lamp == null || !lamp.gameObject.activeInHierarchy) continue;
                    float d = (lamp.position - look).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    At[2] = new Vector4(lamp.position.x, lamp.position.y + 3f, lamp.position.z, 8.5f);
                    Tint[2] = new Color(0.85f, 0.52f, 0.36f);
                }
            }
            // Halo tenue en el soldado propio: de noche nunca te perdes de vista (no delata a nadie).
            var me = Redes.Player.PlayerRegistry.Local;
            At[4] = _night && me != null ? (Vector4)(me.transform.position + Vector3.up * 2f) + new Vector4(0f, 0f, 0f, 5.5f) : Vector4.zero;
            Tint[4] = new Color(0.45f, 0.45f, 0.6f);
            float left = (_flashEnd - Time.time) / _flashSeconds;
            At[3] = left > 0f ? new Vector4(_flashAt.x, _flashAt.y, _flashAt.z, _flashRadius) : Vector4.zero;
            Tint[3] = left > 0f ? (Vector4)(_flashColor * left * (_night ? 1f : 0.35f)) : Vector4.zero;
            Shader.SetGlobalVectorArray(Positions, At);
            Shader.SetGlobalVectorArray(Colors, Tint);
        }

        private void OnDestroy()
        {
            if (_current == this) { _current = null; Day(); }
        }
    }
}
