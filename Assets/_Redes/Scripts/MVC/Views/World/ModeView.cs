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
        private static Mesh[] _meshes;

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
                _limo.gameObject.AddComponent<Rigidbody>().isKinematic = true;
                var box = _limo.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.3f, 0f);
                box.size = new Vector3(2.3f, 2.4f, 5.7f);
                _limo.gameObject.layer = 6;
                _limo.gameObject.AddComponent<LimoTarget>();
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

        /// <summary>Un solo dibujo por zombie: cuerpo entero en una malla compartida por tipo, animado con balanceo.</summary>
        private static Mesh ZombieMesh(int kind)
        {
            if (_meshes == null) _meshes = new Mesh[Enemies.Count];
            if (_meshes[kind] != null) return _meshes[kind];
            Enemy e = Enemies.All[kind];
            var kit = new MeshKit();
            if (kind == Enemies.Nest)
                kit.Cylinder(Vector3.zero, 1f, 0.5f, new Color(0.25f, 0.05f, 0.12f), 8)
                    .Cylinder(Vector3.zero, 0.65f, 1.4f, e.Skin, 8)
                    .Box(new Vector3(0f, 1.6f, 0f), new Vector3(0.6f, 0.6f, 0.6f), new Color(1f, 0.55f, 0.65f));
            else Figure(kit, e);
            var temp = kit.Build("Zombie", null);
            _meshes[kind] = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            return _meshes[kind];
        }

        private static void Box(MeshKit kit, float x, float y, float z, float w, float h, float d, Color color) =>
            kit.Box(new Vector3(x, y, z), new Vector3(w, h, d), color);

        /// <summary>Cuerpo segun la forma y, encima, lo que lo distingue.</summary>
        private static void Figure(MeshKit kit, Enemy e)
        {
            Color skin = Color.Lerp(e.Skin, Color.white, 0.2f), cloth = Color.Lerp(e.Skin, Color.black, 0.18f), bone = new Color(0.9f, 0.86f, 0.74f), eye = e.Boss ? new Color(1f, 0.15f, 0.1f) : new Color(1f, 0.85f, 0.2f);
            float head = 2.68f, front = 0.18f, back = -0.35f, shoulder = 2.05f;
            switch (e.Body)
            {
                case Body.Crawler:
                    Box(kit, 0f, 0.9f, -0.1f, 0.9f, 0.6f, 1.5f, cloth);
                    for (int x = -1; x <= 1; x += 2) { Box(kit, x * 0.6f, 0.45f, 0.55f, 0.24f, 0.9f, 0.24f, skin); Box(kit, x * 0.55f, 0.4f, -0.75f, 0.28f, 0.8f, 0.3f, skin); }
                    head = 1.3f; front = 0.85f; back = -0.5f; shoulder = 1.3f;
                    break;
                case Body.Beast:
                    Box(kit, 0f, 1.1f, -0.1f, 0.6f, 0.6f, 1.8f, skin);
                    for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) Box(kit, x * 0.3f, 0.45f, z * 0.65f, 0.2f, 0.9f, 0.2f, cloth);
                    head = 1.55f; front = 1f; back = -0.9f; shoulder = 1.4f;
                    break;
                case Body.Fat:
                    Box(kit, -0.35f, 0.45f, 0f, 0.4f, 0.9f, 0.45f, cloth); Box(kit, 0.35f, 0.45f, 0f, 0.4f, 0.9f, 0.45f, cloth);
                    kit.Cylinder(new Vector3(0f, 0.8f, 0f), 0.85f, 1.5f, skin, 9);
                    Box(kit, -0.95f, 1.7f, 0.2f, 0.25f, 0.9f, 0.3f, cloth); Box(kit, 0.95f, 1.7f, 0.2f, 0.25f, 0.9f, 0.3f, cloth);
                    head = 2.55f; back = -0.75f; shoulder = 2.1f;
                    break;
                case Body.Tall:
                    Box(kit, -0.2f, 0.85f, 0f, 0.22f, 1.7f, 0.25f, cloth); Box(kit, 0.2f, 0.85f, 0f, 0.22f, 1.7f, 0.25f, cloth);
                    Box(kit, 0f, 2.25f, 0f, 0.65f, 1.2f, 0.4f, cloth);
                    Box(kit, -0.48f, 1.9f, 0.15f, 0.16f, 1.5f, 0.18f, skin); Box(kit, 0.48f, 1.9f, 0.15f, 0.16f, 1.5f, 0.18f, skin);
                    head = 3.15f; back = -0.25f; shoulder = 2.6f;
                    break;
                case Body.Hulk:
                    Box(kit, -0.4f, 0.55f, 0f, 0.5f, 1.1f, 0.55f, cloth); Box(kit, 0.4f, 0.55f, 0f, 0.5f, 1.1f, 0.55f, cloth);
                    Box(kit, 0f, 1.85f, 0f, 1.7f, 1.5f, 0.95f, skin);
                    Box(kit, -1.15f, 1.55f, 0.35f, 0.5f, 1.8f, 0.55f, cloth); Box(kit, 1.15f, 1.55f, 0.35f, 0.5f, 1.8f, 0.55f, cloth);
                    head = 2.85f; front = 0.4f; back = -0.55f; shoulder = 2.45f;
                    break;
                default:
                    Box(kit, -0.28f, 0.6f, 0f, 0.34f, 1.2f, 0.4f, cloth); Box(kit, 0.28f, 0.6f, 0.15f, 0.34f, 1.2f, 0.4f, cloth);
                    Box(kit, 0f, 1.75f, 0.05f, 1f, 1.15f, 0.6f, cloth);
                    Box(kit, -0.66f, 2.05f, 0.6f, 0.26f, 0.26f, 1.2f, skin); Box(kit, 0.66f, 1.95f, 0.55f, 0.26f, 0.26f, 1.15f, skin);
                    break;
            }
            Box(kit, 0f, head, front, 0.66f, 0.66f, 0.62f, skin);
            for (int x = -1; x <= 1; x += 2)
            {
                kit.Ball(new Vector3(x * 0.16f, head + 0.08f, front + 0.31f), new Vector3(0.15f, x < 0 ? 0.17f : 0.13f, 0.09f), Redes.Art.Pastel.Snow);
                kit.Ball(new Vector3(x * 0.15f, head + 0.07f, front + 0.39f), new Vector3(0.07f, 0.08f, 0.05f), e.Boss ? Redes.Art.Pastel.Berry : Redes.Art.Pastel.Ink);
            }
            Box(kit, 0f, head - 0.18f, front + 0.31f, 0.34f, 0.12f, 0.06f, new Color(0.3f, 0.28f, 0.42f));
            for (int x = -1; x <= 1; x += 2) Box(kit, x * 0.09f, head - 0.15f, front + 0.34f, 0.09f, 0.1f, 0.05f, Color.white);
            switch (e.Gear)
            {
                case Gear.Horns:
                    for (int x = -1; x <= 1; x += 2) { Box(kit, x * 0.34f, head + 0.45f, front, 0.14f, 0.5f, 0.14f, bone); Box(kit, x * 0.48f, head + 0.72f, front, 0.14f, 0.3f, 0.14f, bone); }
                    break;
                case Gear.Spikes:
                    for (int i = -1; i <= 1; i++) Box(kit, i * 0.45f, shoulder + 0.35f, back, 0.18f, 0.7f, 0.18f, bone);
                    break;
                case Gear.Helmet:
                    Box(kit, 0f, head + 0.36f, front, 0.82f, 0.28f, 0.8f, new Color(0.95f, 0.75f, 0.1f));
                    break;
                case Gear.Sacks:
                    kit.Cylinder(new Vector3(-0.35f, shoulder - 0.7f, back - 0.15f), 0.34f, 0.8f, new Color(0.75f, 0.95f, 0.3f), 8)
                        .Cylinder(new Vector3(0.35f, shoulder - 0.45f, back - 0.15f), 0.28f, 0.65f, new Color(0.95f, 0.85f, 0.3f), 8);
                    break;
                case Gear.Hood:
                    Box(kit, 0f, head + 0.12f, front - 0.14f, 0.86f, 0.86f, 0.56f, cloth);
                    break;
                case Gear.Shield:
                    Box(kit, 0f, 1.5f, front + 0.85f, 1.5f, 2f, 0.14f, new Color(0.55f, 0.65f, 0.75f));
                    Box(kit, 0f, 2.1f, front + 0.93f, 0.8f, 0.22f, 0.05f, new Color(0.15f, 0.2f, 0.3f));
                    break;
                case Gear.Tail:
                    Box(kit, 0f, 1f, back - 0.5f, 0.18f, 0.18f, 1f, skin);
                    Box(kit, 0f, 0.7f, back - 1.1f, 0.14f, 0.14f, 0.6f, cloth);
                    break;
                case Gear.LongArm:
                    Box(kit, 0.85f, shoulder, 0.9f, 0.34f, 0.34f, 2.1f, skin);
                    Box(kit, 0.85f, shoulder, 2.05f, 0.55f, 0.55f, 0.4f, cloth);
                    break;
                case Gear.Bell:
                    kit.Cylinder(new Vector3(0f, shoulder + 0.3f, back - 0.2f), 0.55f, 0.9f, new Color(0.85f, 0.65f, 0.2f), 8);
                    break;
                case Gear.Crown:
                    for (int i = 0; i < 5; i++) Box(kit, -0.32f + i * 0.16f, head + 0.45f + (i % 2) * 0.12f, front, 0.1f, 0.32f, 0.1f, new Color(1f, 0.8f, 0.2f));
                    break;
                case Gear.Blades:
                    for (int x = -1; x <= 1; x += 2)
                    {
                        Box(kit, x * 0.85f, shoulder - 0.2f, 1.15f, 0.08f, 0.22f, 1.7f, new Color(0.92f, 0.95f, 1f));
                        Box(kit, x * 0.85f, shoulder + 0.05f, 1.95f, 0.08f, 0.5f, 0.2f, new Color(0.92f, 0.95f, 1f));
                    }
                    break;
                case Gear.Wings:
                    for (int x = -1; x <= 1; x += 2)
                    {
                        Box(kit, x * 0.85f, shoulder + 0.25f, back - 0.1f, 1.1f, 0.6f, 0.08f, cloth);
                        Box(kit, x * 1.55f, shoulder + 0.6f, back - 0.1f, 0.55f, 0.45f, 0.07f, skin);
                    }
                    break;
                case Gear.Lantern:
                    Box(kit, -0.8f, shoulder - 0.9f, 0.7f, 0.36f, 0.5f, 0.36f, new Color(1f, 0.9f, 0.4f));
                    break;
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
                var soldier = Redes.Art.SoldierRig.Of(p.gameObject);
                if (soldier.Body != null) soldier.Body.enabled = kind == 0;
                if (kind == 0) continue;
                var go = new GameObject("Infected body");
                go.transform.SetParent(p.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = ZombieMesh(kind);
                go.AddComponent<MeshRenderer>().sharedMaterial = MeshKit.Walker;
                go.transform.localScale = Vector3.one * Enemies.All[kind].Size;
                _bodies[seat] = go.transform;
            }
        }

        // ---------------------------------------------------------------- suelo y puzzles

        private static readonly Color[] PoolColors = { Color.clear, new Color(0.4f, 0.75f, 0.1f), new Color(0.9f, 0.35f, 0.05f), new Color(1f, 0.6f, 0.1f), new Color(0.95f, 0.15f, 0.1f), new Color(0.6f, 0.3f, 0.9f), new Color(0.75f, 0.75f, 0.8f), new Color(0.35f, 0.45f, 0.2f) };
        public static readonly Color[] CodeColors = { new Color(0.2f, 0.45f, 1f), new Color(1f, 0.2f, 0.15f), new Color(0.2f, 0.85f, 0.3f), new Color(1f, 0.8f, 0.1f) };
        private readonly Transform[] _pools = new Transform[Zombies.Pools];
        private readonly int[] _poolKinds = new int[Zombies.Pools];
        private Transform _ping;
        private int _pings, _blasts;
        private float _pingUntil;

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
                    if (kind > 0)
                    {
                        _pools[i] = Disc("Pool " + i, Zombies.PoolRadius((PoolKind)kind), 0.07f + i * 0.003f, PoolColors[kind]);
                        _pools[i].position = _match.PoolSpots[i];
                    }
                }
                if (_pools[i] == null) continue;
                _pools[i].position = _match.PoolSpots[i];
                float beat = kind == (int)PoolKind.Warning || kind == (int)PoolKind.Lure ? 14f : 5f;
                _pools[i].localScale = Vector3.one * (0.92f + Mathf.Sin(Time.time * beat + i) * 0.08f);
            }

            if (_match.BlastCount != _blasts)
            {
                _blasts = _match.BlastCount;
                for (int i = 0; i < Zombies.Pools; i++)
                    if (_pools[i] != null && (_poolKinds[i] == (int)PoolKind.Frag || _poolKinds[i] == (int)PoolKind.Lure)) MapDirector.Explode(_pools[i].position, 4f);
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
                float fall = Mathf.Clamp01(t * 3f);
                c.Body.rotation = c.From * Quaternion.Euler(-92f * fall * fall, c.Spin * fall, 0f);
                Vector3 back = c.From * Vector3.back;
                back.y = 0f;
                c.Body.position = c.Spot + back * (1.6f * (1f - (1f - fall) * (1f - fall))) + Vector3.up * (Bounce(fall) * 1.3f - Mathf.Clamp01(t * 2f - 1f) * 1.4f);
            }
        }

        /// <summary>Un salto grande y dos rebotes cada vez mas chicos.</summary>
        private static float Bounce(float t) =>
            t < 0.55f ? Mathf.Sin(t / 0.55f * Mathf.PI) : t < 0.82f ? Mathf.Sin((t - 0.55f) / 0.27f * Mathf.PI) * 0.4f : Mathf.Sin((t - 0.82f) / 0.18f * Mathf.PI) * 0.15f;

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
                        z.gameObject.SetActive(false);
                    }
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
                    renderer.sharedMaterial = MeshKit.Walker;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    go.AddComponent<Rigidbody>().isKinematic = true;
                    go.AddComponent<CapsuleCollider>();
                    go.AddComponent<ZombieTarget>().Index = i;
                    _zombies[i] = z = go.transform;
                    _kinds[i] = 0;
                }
                if (kind >= Enemies.Count) continue;
                Enemy type = Enemies.All[kind];
                if (_kinds[i] != kind)
                {
                    _kinds[i] = kind;
                    _health[i] = _match.ZombieHealth[i];
                    z.GetComponent<MeshFilter>().sharedMesh = ZombieMesh(kind);
                    z.localScale = Vector3.one * type.Size;
                    var capsule = z.GetComponent<CapsuleCollider>();
                    capsule.center = new Vector3(0f, 1.6f, 0f);
                    capsule.height = 3.2f;
                    capsule.radius = type.Radius / type.Size;
                    z.gameObject.SetActive(true);
                    z.position = at;
                }

                if (kind == Enemies.Nest)
                {
                    z.localScale = Vector3.one * type.Size * (1f + Mathf.Sin(Time.time * 4f + i) * 0.07f);
                    if (_match.ZombieHealth[i] < _health[i]) VFXManager.Instance?.PlayBlood(at + Vector3.up * 1.6f, Vector3.up, 0.7f);
                    _health[i] = _match.ZombieHealth[i];
                    continue;
                }

                Vector3 move = at - z.position;
                move.y = 0f;
                var shown = z.GetComponent<MeshRenderer>();
                bool hidden = type.Trait == Trait.Stalker && Redes.Player.PlayerRegistry.Local != null && (Redes.Player.PlayerRegistry.Local.transform.position - at).sqrMagnitude > 42f;
                if (shown.enabled == hidden) shown.enabled = !hidden;
                if (move.sqrMagnitude > 0.02f) z.forward = Vector3.Slerp(z.forward, move.normalized, Time.deltaTime * 8f);
                float yaw = z.eulerAngles.y;
                z.position = Vector3.Lerp(z.position, at, Time.deltaTime * 10f);
                z.rotation = Quaternion.Euler(6f, yaw, Mathf.Sin(Time.time * 7f + i) * 7f);
                float squash = Mathf.Clamp01((_flash[i] - Time.time) / 0.18f);
                z.localScale = Vector3.Scale(Vector3.one * type.Size, new Vector3(1f + 0.22f * squash, 1f - 0.2f * squash, 1f + 0.22f * squash));
                if (_match.ZombieHealth[i] < _health[i])
                {
                    VFXManager.Instance?.PlayHit(at + Vector3.up * 2f, Quaternion.identity);
                    _flash[i] = Time.time + 0.18f;
                }
                // Titila en blanco al recibir un golpe.
                Material wanted = Time.time < _flash[i] && Mathf.Repeat(_flash[i] - Time.time, 0.09f) < 0.05f ? MeshKit.Glow(Color.white) : MeshKit.Walker;
                if (shown.sharedMaterial != wanted) shown.sharedMaterial = wanted;
                _health[i] = _match.ZombieHealth[i];
            }
        }
    }
}
