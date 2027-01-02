using Redes.Art;
using Redes.Core;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Los caidos: aro y progreso para levantarlos, cruz que tiembla, columna de luz, llamado y festejo al revivir.</summary>
    public class DownedView : MonoBehaviour
    {
        private readonly Transform[] _rings = new Transform[MatchSetup.MaxSoldiers], _fills = new Transform[MatchSetup.MaxSoldiers];

        private void Update()
        {
            Rings();
            Calls();
        }

        private Transform Disc(string name, float radius, float height, Color color) =>
            new MeshKit().Cylinder(Vector3.zero, radius, height, color, 16).Build(name, transform, MeshKit.Glow(color)).transform;

        /// <summary>Sobre cada caido: aro amarillo que late y un disco verde que crece mientras lo levantan.</summary>
        private void Rings()
        {
            for (int seat = 0; seat < MatchSetup.MaxSoldiers; seat++)
            {
                var p = Redes.Player.PlayerRegistry.BySeat(seat);
                bool down = p != null && p.Object != null && p.Object.IsValid && p.Infected == 0 && !p.Health.IsAlive;
                if (_rings[seat] == null)
                {
                    if (!down) continue;
                    _rings[seat] = Disc("Down " + seat, 1.6f, 0.04f, new Color(0.95f, 0.75f, 0.1f));
                    _fills[seat] = Disc("Revive " + seat, 1.5f, 0.06f, new Color(0.2f, 1f, 0.35f));
                }
                _rings[seat].gameObject.SetActive(down);
                _fills[seat].gameObject.SetActive(down && p.Reviving > 0.02f);
                if (!down) continue;
                Vector3 at = p.transform.position;
                at.y = 0.05f;
                _rings[seat].position = at;
                _rings[seat].localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 6f) * 0.08f);
                _fills[seat].position = at + Vector3.up * 0.03f;
                _fills[seat].localScale = new Vector3(p.Reviving, 1f, p.Reviving);
            }
        }

        private readonly Transform[] _crosses = new Transform[MatchSetup.MaxSoldiers], _beams = new Transform[MatchSetup.MaxSoldiers];
        private readonly float[] _helped = new float[MatchSetup.MaxSoldiers];
        private readonly bool[] _wasDown = new bool[MatchSetup.MaxSoldiers];
        private float _nextCry;

        /// <summary>El caido pide ayuda (cruz que tiembla, columna que late y un llamado) y avisa cuando lo levantan.</summary>
        private void Calls()
        {
            bool cry = Time.unscaledTime >= _nextCry, someone = false;
            var me = Redes.Player.PlayerRegistry.Local;
            for (int seat = 0; seat < MatchSetup.MaxSoldiers; seat++)
            {
                var p = Redes.Player.PlayerRegistry.BySeat(seat);
                bool valid = p != null && p.Object != null && p.Object.IsValid;
                bool down = valid && p.Infected == 0 && !p.Health.IsAlive;
                if (down && !_wasDown[seat] && p != me) TabletPage.Toast("¡" + p.Nickname + " cayó! Acércate para levantarlo");
                // Se levanto con alguien al lado (no es una reaparicion): destello y sonido para el equipo.
                if (valid && !down && _wasDown[seat] && _helped[seat] > 0.5f)
                {
                    Vector3 up = p.transform.position;
                    Color green = new Color(0.3f, 1f, 0.45f);
                    Fx.Ring(up, green, 5f, 0.8f);
                    Fx.Sparks(up + Vector3.up, green, 50);
                    UiSounds.Play(Cue.RankUp);
                    TabletPage.Toast(p == me ? "¡Te levantaron!" : "¡" + p.Nickname + " está de pie!");
                }
                _wasDown[seat] = down;
                _helped[seat] = down ? p.Reviving : 0f;
                if (_crosses[seat] == null)
                {
                    if (!down) continue;
                    var red = new Color(1f, 0.12f, 0.12f);
                    var cross = new MeshKit().Box(Vector3.zero, new Vector3(1.5f, 0.5f, 0.3f), Color.white).Box(Vector3.zero, new Vector3(0.5f, 1.5f, 0.3f), Color.white);
                    _crosses[seat] = cross.Build("Cross " + seat, transform, MeshKit.Glow(red)).transform;
                    var beam = new MeshKit().Cylinder(Vector3.zero, 1.2f, 6f, Color.white, 16).Build("Beam " + seat, transform);
                    var shader = Resources.Load<Shader>("Downed");
                    if (shader != null) beam.GetComponent<MeshRenderer>().sharedMaterial = new Material(shader) { color = red };
                    else beam.SetActive(false);
                    _beams[seat] = beam.transform;
                }
                _crosses[seat].gameObject.SetActive(down);
                _beams[seat].gameObject.SetActive(down);
                if (!down) continue;
                someone = true;
                Vector3 at = p.transform.position;
                // Tiembla a los golpes, como quien pide socorro.
                float shake = Mathf.Repeat(Time.time, 0.9f) < 0.45f ? Mathf.Sin(Time.time * 55f) * 0.22f : 0f;
                _crosses[seat].position = at + new Vector3(shake, 3.4f + Mathf.Sin(Time.time * 4f) * 0.2f, 0f);
                _crosses[seat].rotation = Camera.main != null ? Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, shake * 60f) : Quaternion.identity;
                _crosses[seat].localScale = Vector3.one * (1f + Mathf.Abs(Mathf.Sin(Time.time * 5f)) * 0.3f);
                _beams[seat].position = new Vector3(at.x, 0f, at.z);
                if (cry) Fx.Ring(at, new Color(1f, 0.2f, 0.2f), 4f, 0.9f);
            }
            if (!cry) return;
            _nextCry = Time.unscaledTime + 1.6f;
            if (someone && me != null && me.Health.IsAlive) UiSounds.Play(Cue.RankDown);
        }
    }
}
