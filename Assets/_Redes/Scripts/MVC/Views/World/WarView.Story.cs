using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Los modelos de los soldados de la historia, sus avisos en el suelo y los mensajes por radio.</summary>
    public partial class WarView
    {
        private readonly int[] _codes = new int[War.FxSlots];
        private bool _synced, _midSaid;

        /// <summary>Cada tipo con su silueta, para saber de lejos quien viene.</summary>
        private static void Figure(MeshKit kit, UnitType type, Color team, Color dark, Color steel)
        {
            Color skin = new Color(0.95f, 0.8f, 0.6f), black = new Color(0.1f, 0.1f, 0.12f), yellow = new Color(1f, 0.85f, 0.15f), white = new Color(0.95f, 0.97f, 1f), olive = new Color(0.35f, 0.4f, 0.2f);
            void Box(float x, float y, float z, float w, float h, float d, Color c) => kit.Box(new Vector3(x, y, z), new Vector3(w, h, d), c);
            void Man(float wide, Color body, Color head)
            {
                // Piernas sueltas (se balancean), botas, torso y hombreras del equipo.
                for (int x = -1; x <= 1; x += 2)
                {
                    Box(x * 0.19f * wide, 0.33f, 0f, 0.27f * wide, 0.55f, 0.3f, team);
                    Box(x * 0.19f * wide, 0.09f, 0.07f, 0.32f * wide, 0.18f, 0.48f, black);
                    Box(x * 0.45f * wide, 1.02f, 0f, 0.3f, 0.24f, 0.4f, team);
                }
                Box(0f, 0.85f, 0f, 0.72f * wide, 0.56f, 0.46f, body);
                Box(0f, 1.4f, 0f, 0.55f, 0.55f, 0.55f, head);
                for (int x = -1; x <= 1; x += 2)
                {
                    kit.Ball(new Vector3(x * 0.13f, 1.45f, 0.27f), new Vector3(0.1f, 0.12f, 0.06f), Redes.Art.Pastel.Snow);
                    kit.Ball(new Vector3(x * 0.125f, 1.44f, 0.325f), new Vector3(0.05f, 0.065f, 0.035f), Redes.Art.Pastel.Ink);
                }
            }
            switch (type)
            {
                case UnitType.Rifleman: Man(1f, dark, team); Box(0.4f, 0.95f, 0.6f, 0.12f, 0.16f, 1.7f, black); Box(0f, 1.75f, 0f, 0.65f, 0.18f, 0.65f, olive); break;
                case UnitType.Grenadier: Man(1.3f, olive, team); for (int n = -1; n <= 1; n++) Box(n * 0.28f, 0.75f, 0.3f, 0.22f, 0.22f, 0.22f, black); Box(0.6f, 1.3f, 0.1f, 0.34f, 0.34f, 0.34f, yellow); break;
                case UnitType.Shotgunner: Man(1.2f, team, skin); Box(0f, 1.8f, 0f, 0.66f, 0.2f, 0.66f, dark); Box(0.32f, 0.95f, 0.75f, 0.14f, 0.14f, 1.2f, black); Box(0.5f, 0.95f, 0.75f, 0.14f, 0.14f, 1.2f, black); Box(0.41f, 0.9f, 0.25f, 0.34f, 0.22f, 0.4f, new Color(0.45f, 0.28f, 0.16f)); for (int n = -1; n <= 1; n++) Box(n * 0.2f, 0.85f + n * 0.1f, 0.27f, 0.12f, 0.2f, 0.06f, new Color(0.9f, 0.2f, 0.2f)); break;
                case UnitType.Medic: Man(1f, white, skin); Box(0f, 1.78f, 0f, 0.62f, 0.2f, 0.62f, white); Box(0f, 0.8f, 0.26f, 0.45f, 0.14f, 0.04f, Color.red); Box(0f, 0.8f, 0.26f, 0.14f, 0.45f, 0.04f, Color.red); Box(0f, 1.95f, 0f, 0.3f, 0.12f, 0.12f, team); break;
                case UnitType.Kamikaze: Man(0.8f, team, skin); Box(0f, 0.75f, 0.35f, 0.75f, 0.45f, 0.3f, yellow); Box(0f, 0.75f, 0.52f, 0.16f, 0.16f, 0.06f, Color.red); Box(-0.5f, 1.2f, 0.2f, 0.16f, 0.16f, 0.9f, skin); Box(0.5f, 1.2f, 0.2f, 0.16f, 0.16f, 0.9f, skin); break;
                case UnitType.Hound:
                    Box(0f, 0.6f, 0f, 0.45f, 0.45f, 1.3f, black); Box(0f, 0.95f, 0.75f, 0.4f, 0.4f, 0.5f, black); Box(0f, 0.88f, 1.1f, 0.2f, 0.18f, 0.3f, team); Box(0f, 0.95f, -0.8f, 0.12f, 0.12f, 0.6f, black);
                    for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) Box(x * 0.22f, 0.2f, z * 0.45f, 0.14f, 0.45f, 0.14f, dark);
                    break;
                case UnitType.Robot:
                    Box(-0.35f, 0.45f, 0f, 0.35f, 0.9f, 0.4f, steel); Box(0.35f, 0.45f, 0f, 0.35f, 0.9f, 0.4f, steel); Box(0f, 1.45f, 0f, 1.3f, 1.1f, 0.8f, steel); Box(0f, 2.25f, 0f, 0.6f, 0.45f, 0.55f, dark);
                    Box(0f, 2.28f, 0.3f, 0.45f, 0.1f, 0.05f, Color.red); Box(-0.85f, 1.4f, 0.3f, 0.3f, 0.3f, 1f, black); Box(0.85f, 1.4f, 0.3f, 0.3f, 0.3f, 1f, black); Box(0f, 1.5f, 0.42f, 0.4f, 0.4f, 0.05f, team);
                    break;
                case UnitType.Shielder: Man(1.1f, dark, team); Box(0f, 1f, 0.65f, 1.6f, 1.7f, 0.14f, new Color(0.6f, 0.75f, 0.85f)); Box(0f, 1.45f, 0.74f, 0.9f, 0.16f, 0.04f, black); Box(0f, 0.55f, 0.74f, 1.3f, 0.2f, 0.04f, team); break;
                case UnitType.Sniper: Man(0.75f, olive, olive); Box(0.3f, 1.1f, 0.9f, 0.1f, 0.1f, 2.6f, black); Box(0.3f, 1.3f, 0.5f, 0.16f, 0.16f, 0.4f, black); Box(0f, 1.45f, 0.29f, 0.4f, 0.1f, 0.03f, team); Box(0f, 0.9f, -0.3f, 0.9f, 1.2f, 0.12f, olive); break;
                case UnitType.Engineer: Man(1.1f, new Color(0.9f, 0.55f, 0.1f), skin); Box(0f, 1.78f, 0f, 0.7f, 0.22f, 0.7f, yellow); Box(0f, 0.9f, -0.45f, 0.65f, 0.7f, 0.35f, dark); Box(0.55f, 0.8f, 0.4f, 0.14f, 0.14f, 0.9f, steel); break;
                case UnitType.Mine: kit.Cylinder(Vector3.zero, 0.45f, 0.18f, black, 8); Box(0f, 0.25f, 0f, 0.18f, 0.14f, 0.18f, team); for (int n = 0; n < 4; n++) { float a = n * Mathf.PI / 2f; Box(Mathf.Cos(a) * 0.4f, 0.2f, Mathf.Sin(a) * 0.4f, 0.1f, 0.18f, 0.1f, yellow); } break;
                case UnitType.Drone:
                    Box(0f, 2.2f, 0f, 0.5f, 0.25f, 0.5f, steel); Box(0f, 2.2f, 0f, 1.7f, 0.06f, 0.12f, black); Box(0f, 2.2f, 0f, 0.12f, 0.06f, 1.7f, black); Box(0f, 2.05f, 0.3f, 0.14f, 0.14f, 0.3f, team);
                    for (int x = -1; x <= 1; x += 2) { Box(x * 0.85f, 2.3f, 0f, 0.55f, 0.03f, 0.55f, white); Box(0f, 2.3f, x * 0.85f, 0.55f, 0.03f, 0.55f, white); }
                    break;
                case UnitType.Officer: Man(1f, black, skin); Box(0f, 1.78f, 0f, 0.75f, 0.14f, 0.75f, team); Box(0f, 1.9f, 0f, 0.5f, 0.18f, 0.5f, black); Box(-0.5f, 1.6f, -0.2f, 0.08f, 2.2f, 0.08f, steel); Box(-0.5f, 2.45f, 0.15f, 0.04f, 0.45f, 0.7f, team); Box(0f, 1.1f, 0.25f, 0.2f, 0.2f, 0.04f, yellow); break;
                case UnitType.Carrier:
                    Box(0f, 1f, 0f, 1.5f, 1.1f, 2f, dark); Box(0f, 1.75f, -0.3f, 1.2f, 0.6f, 1.1f, team); Box(0f, 0.9f, 1.05f, 0.9f, 0.7f, 0.1f, black);
                    for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z++) Box(x * 0.95f, 0.3f, z * 0.7f, 0.22f, 0.6f, 0.3f, steel);
                    break;
                case UnitType.Mortar: kit.Cylinder(Vector3.zero, 0.9f, 0.35f, steel, 8); Box(0f, 0.9f, 0f, 0.45f, 1.2f, 0.45f, dark); Box(0f, 1.7f, 0.25f, 0.55f, 0.55f, 0.9f, black); Box(-0.7f, 0.6f, -0.3f, 0.3f, 0.9f, 0.3f, team); Box(-0.7f, 1.2f, -0.3f, 0.35f, 0.35f, 0.35f, skin); break;
                case UnitType.General:
                    Box(-0.5f, 0.6f, 0f, 0.5f, 1.2f, 0.55f, black); Box(0.5f, 0.6f, 0f, 0.5f, 1.2f, 0.55f, black); Box(0f, 1.95f, 0f, 1.8f, 1.5f, 1f, dark); Box(0f, 3.05f, 0f, 0.8f, 0.7f, 0.75f, steel);
                    Box(0f, 3.1f, 0.4f, 0.6f, 0.14f, 0.05f, Color.red); Box(-1.25f, 2.5f, 0f, 0.7f, 0.45f, 0.9f, yellow); Box(1.25f, 2.5f, 0f, 0.7f, 0.45f, 0.9f, yellow);
                    Box(1.15f, 1.6f, 0.7f, 0.5f, 0.5f, 1.8f, black); Box(0f, 1.9f, -0.6f, 1.6f, 2.2f, 0.12f, team); for (int n = -2; n <= 2; n++) Box(n * 0.18f, 3.55f + (n & 1) * 0.12f, 0f, 0.1f, 0.35f, 0.1f, yellow);
                    break;
            }
        }

        private Transform Bar_(string name, Vector3 from, Vector3 to, float thick, Color color, float life)
        {
            Vector3 way = to - from;
            var bar = new MeshKit().Box(Vector3.zero, Vector3.one, Color.white).Build(name, transform, MeshKit.Glow(color)).transform;
            bar.position = from + way * 0.5f;
            if (way.sqrMagnitude > 0.001f) bar.rotation = Quaternion.LookRotation(way);
            bar.localScale = new Vector3(thick, thick, way.magnitude);
            Destroy(bar.GetComponent<MeshFilter>().sharedMesh, life);
            Destroy(bar.gameObject, life);
            return bar;
        }

        private void Effects()
        {
            for (int n = 0; n < War.FxSlots; n++)
            {
                int code = _match.FxCode[n];
                if (code == _codes[n]) continue;
                _codes[n] = code;
                if (!_synced || code == 0) continue;
                var kind = (WarFx)(code & 15);
                Vector3 from = _match.FxFrom[n], data = _match.FxTo[n], to = new Vector3(data.x, from.y, data.z);
                float size = data.y;
                Vector3 up = Vector3.up * 1.1f;
                switch (kind)
                {
                    case WarFx.Tracer: Bar_("Tracer", from + up, to + up * 0.8f, 0.1f, size > 1.5f ? new Color(1f, 0.55f, 0.2f) : new Color(0.55f, 0.85f, 1f), 0.09f); break;
                    case WarFx.Aim: Bar_("Aim", from + up, to + Vector3.up * 0.2f, 0.07f, Color.red, 1.3f); Fx.Ring(to, Color.red, 1.6f, 1.3f); break;
                    case WarFx.Charge: Bar_("Charge", from + up, to + up, 0.09f, new Color(1f, 0.35f, 0.35f), 1.1f); Fx.Flash(from + up, new Color(1f, 0.3f, 0.2f), 2.5f, 1.1f); break;
                    case WarFx.Laser: Bar_("Laser", from + up, to + up, 0.75f, new Color(1f, 0.25f, 0.6f), 0.28f); Bar_("Core", from + up, to + up, 0.3f, Color.white, 0.28f); break;
                    case WarFx.Heal: Bar_("Heal", from + up, to + up, 0.08f, new Color(0.35f, 1f, 0.45f), 0.25f); Fx.Sparkle(to + up, new Color(0.35f, 1f, 0.45f), 6); break;
                    case WarFx.Warn:
                        float radius = Mathf.Floor(size) / 10f, delay = Mathf.Max(0.2f, (size - Mathf.Floor(size)) * 10f);
                        var spot = new Vector3(to.x, 0.12f, to.z);
                        var disc = new MeshKit().Cylinder(Vector3.zero, 1f, 0.04f, Color.white, 20).Build("Warn", transform, MeshKit.Glow(new Color(1f, 0.2f, 0.1f) * 0.75f)).transform;
                        disc.position = spot;
                        disc.localScale = new Vector3(radius, 1f, radius);
                        Destroy(disc.GetComponent<MeshFilter>().sharedMesh, delay);
                        Destroy(disc.gameObject, delay);
                        Fx.Ring(spot, Color.yellow, radius * 2f, delay);
                        if ((to - from).sqrMagnitude > 2f) StartCoroutine(Throw(from + up, spot, delay));
                        break;
                    case WarFx.Boom:
                        Fx.Flash(to + Vector3.up, new Color(1f, 0.6f, 0.15f), size * 2.4f, 0.2f);
                        Fx.Ring(to, new Color(1f, 0.5f, 0.1f), size * 2.2f);
                        Fx.Sparks(to + Vector3.up * 0.5f, new Color(1f, 0.7f, 0.2f), 18);
                        Fx.SpawnDust(to, size * 0.6f);
                        VFXManager.Instance?.PlayShockwave(to, size);
                        break;
                }
            }
            _synced = true;
        }

        /// <summary>La granada o el proyectil volando en arco hasta la marca.</summary>
        private System.Collections.IEnumerator Throw(Vector3 from, Vector3 to, float seconds)
        {
            var ball = new MeshKit().Box(Vector3.zero, Vector3.one * 0.35f, Color.white).Build("Grenade", transform, MeshKit.Glow(new Color(1f, 0.85f, 0.2f))).transform;
            for (float t = 0f; t < seconds && ball != null; t += Time.deltaTime)
            {
                float k = t / seconds;
                ball.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 3.5f;
                ball.Rotate(700f * Time.deltaTime, 500f * Time.deltaTime, 0f);
                yield return null;
            }
            if (ball != null) MeshKit.Dispose(ball.gameObject);
        }

        private void Radio()
        {
            if (_midSaid || _match.Phase != MatchPhase.Playing || _match.Elapsed < 40f) return;
            _midSaid = true;
            var chapter = MatchSetup.Active == Mode.Rts ? Story.At(_match.Level) : null;
            // Quien entra tarde no oye avisos viejos.
            if (chapter != null && _match.Elapsed < 50f) RadioView.Say(chapter.Mid);
        }
    }
}
