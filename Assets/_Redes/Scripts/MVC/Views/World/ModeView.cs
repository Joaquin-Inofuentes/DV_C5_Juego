using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Lo que cada modo agrega al escenario (banderas, limusina, zombies), dibujado desde el estado del arbitro.</summary>
    public class ModeView : MonoBehaviour
    {
        private static readonly Color Blue = new Color(0.25f, 0.55f, 1f), Red = new Color(1f, 0.2f, 0.15f);
        private static IEnemyAnimator Motion => EnemyAnimators.Current;

        private MatchNetworkController _match;
        private readonly Transform[] _flags = new Transform[2];
        private Transform _limo;
        private readonly Transform[] _zombies = new Transform[Zombies.Slots];
        private readonly int[] _kinds = new int[Zombies.Slots], _health = new int[Zombies.Slots];

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            if (MatchSetup.Active == Mode.Flags) Flags();
            else if (MatchSetup.Active == Mode.Escort) Limo();
            else if (MatchSetup.Zombies)
            {
                Horde();
                Downed();
                Calls();
                Ground();
                Refuge();
                if (MatchSetup.Active == Mode.Versus) Infected();
                if (MatchSetup.Active == Mode.Campaign)
                {
                    Goal goal = Campaign.At(_match.Level).Goal;
                    if (goal == Goal.Samples) Samples();
                    else if (goal >= Goal.Plates) Puzzle(goal);
                }
            }
        }

        private void Flags()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_flags[i] == null)
                {
                    Color color = i == 0 ? Blue : Red;
                    var kit = new MeshKit()
                        .Cylinder(Vector3.zero, 0.12f, 4.4f, new Color(0.85f, 0.85f, 0.85f), 6)
                        .Box(new Vector3(0.85f, 3.8f, 0f), new Vector3(1.6f, 1f, 0.12f), color);
                    _flags[i] = kit.Build("Flag " + i, transform, MeshKit.Glow(color)).transform;
                    _flags[i].localScale = Vector3.one * 1.7f;   // grande: es lo que hay que mirar
                }
                Vector3 at = _match.FlagSpots[i];
                if (at == Vector3.zero) { _flags[i].gameObject.SetActive(false); continue; }
                _flags[i].gameObject.SetActive(true);
                bool carried = _match.FlagCarriers[i] > 0;
                var carrier = carried ? Redes.Player.PlayerRegistry.BySeat(_match.FlagCarriers[i] - 1) : null;
                _flags[i].position = carrier != null ? carrier.transform.position + new Vector3(-0.5f, 1.2f, -0.3f) : at;
                _flags[i].rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f + i) * 15f, 0f);
            }
        }

        private void Limo()
        {
            Vector3 at = Objectives.OnPath(_match.LimoTravel, out Vector3 way);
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
                    .Box(new Vector3(0.9f, 1.9f, 2.45f), new Vector3(0.06f, 0.3f, 0.4f), Red);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        kit.Box(new Vector3(x * 1.1f, 0.45f, z * 1.9f), new Vector3(0.35f, 0.9f, 0.9f), new Color(0.03f, 0.03f, 0.03f));
                _limo = kit.Build("Limo", transform).transform;
                LimoTarget.Attach(_limo.gameObject);
                _limo.position = at;
            }
            _limo.position = Vector3.Lerp(_limo.position, at, Time.deltaTime * 8f);
            _limo.rotation = Quaternion.Slerp(_limo.rotation, Quaternion.LookRotation(way), Time.deltaTime * 4f);
        }

        private readonly Transform[] _rings = new Transform[MatchSetup.MaxSoldiers], _fills = new Transform[MatchSetup.MaxSoldiers], _samples = new Transform[3];

        private Transform Disc(string name, float radius, float height, Color color)
        {
            var disc = new MeshKit().Cylinder(Vector3.zero, radius, height, color, 16).Build(name, transform, MeshKit.Glow(color));
            return disc.transform;
        }

        /// <summary>Sobre cada caido: aro amarillo que late y un disco verde que crece mientras lo levantan.</summary>
        private void Downed()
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
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletToast(string text);
#else
        private static void TabletToast(string text) { }
#endif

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
                if (down && !_wasDown[seat] && p != me) TabletToast("¡" + p.Nickname + " cayó! Acércate para levantarlo");
                // Se levanto con alguien al lado (no es una reaparicion): destello y sonido para el equipo.
                if (valid && !down && _wasDown[seat] && _helped[seat] > 0.5f)
                {
                    Vector3 up = p.transform.position;
                    Color green = new Color(0.3f, 1f, 0.45f);
                    Fx.Ring(up, green, 5f, 0.8f);
                    Fx.Sparks(up + Vector3.up, green, 50);
                    UiSounds.Play(Cue.RankUp);
                    TabletToast(p == me ? "¡Te levantaron!" : "¡" + p.Nickname + " está de pie!");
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

        /// <summary>Muestras a extraer: columna verde que gira donde hay que pararse.</summary>
        private void Samples()
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = _match.MissionSpots[i];
                if (_samples[i] == null)
                {
                    if (at == Vector3.zero) continue;
                    var kit = new MeshKit()
                        .Cylinder(Vector3.zero, 1.6f, 0.08f, new Color(0.15f, 0.8f, 0.35f), 16)
                        .Box(new Vector3(0f, 1.6f, 0f), new Vector3(0.7f, 1.1f, 0.7f), new Color(0.4f, 1f, 0.55f));
                    _samples[i] = kit.Build("Sample " + i, transform, MeshKit.Glow(new Color(0.3f, 1f, 0.5f))).transform;
                }
                _samples[i].gameObject.SetActive(at != Vector3.zero);
                _samples[i].position = at;
                _samples[i].rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
        }

        // ---------------------------------------------------------------- refugio e infectados

        private Transform _refuge;

        private void Refuge()
        {
            bool open = _match.Refuge;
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
                _refuge = kit.Build("Refuge", transform).transform;
            }
            _refuge.gameObject.SetActive(open);
            if (open) _refuge.position = _match.RefugeSpot;
        }

        private readonly Transform[] _bodies = new Transform[MatchSetup.MaxSoldiers];
        private readonly int[] _bodyKinds = new int[MatchSetup.MaxSoldiers];
        private readonly Redes.Player.NetworkPlayer[] _bodyOwners = new Redes.Player.NetworkPlayer[MatchSetup.MaxSoldiers];

        /// <summary>Al que juega de infectado se le esconde el soldado y se le pone el cuerpo del monstruo.</summary>
        private void Infected()
        {
            for (int seat = 0; seat < MatchSetup.MaxSoldiers; seat++)
            {
                var p = Redes.Player.PlayerRegistry.BySeat(seat);
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                int kind = p.Infected;
                if (_bodyOwners[seat] == p && _bodyKinds[seat] == kind)
                {
                    if (_bodies[seat] != null) _bodies[seat].gameObject.SetActive(p.Health.IsAlive);
                    continue;
                }
                _bodyOwners[seat] = p;
                _bodyKinds[seat] = kind;
                if (_bodies[seat] != null) Destroy(_bodies[seat].gameObject);
                SoldierAnimators.Of(p.gameObject).Show(kind == 0);
                if (kind == 0) continue;
                var go = new GameObject("Infected body");
                go.transform.SetParent(p.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = EnemyModels.Mesh(kind);
                go.AddComponent<MeshRenderer>().sharedMaterial = Motion.Paint(0f);
                go.transform.localScale = Vector3.one * Enemies.All[kind].Size;
                _bodies[seat] = go.transform;
            }
        }

        // ---------------------------------------------------------------- suelo y puzzles

        private static readonly Color[] PoolColors = { Color.clear, new Color(0.4f, 0.75f, 0.1f), new Color(0.9f, 0.35f, 0.05f), new Color(1f, 0.6f, 0.1f), new Color(0.95f, 0.15f, 0.1f), new Color(0.6f, 0.3f, 0.9f), new Color(0.75f, 0.75f, 0.8f), new Color(0.35f, 0.45f, 0.2f), new Color(0.45f, 0.1f, 0.7f), new Color(0.15f, 0.75f, 1f), Color.clear, Color.clear, Color.clear };
        public static readonly Color[] CodeColors = { new Color(0.2f, 0.45f, 1f), new Color(1f, 0.2f, 0.15f), new Color(0.2f, 0.85f, 0.3f), new Color(1f, 0.8f, 0.1f) };
        private readonly Transform[] _pools = new Transform[Zombies.Pools];
        private readonly int[] _poolKinds = new int[Zombies.Pools];
        private Transform _ping;
        private int _pings, _blasts;
        private float _pingUntil;

        /// <summary>El charco de acido llega volando desde la boca del que escupio.</summary>
        private void Glob(Vector3 at)
        {
            float best = 16f * 16f;
            Vector3? mouth = null;
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind <= 0 || kind >= Enemies.Count || (Enemies.All[kind].Trait != Trait.Spit && Enemies.All[kind].Trait != Trait.Ink && Enemies.All[kind].Trait != Trait.Shock)) continue;
                float d = (_match.ZombieSpots[i] - at).sqrMagnitude;
                if (d < best) { best = d; mouth = _match.ZombieSpots[i] + Vector3.up * 2.2f * Enemies.All[kind].Size; }
            }
            if (mouth.HasValue) Gore.Spit(mouth.Value, at, new Color(0.45f, 0.95f, 0.15f));
        }

        private void Ground()
        {
            for (int i = 0; i < Zombies.Pools; i++)
            {
                int kind = _match.PoolKinds[i];
                if (kind != _poolKinds[i])
                {
                    if (_pools[i] != null) Destroy(_pools[i].gameObject);
                    _pools[i] = null;
                    _poolKinds[i] = kind;
                    if (kind > 0 && kind < (int)PoolKind.Bear)   // las trampas y la torreta las dibuja DefenseView
                    {
                        _pools[i] = Disc("Pool " + i, Zombies.PoolRadius((PoolKind)kind), 0.07f + i * 0.003f, PoolColors[kind]);
                        _pools[i].position = _match.PoolSpots[i];
                        if (kind == (int)PoolKind.Acid) Glob(_match.PoolSpots[i]);
                    }
                }
                if (_pools[i] == null) continue;
                _pools[i].position = _match.PoolSpots[i];
                float beat = kind >= (int)PoolKind.Ink || kind == (int)PoolKind.Warning || kind == (int)PoolKind.Lure ? 14f : 5f;
                _pools[i].localScale = Vector3.one * (0.92f + Mathf.Sin(Time.time * beat + i) * 0.08f);
            }

            if (_match.BlastCount != _blasts)
            {
                _blasts = _match.BlastCount;
                MapDirector.Explode(_match.BlastSpot, 4f);
            }

            // Marca compartida: la ve todo el equipo.
            if (_match.PingCount != _pings)
            {
                _pings = _match.PingCount;
                _pingUntil = Time.time + 5f;
                if (_ping == null)
                    _ping = new MeshKit().Box(new Vector3(0f, 4.6f, 0f), new Vector3(0.5f, 1.4f, 0.5f), Color.white)
                        .Box(new Vector3(0f, 3.5f, 0f), new Vector3(0.5f, 0.5f, 0.5f), Color.white)
                        .Build("Ping", transform, MeshKit.Glow(new Color(1f, 0.9f, 0.2f))).transform;
            }
            if (_ping == null) return;
            _ping.gameObject.SetActive(Time.time < _pingUntil);
            _ping.position = _match.PingSpot + Vector3.up * Mathf.Sin(Time.time * 6f) * 0.25f;
        }

        private readonly Transform[] _props = new Transform[4], _cans = new Transform[MatchSetup.MaxSoldiers];

        private static MeshKit Can() => new MeshKit()
            .Cylinder(Vector3.zero, 0.45f, 1.1f, new Color(0.85f, 0.2f, 0.12f), 8)
            .Box(new Vector3(0f, 1.2f, 0f), new Vector3(0.3f, 0.2f, 0.3f), new Color(0.15f, 0.15f, 0.15f));

        /// <summary>Placas, consolas, bidones, generador y zona de evacuacion, segun el capitulo.</summary>
        private void Puzzle(Goal goal)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = _match.MissionSpots[i];
                if (_props[i] == null)
                {
                    if (at == Vector3.zero) continue;
                    var kit = new MeshKit();
                    Color glow;
                    if (goal == Goal.Code)
                    {
                        glow = CodeColors[i];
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
                    _props[i] = kit.Build("Puzzle " + i, transform, MeshKit.Glow(glow * 0.6f)).transform;
                }
                _props[i].gameObject.SetActive(at != Vector3.zero);
                _props[i].position = at;
                if (goal == Goal.Code)   // las ya pisadas en orden quedan hundidas
                {
                    bool done = false;
                    for (int k = 0; k < _match.PuzzleStep; k++) done |= Zombies.CodeColor(_match.PuzzleSeed, k) == i;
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
                    _cans[seat] = Can().Build("Carried " + seat, transform).transform;
                }
                _cans[seat].gameObject.SetActive(carrying);
                if (carrying) _cans[seat].position = p.transform.position + Vector3.up * 2.6f;
            }
        }

        private readonly float[] _flash = new float[Zombies.Slots];

        private class Corpse { public Transform Body; public float At; public Quaternion From; public Vector3 Spot; public float Spin; }
        private readonly System.Collections.Generic.List<Corpse> _corpses = new System.Collections.Generic.List<Corpse>();
        private const int MaxCorpses = 16;
        private const float CorpseSeconds = 1.6f;

        /// <summary>El cuerpo que queda: sale despedido, cae girando y se hunde.</summary>
        private void Fall(Transform z)
        {
            if (_corpses.Count >= MaxCorpses) return;
            var go = new GameObject("Corpse");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = z.GetComponent<MeshFilter>().sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MeshKit.Solid;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = z.localScale;
            go.transform.SetPositionAndRotation(z.position, z.rotation);
            _corpses.Add(new Corpse { Body = go.transform, At = Time.time, From = z.rotation, Spot = z.position, Spin = Random.Range(-160f, 160f) });
        }

        private void Corpses()
        {
            for (int i = _corpses.Count - 1; i >= 0; i--)
            {
                Corpse c = _corpses[i];
                float t = (Time.time - c.At) / CorpseSeconds;
                if (t >= 1f) { Destroy(c.Body.gameObject); _corpses.RemoveAt(i); continue; }
                Motion.Die(c.Body, c.Spot, c.From, c.Spin, t);
            }
        }

        private readonly Transform[] _lives = new Transform[Zombies.Slots];
        private readonly int[] _full = new int[Zombies.Slots];

        /// <summary>Barra de vida finita sobre cada enemigo herido.</summary>
        private void Life(int i, Vector3 at, Enemy type, bool hidden)
        {
            float part = Mathf.Clamp01((float)_match.ZombieHealth[i] / _full[i]);
            bool show = part < 1f && !hidden && !type.Boss;
            if (_lives[i] == null)
            {
                if (!show) return;
                _lives[i] = new MeshKit().Box(Vector3.zero, new Vector3(1f, 0.05f, 0.09f), Color.white).Build("Life", transform, MeshKit.Glow(new Color(1f, 0.3f, 0.2f))).transform;
            }
            _lives[i].gameObject.SetActive(show);
            float full = 1.4f * type.Size;
            _lives[i].position = at + new Vector3(-full * (1f - part) / 2f, 2.9f * type.Size, 0f);
            _lives[i].localScale = new Vector3(full * part, 1f, 1f);
        }

        private void Horde()
        {
            Corpses();
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                Transform z = _zombies[i];
                if (kind == 0)
                {
                    if (z != null && z.gameObject.activeSelf)
                    {
                        VFXManager.Instance?.PlayBlood(z.position + Vector3.up * 1.6f, Vector3.up, 1.5f);
                        Fall(z);
                        int was = _kinds[i];
                        if (was > 0 && was < Enemies.Count && was != Enemies.Nest) Gore.Burst(z.position, Enemies.All[was].Skin, Enemies.All[was].Size);
                        z.gameObject.SetActive(false);
                    }
                    if (_lives[i] != null) _lives[i].gameObject.SetActive(false);
                    _kinds[i] = 0;
                    continue;
                }

                Vector3 at = _match.ZombieSpots[i];
                if (z == null)
                {
                    var go = new GameObject("Zombie " + i);
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>();
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = Motion.Paint(0f);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    ZombieTarget.Attach(go, i);
                    _zombies[i] = z = go.transform;
                    _kinds[i] = 0;
                }
                if (kind >= Enemies.Count) continue;
                Enemy type = Enemies.All[kind];
                if (_kinds[i] != kind)
                {
                    _kinds[i] = kind;
                    _health[i] = _full[i] = Mathf.Max(1, _match.ZombieHealth[i]);
                    z.GetComponent<MeshFilter>().sharedMesh = EnemyModels.Mesh(kind);
                    z.localScale = Vector3.one * type.Size;
                    ZombieTarget.Fit(z, type);
                    z.gameObject.SetActive(true);
                    z.position = at;
                }

                if (kind == Enemies.Nest)
                {
                    Motion.Pulse(z, type.Size, i);
                    if (_match.ZombieHealth[i] < _health[i]) VFXManager.Instance?.PlayBlood(at + Vector3.up * 1.6f, Vector3.up, 0.7f);
                    _health[i] = _match.ZombieHealth[i];
                    continue;
                }

                Vector3 move = at - z.position;
                move.y = 0f;
                var shown = z.GetComponent<MeshRenderer>();
                bool hidden = type.Trait == Trait.Stalker && Redes.Player.PlayerRegistry.Local != null && (Redes.Player.PlayerRegistry.Local.transform.position - at).sqrMagnitude > Enemies.StalkerSightSqr;
                if (shown.enabled == hidden) shown.enabled = !hidden;
                Motion.Walk(z, move, at, type.Size, i, _flash[i] - Time.time);
                if (_match.ZombieHealth[i] < _health[i])
                {
                    VFXManager.Instance?.PlayHit(at + Vector3.up * 2f, Quaternion.identity);
                    _flash[i] = Time.time + EnemyAnimators.HitSeconds;
                }
                Life(i, at, type, hidden);
                Material wanted = Motion.Paint(_flash[i] - Time.time);
                if (shown.sharedMaterial != wanted) shown.sharedMaterial = wanted;
                _health[i] = _match.ZombieHealth[i];
            }
        }
    }
}
