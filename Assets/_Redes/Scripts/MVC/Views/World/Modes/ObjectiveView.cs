using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Los objetivos del mapa: banderas, limusina, muestras, refugio y puzzles.</summary>
    public class ObjectiveView
    {
        private readonly ModeView _o;

        public ObjectiveView(ModeView owner) => _o = owner;

        private readonly Transform[] _flags = new Transform[2];

        private Transform _limo;

        internal void Flags()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_flags[i] == null)
                {
                    Color color = i == 0 ? ModeView.Blue : ModeView.Red;
                    var kit = new MeshKit()
                        .Cylinder(Vector3.zero, 0.12f, 4.4f, new Color(0.85f, 0.85f, 0.85f), 6)
                        .Box(new Vector3(0.85f, 3.8f, 0f), new Vector3(1.6f, 1f, 0.12f), color);
                    _flags[i] = kit.Build("Flag " + i, _o.transform, MeshKit.Glow(color)).transform;
                    _flags[i].localScale = Vector3.one * 1.7f;   // grande: es lo que hay que mirar
                }
                Vector3 at = _o._match.FlagSpots[i];
                if (at == Vector3.zero) { _flags[i].gameObject.SetActive(false); continue; }
                _flags[i].gameObject.SetActive(true);
                bool carried = _o._match.FlagCarriers[i] > 0;
                var carrier = carried ? Redes.Player.PlayerRegistry.BySeat(_o._match.FlagCarriers[i] - 1) : null;
                _flags[i].position = carrier != null ? carrier.transform.position + new Vector3(-0.5f, 1.2f, -0.3f) : at;
                _flags[i].rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f + i) * 15f, 0f);
            }
        }

        internal void Limo()
        {
            Vector3 at = Objectives.OnPath(_o._match.LimoTravel, out Vector3 way);
            if (_limo == null)
            {
                Color body = new Color(0.09f, 0.09f, 0.11f), glass = new Color(0.45f, 0.7f, 0.9f), chrome = new Color(0.8f, 0.82f, 0.86f);
                var kit = new MeshKit()
                    .Box(new Vector3(0f, 0.9f, 0f), new Vector3(2.2f, 0.9f, 5.6f), body)
                    .Box(new Vector3(0f, 1.65f, -0.4f), new Vector3(2f, 0.7f, 3.4f), glass)
                    .Box(new Vector3(0f, 2.07f, -0.4f), new Vector3(2.1f, 0.18f, 3.2f), body)
                    .Box(new Vector3(0f, 0.75f, 2.85f), new Vector3(2.1f, 0.3f, 0.15f), chrome)
                    .Box(new Vector3(0f, 0.75f, -2.85f), new Vector3(2.1f, 0.3f, 0.15f), chrome)
                    .Box(new Vector3(0.9f, 1.55f, 2.6f), new Vector3(0.1f, 0.5f, 0.1f), Color.white)
                    .Box(new Vector3(0.9f, 1.9f, 2.45f), new Vector3(0.06f, 0.3f, 0.4f), ModeView.Red);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        kit.Box(new Vector3(x * 1.1f, 0.45f, z * 1.9f), new Vector3(0.35f, 0.9f, 0.9f), new Color(0.03f, 0.03f, 0.03f));
                _limo = kit.Build("Limo", _o.transform).transform;
                LimoTarget.Attach(_limo.gameObject);
                _limo.position = at;
            }
            _limo.position = Vector3.Lerp(_limo.position, at, Time.deltaTime * 8f);
            _limo.rotation = Quaternion.Slerp(_limo.rotation, Quaternion.LookRotation(way), Time.deltaTime * 4f);
        }

        private readonly Transform[] _samples = new Transform[3];

        /// <summary>Muestras a extraer: columna verde que gira donde hay que pararse.</summary>
        internal void Samples()
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = _o._match.MissionSpots[i];
                if (_samples[i] == null)
                {
                    if (at == Vector3.zero) continue;
                    var kit = new MeshKit()
                        .Cylinder(Vector3.zero, 1.6f, 0.08f, new Color(0.15f, 0.8f, 0.35f), 16)
                        .Box(new Vector3(0f, 1.6f, 0f), new Vector3(0.7f, 1.1f, 0.7f), new Color(0.4f, 1f, 0.55f));
                    _samples[i] = kit.Build("Sample " + i, _o.transform, MeshKit.Glow(new Color(0.3f, 1f, 0.5f))).transform;
                }
                _samples[i].gameObject.SetActive(at != Vector3.zero);
                _samples[i].position = at;
                _samples[i].rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
        }

        // ---------------------------------------------------------------- refugio e infectados

        private Transform _refuge;

        internal void Refuge()
        {
            bool open = _o._match.Refuge;
            if (_refuge == null)
            {
                if (!open) return;
                Color floor = new Color(0.12f, 0.5f, 0.3f), post = new Color(0.55f, 0.6f, 0.65f), lamp = new Color(0.3f, 1f, 0.55f);
                var kit = new MeshKit().Cylinder(Vector3.zero, Zombies.RefugeRadius, 0.06f, floor, 24)
                    .Box(new Vector3(0f, 0.6f, 0f), new Vector3(2.2f, 1.2f, 0.9f), new Color(0.45f, 0.3f, 0.18f))
                    .Box(new Vector3(0f, 1.35f, 0f), new Vector3(2.4f, 0.14f, 1.1f), new Color(1f, 0.8f, 0.2f));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var at = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * Zombies.RefugeRadius;
                    kit.Box(at + Vector3.up * 0.9f, new Vector3(0.3f, 1.8f, 0.3f), post).Box(at + Vector3.up * 1.95f, new Vector3(0.45f, 0.3f, 0.45f), lamp);
                }
                _refuge = kit.Build("Refuge", _o.transform).transform;
            }
            _refuge.gameObject.SetActive(open);
            if (open) _refuge.position = _o._match.RefugeSpot;
        }

        private readonly Transform[] _props = new Transform[4], _cans = new Transform[MatchSetup.MaxSoldiers];

        private static MeshKit Can() => new MeshKit()
            .Cylinder(Vector3.zero, 0.45f, 1.1f, new Color(0.85f, 0.2f, 0.12f), 8)
            .Box(new Vector3(0f, 1.2f, 0f), new Vector3(0.3f, 0.2f, 0.3f), new Color(0.15f, 0.15f, 0.15f));

        /// <summary>Placas, consolas, bidones, generador y zona de evacuacion, segun el capitulo.</summary>
        internal void Puzzle(Goal goal)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = _o._match.MissionSpots[i];
                if (_props[i] == null)
                {
                    if (at == Vector3.zero) continue;
                    var kit = new MeshKit();
                    Color glow;
                    if (goal == Goal.Code)
                    {
                        glow = GroundView.CodeColors[i];
                        kit.Cylinder(Vector3.zero, 1.6f, 0.1f, glow, 16).Box(new Vector3(0f, 0.7f, 1.7f), new Vector3(1f, 1.4f, 0.4f), glow);
                    }
                    else if (goal == Goal.Plates) { glow = new Color(0.2f, 0.85f, 1f); kit.Cylinder(Vector3.zero, 1.8f, 0.14f, glow, 6); }
                    else if (goal == Goal.Escape)
                    {
                        glow = new Color(0.3f, 1f, 0.4f);
                        kit.Cylinder(Vector3.zero, 4f, 0.08f, new Color(0.1f, 0.5f, 0.2f), 20).Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.7f, 0.1f, 4f), glow)
                            .Box(new Vector3(-1.4f, 0.12f, 0f), new Vector3(0.7f, 0.1f, 4f), glow).Box(new Vector3(1.4f, 0.12f, 0f), new Vector3(0.7f, 0.1f, 4f), glow);
                    }
                    else if (i == 3)
                    {
                        glow = new Color(1f, 0.85f, 0.2f);
                        kit.Box(new Vector3(0f, 0.8f, 0f), new Vector3(2f, 1.6f, 1.4f), new Color(0.35f, 0.4f, 0.45f)).Box(new Vector3(0f, 2f, 0f), new Vector3(0.4f, 0.8f, 0.4f), glow)
                            .Cylinder(Vector3.zero, 2.4f, 0.05f, new Color(0.6f, 0.5f, 0.1f), 16);
                    }
                    else { glow = new Color(0.9f, 0.3f, 0.2f); kit = Can(); }
                    _props[i] = kit.Build("Puzzle " + i, _o.transform, MeshKit.Glow(glow * 0.6f)).transform;
                }
                _props[i].gameObject.SetActive(at != Vector3.zero);
                _props[i].position = at;
                if (goal == Goal.Code)   // las ya pisadas en orden quedan hundidas
                {
                    bool done = false;
                    for (int k = 0; k < _o._match.PuzzleStep; k++) done |= ChapterMechanics.CodeColor(_o._match.PuzzleSeed, k) == i;
                    _props[i].localScale = new Vector3(1f, done ? 0.3f : 1f, 1f);
                }
            }

            if (goal != Goal.Carry) return;
            for (int seat = 0; seat < MatchSetup.MaxSoldiers; seat++)
            {
                var p = Redes.Player.PlayerRegistry.BySeat(seat);
                bool carrying = p != null && p.Object != null && p.Object.IsValid && p.Carrying;
                if (_cans[seat] == null)
                {
                    if (!carrying) continue;
                    _cans[seat] = Can().Build("Carried " + seat, _o.transform).transform;
                }
                _cans[seat].gameObject.SetActive(carrying);
                if (carrying) _cans[seat].position = p.transform.position + Vector3.up * 2.6f;
            }
        }
    }
}
