using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Los avisos en el suelo, los efectos de la historia y los mensajes por radio.</summary>
    public partial class WarView
    {
        private readonly int[] _codes = new int[War.FxSlots];
        private bool _synced, _midSaid;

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
