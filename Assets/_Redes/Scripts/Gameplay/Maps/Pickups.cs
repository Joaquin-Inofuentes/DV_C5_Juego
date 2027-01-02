using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Maps
{
    public enum PickupKind { None, Shotgun, MachineGun, Sniper, Rocket, Triple, Health, Speed, Damage, Teleport, Medkit, Pills, Adrenaline, Defib, FireBottle, Lure, Frag, Harpoon, Ray, Claws, Flame, Minigun, Revolver, Smg, Assault, DoubleBarrel, Launcher, Cannon, Crossbow, Fan, Nova, Plasma, Sling, Stinger, Hammer, Marksman }

    public readonly struct Weapon
    {
        public readonly string Name;
        public readonly int Ammo, Damage, Pellets;
        public readonly float Cooldown, Speed, Spread, Life, Blast;
        public readonly bool Automatic;
        public readonly Color Color;
        /// <summary>A cuantos enemigos atraviesa cada bala.</summary>
        public readonly int Pierce;

        private Weapon(string name, int ammo, int damage, int pellets, float cooldown, float speed, float spread, float life, float blast, bool automatic, Color color, int pierce = 0)
        {
            Name = name; Ammo = ammo; Damage = damage; Pellets = pellets; Cooldown = cooldown; Speed = speed;
            Spread = spread; Life = life; Blast = blast; Automatic = automatic; Color = color; Pierce = pierce;
        }

        /// <summary>Las seis primeras van en el orden de PickupKind (0 = la pistola); las otras, desde Harpoon.</summary>
        public static readonly Weapon[] All =
        {
            new Weapon("PISTOLA", 0, 25, 1, 0.2f, 42f, 0f, 3f, 0f, false, Color.white),
            new Weapon("ESCOPETA", 6, 14, 5, 0.45f, 38f, 8f, 0.32f, 0f, false, new Color(1f, 0.55f, 0.1f)),
            new Weapon("AMETRALLADORA", 35, 11, 1, 0.11f, 46f, 0f, 1.2f, 0f, true, new Color(0.3f, 0.9f, 0.3f)),
            new Weapon("FRANCOTIRADOR", 4, 70, 1, 0.5f, 90f, 0f, 1f, 0f, false, new Color(0.3f, 0.65f, 1f)),
            new Weapon("COHETE", 3, 45, 1, 0.5f, 22f, 0f, 2f, 3.2f, false, new Color(1f, 0.2f, 0.2f)),
            new Weapon("TRIPLE", 10, 20, 3, 0.35f, 40f, 12f, 1f, 0f, false, new Color(0.95f, 0.35f, 1f)),
            new Weapon("ARPÓN", 7, 80, 1, 0.5f, 55f, 0f, 1f, 0f, false, new Color(0.2f, 0.85f, 0.8f), 8),
            new Weapon("MÁQUINA DE RAYOS", 45, 20, 1, 0.09f, 90f, 0f, 0.35f, 0f, true, new Color(0.5f, 0.9f, 1f), 3),
            new Weapon("GARRAS", 30, 40, 3, 0.24f, 30f, 25f, 0.11f, 0f, true, new Color(1f, 0.85f, 0.35f), 2),
            new Weapon("LANZALLAMAS", 80, 8, 3, 0.09f, 17f, 11f, 0.34f, 0f, true, new Color(1f, 0.45f, 0.05f), 2),
            new Weapon("METRALLETA PESADA", 90, 11, 1, 0.065f, 52f, 0f, 1f, 0f, true, new Color(0.7f, 0.75f, 0.85f)),
            new Weapon("REVÓLVER", 12, 55, 1, 0.28f, 55f, 0f, 2f, 0f, false, new Color(0.9f, 0.6f, 0.3f)),
            new Weapon("SUBFUSIL", 60, 9, 1, 0.075f, 44f, 0f, 0.8f, 0f, true, new Color(1f, 0.95f, 0.4f)),
            new Weapon("FUSIL DE ASALTO", 45, 18, 1, 0.13f, 55f, 0f, 1.4f, 0f, true, new Color(0.55f, 0.65f, 0.35f)),
            new Weapon("DOBLE CAÑÓN", 4, 18, 8, 0.5f, 36f, 6f, 0.3f, 0f, false, new Color(0.8f, 0.35f, 0.15f)),
            new Weapon("LANZAGRANADAS", 6, 35, 1, 0.45f, 18f, 0f, 0.8f, 2.8f, false, new Color(0.4f, 0.8f, 0.2f)),
            new Weapon("CAÑÓN", 2, 110, 1, 0.5f, 30f, 0f, 1.6f, 4.5f, false, new Color(0.35f, 0.35f, 0.45f)),
            new Weapon("BALLESTA", 10, 60, 1, 0.4f, 50f, 0f, 1.4f, 0f, false, new Color(0.65f, 0.45f, 0.2f), 2),
            new Weapon("ABANICO", 16, 13, 7, 0.4f, 34f, 14f, 0.5f, 0f, false, new Color(1f, 0.55f, 0.75f)),
            new Weapon("ESTRELLA", 8, 22, 12, 0.5f, 28f, 30f, 0.5f, 0f, false, new Color(1f, 0.85f, 0.1f)),
            new Weapon("PLASMA", 20, 30, 1, 0.22f, 26f, 0f, 1.6f, 1.6f, true, new Color(0.6f, 0.35f, 1f)),
            new Weapon("TIRACHINAS", 25, 22, 1, 0.24f, 24f, 0f, 1.2f, 0f, false, new Color(0.2f, 0.75f, 1f), 1),
            new Weapon("AGUIJÓN", 70, 6, 2, 0.08f, 60f, 5f, 0.9f, 0f, true, new Color(0.95f, 0.9f, 0.9f)),
            new Weapon("MARTILLO DE AIRE", 8, 60, 1, 0.5f, 20f, 0f, 0.22f, 2.6f, false, new Color(1f, 0.4f, 0.4f)),
            new Weapon("RIFLE DE TIRADOR", 14, 42, 1, 0.3f, 75f, 0f, 1.3f, 0f, false, new Color(0.25f, 0.55f, 0.45f), 1),
        };

        private const int Classic = 6;
        public static bool IsGun(PickupKind kind) => (kind > PickupKind.None && kind <= PickupKind.Triple) || kind >= PickupKind.Harpoon;
        public static int IndexOf(PickupKind kind) => kind >= PickupKind.Harpoon ? Classic + (kind - PickupKind.Harpoon) : IsGun(kind) ? (int)kind : 0;
        public static PickupKind KindOf(int index) => index >= Classic ? PickupKind.Harpoon + (index - Classic) : (PickupKind)index;
        public static PickupKind RandomGun() => KindOf(UnityEngine.Random.Range(1, All.Length));
    }

    /// <summary>Objetos que aparecen al azar. El host decide que y donde; el estado va en el arbitro de la partida.</summary>
    public static class Pickups
    {
        public const int Slots = 24;
        private const int Wanted = 18, Quick = 12;
        private const float SpawnEvery = 1.2f, Lifetime = 35f, Reach = 1.5f;
        public const float BoostSeconds = 7f;
        private static readonly float[] Born = new float[Slots];
        private static float _next;

        public static string Label(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Health: return "VIDA +50";
                case PickupKind.Speed: return "SUPERVELOCIDAD";
                case PickupKind.Damage: return "DAÑO DOBLE";
                case PickupKind.Teleport: return "¡TELETRANSPORTE!";
                case PickupKind.None: return "";
                case PickupKind.Medkit: return "BOTIQUÍN";
                case PickupKind.Pills: return "PASTILLAS";
                case PickupKind.Adrenaline: return "ADRENALINA";
                case PickupKind.Defib: return "REVIVIDOR";
                case PickupKind.FireBottle: return "TRAMPA DE OSO";
                case PickupKind.Lure: return "MINA";
                case PickupKind.Frag: return "TRAMPA DE OSO";
                default: return Weapon.All[Weapon.IndexOf(kind)].Name;
            }
        }

        public static Color ColorOf(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Health: return new Color(0.95f, 0.95f, 0.95f);
                case PickupKind.Speed: return new Color(1f, 0.9f, 0.15f);
                case PickupKind.Damage: return new Color(1f, 0.25f, 0.55f);
                case PickupKind.Teleport: return new Color(0.2f, 0.95f, 1f);
                case PickupKind.Medkit: return new Color(1f, 0.3f, 0.3f);
                case PickupKind.Pills: return new Color(0.6f, 1f, 0.6f);
                case PickupKind.Adrenaline: return new Color(1f, 0.75f, 0.2f);
                case PickupKind.Defib: return new Color(0.4f, 0.6f, 1f);
                case PickupKind.FireBottle: return new Color(1f, 0.45f, 0.1f);
                case PickupKind.Lure: return new Color(0.8f, 0.4f, 1f);
                case PickupKind.Frag: return new Color(0.45f, 0.55f, 0.3f);
                default: return Weapon.All[Weapon.IndexOf(kind)].Color;
            }
        }

        /// <summary>?demo=1: los nueve objetos de a uno, siempre en los mismos dos lugares (para mostrarlos todos).</summary>
        public static readonly bool Demo = Application.absoluteURL.Contains("demo=1");
        private static int _demo;

        public static void Reset()
        {
            _next = 0f;
            _demo = 0;
        }

        private static void DemoSpawn(MatchNetworkController match, float time, int free)
        {
            if (time < _next || _demo >= (int)PickupKind.Teleport || PlayerRegistry.Local == null) return;
            var kind = (PickupKind)(_demo + 1);
            int hurt = PlayerRegistry.Local.Health.CurrentHealth - 40;
            if (kind == PickupKind.Health && hurt > 0) PlayerRegistry.Local.Health.TakeHazard(hurt, Vector3.up);   // para que se vea la barra subir
            Vector3 spot = MapDefs.Center(MapDefs.Active) + new Vector3(_demo % 2 == 0 ? -4f : 4f, 0.05f, -12f);
            _demo++;
            _next = time + 1f;
            Born[free] = time;
            match.PickupSpots.Set(free, spot);
            match.PickupKinds.Set(free, (int)kind);
        }

        public static void HostTick(MatchNetworkController match)
        {
            float time = match.Elapsed;
            if (_next > time + SpawnEvery) _next = 0f;   // partida nueva

            int active = 0, free = -1;
            for (int i = 0; i < Slots; i++)
            {
                if (match.PickupKinds[i] == 0) { free = i; continue; }
                if (time - Born[i] > Lifetime || time < Born[i]) { match.PickupKinds.Set(i, 0); free = i; continue; }
                active++;

                Vector3 at = match.PickupSpots[i];
                var all = PlayerRegistry.All;
                for (int k = 0; k < all.Count; k++)
                {
                    NetworkPlayer p = all[k];
                    if (p == null || p.Object == null || !p.Object.IsValid || !p.Health.IsAlive || p.Infected > 0) continue;
                    Vector3 d = p.transform.position - at;
                    if (d.x * d.x + d.z * d.z > Reach * Reach) continue;
                    Give(match, p, (PickupKind)match.PickupKinds[i]);
                    match.PickupKinds.Set(i, 0);
                    active--;
                    break;
                }
            }

            if (Demo)
            {
                if (active == 0 && free >= 0) DemoSpawn(match, time, free);
                return;
            }
            if (free < 0 || active >= Wanted || (time < _next && active >= Quick)) return;
            if (!TryFindSpot(match, out Vector3 spot)) return;
            _next = time + SpawnEvery;
            Born[free] = time;
            match.PickupSpots.Set(free, spot);
            match.PickupKinds.Set(free, (int)(MatchSetup.Zombies ? SurvivorRoll() : Roll()));
            if (MatchSetup.Zombies && match.Rule == (int)Modes.Rule.Scarce) _next = time + SpawnEvery * 2.5f;
        }

        private static PickupKind Roll()
        {
            float r = Random.value;
            if (r < 0.72f) return Weapon.RandomGun();
            if (r < 0.82f) return PickupKind.Health;
            if (r < 0.89f) return PickupKind.Speed;
            if (r < 0.95f) return PickupKind.Damage;
            return PickupKind.Teleport;
        }

        private static PickupKind SurvivorRoll()
        {
            float r = Random.value;
            if (r < 0.45f) return Weapon.RandomGun();
            if (r < 0.64f) return (PickupKind)Random.Range((int)PickupKind.FireBottle, (int)PickupKind.Frag + 1);
            if (r < 0.76f) return PickupKind.Medkit;
            if (r < 0.86f) return PickupKind.Pills;
            if (r < 0.93f) return PickupKind.Adrenaline;
            return PickupKind.Defib;
        }

        private static void Give(MatchNetworkController match, NetworkPlayer p, PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Health: p.Health.Heal(50); break;
                case PickupKind.Speed: p.Movement.Boost(BoostSeconds); break;
                case PickupKind.Damage: p.Shooting.Boost(BoostSeconds); break;
                case PickupKind.Teleport:
                    if (TryFindSpot(match, out Vector3 to, p.transform.position)) p.Movement.Place(to);
                    break;
                case PickupKind.Medkit: Modes.Survivor.Give(p, Modes.Item.Medkit); break;
                case PickupKind.Pills: Modes.Survivor.Give(p, Modes.Item.Pills); break;
                case PickupKind.Adrenaline: Modes.Survivor.Give(p, Modes.Item.Adrenaline); break;
                case PickupKind.Defib: Modes.Survivor.Give(p, Modes.Item.Defib); break;
                case PickupKind.FireBottle: p.Traps = Mathf.Min(Modes.Shop.MaxOfEach, p.Traps + 1); break;
                case PickupKind.Lure: p.Mines = Mathf.Min(Modes.Shop.MaxOfEach, p.Mines + 1); break;
                case PickupKind.Frag: p.Traps = Mathf.Min(Modes.Shop.MaxOfEach, p.Traps + 1); break;
                default: p.Shooting.Equip(Weapon.IndexOf(kind)); break;
            }
            RedesLog.Info(RedesLog.TEST, $"pickup {kind} -> player {p.Object.InputAuthority}");
        }

        /// <summary>Un punto libre y con piso cerca de los lugares de aparicion, lejos de los jugadores y de otros objetos.</summary>
        private static bool TryFindSpot(MatchNetworkController match, out Vector3 spot, Vector3? farFrom = null)
        {
            var spawner = Object.FindAnyObjectByType<PlayerSpawner>();
            Vector3[] anchors = spawner != null ? spawner.Points() : MapDefs.SpawnPoints(MapDefs.Active);
            spot = default;
            if (anchors.Length == 0) return false;

            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector3 a = anchors[Random.Range(0, anchors.Length)];
                Vector3 b = anchors[Random.Range(0, anchors.Length)];
                Vector2 jitter = Random.insideUnitCircle * 5f;
                Vector3 p = Vector3.Lerp(a, b, Random.value) + new Vector3(jitter.x, 0f, jitter.y);

                if (!Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit ground, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (ground.point.y > a.y + 0.5f) continue;
                p.y = ground.point.y;
                if (MapDirector.Instance != null && MapDirector.Instance.Damage.IsHazard(p)) continue;
                if (Physics.CheckSphere(p + Vector3.up * 1.1f, 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (farFrom.HasValue && (p - farFrom.Value).sqrMagnitude < 144f) continue;

                bool crowded = false;
                foreach (NetworkPlayer other in PlayerRegistry.All)
                    if (other != null && (other.transform.position - p).sqrMagnitude < 36f) crowded = true;
                for (int i = 0; i < Slots; i++)
                    if (match.PickupKinds[i] != 0 && (match.PickupSpots[i] - p).sqrMagnitude < 9f) crowded = true;
                if (crowded) continue;

                spot = p;
                return true;
            }
            return false;
        }
    }
}
