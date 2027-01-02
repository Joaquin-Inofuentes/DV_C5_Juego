using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum UnitType { None, Soldier, Tank, Tower, Core, Grenadier, Medic, Rifleman, Kamikaze, Hound, Robot, Shielder, Sniper, Engineer, Mine, Drone, Officer, Carrier, Mortar, General, Shotgunner }

    /// <summary>
    /// MOBA y RTS: dos ejercitos y una base por bando. Igual que la horda, las unidades no son objetos de red: viajan
    /// como arreglos en el arbitro y solo el host decide. MOBA: oleadas por dos carriles y torres. RTS: se gana oro
    /// controlando tres puntos y cada bando compra tropas y les ordena atacar o defender.
    /// </summary>
    public partial class War
    {
        private WarMarch _warMarch;
        internal WarMarch Marching => _warMarch ?? (_warMarch = new WarMarch(this));

        private WarDamage _warDamage;
        internal WarDamage Combat => _warDamage ?? (_warDamage = new WarDamage(this));

        private WarEconomy _warEconomy;
        internal WarEconomy Trade => _warEconomy ?? (_warEconomy = new WarEconomy(this));

        private WarSetup _warSetup;
        internal WarSetup Setup => _warSetup ?? (_warSetup = new WarSetup(this));

        private WarSpecials _warSpecials;
        internal WarSpecials Specials => _warSpecials ?? (_warSpecials = new WarSpecials(this));

        public const int Slots = 96, Points = 5, ArmyCap = 12;
        private const int Auto = 64, AutoCap = 18;   // los subditos que salen solos: cuenta y tope aparte de lo que se compra
        private const float AutoEvery = 12f;
        internal float _nextAuto = 4f;
        public const int SoldierCost = 50, TankCost = 140, ShotgunnerCost = 80, MedicCost = 70;
        internal const float WaveEvery = 15f, IncomeEvery = 1f;

        //                                              -  Sol Tan Tow  Core Gre Med Rif Kam Hou Rob Shi Sni Eng Min Dro Off Car Mor  Gen
        private static readonly int[] Health = { 0, 60, 220, 600, 1500, 70, 60, 55, 45, 50, 240, 160, 60, 90, 20, 35, 130, 260, 140, 2600, 90 };
        internal static readonly int[] Damage = { 0, 5, 12, 12, 0, 18, 0, 6, 35, 8, 10, 7, 36, 4, 30, 3, 6, 4, 26, 16, 14 };
        internal static readonly float[] Reach = { 0f, 1.6f, 2.2f, 8f, 0f, 6.5f, 4.5f, 7f, 1.4f, 1.5f, 2.2f, 1.6f, 13f, 4f, 0f, 5f, 5f, 1.6f, 18f, 2.4f, 3.4f };
        internal static readonly float[] Speed = { 0f, 2.6f, 1.8f, 0f, 0f, 2.2f, 2.6f, 2.4f, 4.4f, 5f, 1.5f, 1.8f, 2f, 2.2f, 0f, 4f, 2.4f, 1.4f, 0f, 1.7f, 2.6f };
        public static readonly float[] Radius = { 0f, 0.5f, 0.9f, 1.2f, 2.2f, 0.5f, 0.5f, 0.5f, 0.5f, 0.45f, 0.9f, 0.7f, 0.5f, 0.5f, 0.4f, 0.4f, 0.5f, 1f, 0.9f, 1.4f, 0.55f };

        /// <summary>Puestos a tomar (en las mismas unidades que At: se estiran con el mapa).</summary>
        public static readonly Vector2[] PointSpots = { new Vector2(0f, -10f), new Vector2(0f, 0f), new Vector2(0f, 10f), new Vector2(-9f, 9f), new Vector2(9f, -9f) };
        internal const int ToWin = 3;   // puestos que hacen falta para tomar ventaja
        internal const float LaneZ = 7f, CoreX = 19.5f;

        internal static War _instance;
        internal readonly ControlPoints _points;
        internal readonly MatchNetworkController _match;
        internal readonly float[] _nextHit = new float[Slots];
        internal readonly int[] _lane = new int[Slots];
        internal float _nextWave, _nextIncome, _nextBuy, _nextRegen;
        internal bool _started;
        internal StoryChapter _story;
        internal int _cap = ArmyCap;
        internal readonly bool[] _guard = new bool[Slots];
        internal readonly Vector3[] _home = new Vector3[Slots];
        private float _nextReport = 30f;

        public War(MatchNetworkController match)
        {
            _points = new ControlPoints(match);
            _match = match;
            _instance = this;
        }

        internal static bool Moba => MatchSetup.Active == Mode.Moba;

        public static UnitType TypeOf(int kind) => (UnitType)(kind & 31);
        public static PlayerTeam SideOf(int kind) => (kind & 32) != 0 ? PlayerTeam.Red : PlayerTeam.Blue;
        private static int Kind(UnitType type, PlayerTeam team) => (int)type | (team == PlayerTeam.Red ? 32 : 0);
        public static bool IsStructure(UnitType type) => type == UnitType.Tower || type == UnitType.Core;
        /// <summary>Lo que camina (ni torres, ni bases, ni minas).</summary>
        public static bool IsTroop(UnitType type) => type != UnitType.None && type != UnitType.Mine && !IsStructure(type);
        internal static float Sign(PlayerTeam team) => team == PlayerTeam.Blue ? -1f : 1f;
        internal static PlayerTeam Other(PlayerTeam team) => team == PlayerTeam.Blue ? PlayerTeam.Red : PlayerTeam.Blue;
        /// <summary>En la historia los enemigos aguantan mas, y el General mucho mas.</summary>
        private static float Tough(int kind) => MatchSetup.Active == Mode.Rts && MatchSetup.RtsLevel > 0 && SideOf(kind) == PlayerTeam.Red && !IsStructure(TypeOf(kind))
            ? TypeOf(kind) == UnitType.General ? 3.2f : 1.3f : 1f;
        public static int MaxHealth(int kind) => Mathf.RoundToInt(Health[(int)TypeOf(kind)] * Tough(kind)) * (!Moba && TypeOf(kind) == UnitType.Core ? 2 : 1);

        public static Vector3 At(float x, float z) => MapDefs.Center(MapDefs.Active) + new Vector3(x * MapDefs.ScaleX, 0f, z * MapDefs.ScaleZ);
        public static Vector3 CorePlace(PlayerTeam team) => At(Sign(team) * CoreX, 0f);

        /// <summary>Los soldados aparecen delante de su base.</summary>
        public static Vector3[] Spawns(PlayerTeam team)
        {
            var spots = new Vector3[4];
            float[] z = { -4f, 4f, -7f, 7f };
            for (int i = 0; i < spots.Length; i++) spots[i] = At(Sign(team) * (CoreX - 3.5f), z[i]) + Vector3.up * 0.1f;
            return spots;
        }

        internal float Time_ => _match.Elapsed;

        private int Free()
        {
            for (int i = 0; i < Slots; i++) if (_match.UnitKinds[i] == 0) return i;
            return -1;
        }

        internal int Add(UnitType type, PlayerTeam team, Vector3 at, int lane = 0)
        {
            int slot = Free();
            if (slot < 0) return -1;
            _lane[slot] = lane;
            _guard[slot] = false;
            _nextHit[slot] = Specials._busy[slot] = Specials._stun[slot] = 0f;
            Specials._cycle[slot] = 0;
            Specials._special[slot] = Time_ + (type == UnitType.Mine ? 1.5f : 2f);
            _match.UnitSpots.Set(slot, at);
            _match.UnitHealth.Set(slot, MaxHealth(Kind(type, team)));
            _match.UnitKinds.Set(slot, Kind(type, team));
            return slot;
        }

        internal int Count(PlayerTeam team, UnitType type)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
                if (_match.UnitKinds[i] != 0 && SideOf(_match.UnitKinds[i]) == team && TypeOf(_match.UnitKinds[i]) == type) n++;
            return n;
        }

        /// <summary>Toda la tropa de un bando, comprada o no.</summary>
        internal int Army(PlayerTeam team) => Army(_match, team) + Autos(team);

        private int Autos(PlayerTeam team)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.UnitKinds[i];
                if (kind != 0 && (kind & Auto) != 0 && SideOf(kind) == team) n++;
            }
            return n;
        }

        /// <summary>La tropa comprada: es la unica que se muestra y la que tiene tope de compra.</summary>
        public static int Army(MatchNetworkController match, PlayerTeam team)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
            {
                int kind = match.UnitKinds[i];
                if (kind != 0 && (kind & Auto) == 0 && SideOf(kind) == team && IsTroop(TypeOf(kind))) n++;
            }
            return n;
        }

        internal int Troops(PlayerTeam team) => Army(team);






        public void HostTick()
        {
            if (!_started) Setup.Begin();
            if (Moba) Waves();
            else
            {
                Trade.Economy();
                if (MatchSetup.Active == Mode.Rts) Militia();
            }
            if (_story != null) { Setup.Assault(); Setup.Progress(); }
            if (_match.Phase != MatchPhase.Playing) return;
            Specials.Resolve();
            Regen();
            Marching.Units();
            if (Time_ >= _nextReport)
            {
                _nextReport += 30f;
                RedesLog.Warn(RedesLog.MATCH, $"[BAL] {MatchSetup.Active} t={Time_:0}s base={CoreHealth(_match, PlayerTeam.Blue)}/{CoreHealth(_match, PlayerTeam.Red)} towers={Towers(_match, PlayerTeam.Blue)}/{Towers(_match, PlayerTeam.Red)} level={_match.LevelBlue}/{_match.LevelRed} army={Army(PlayerTeam.Blue)}/{Army(PlayerTeam.Red)} gold={_match.GoldBlue}/{_match.GoldRed} points={ControlPoints.Held(_match, PlayerTeam.Blue)}/{ControlPoints.Held(_match, PlayerTeam.Red)}");
            }
        }

        private void Waves()
        {
            if (Time_ < _nextWave) return;
            _nextWave = Time_ + WaveEvery;
            int size = Time_ >= 90f ? 4 : 3, every = Time_ >= 170f ? 1 : Time_ >= 90f ? 2 : 4, wave = Mathf.FloorToInt(Time_ / WaveEvery);
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
                for (int lane = -1; lane <= 1; lane++)
                    for (int n = 0; n < (lane == 0 ? size - 2 : size) && InLane(team, lane) < (lane == 0 ? 3 : 6); n++)
                    {
                        // Cada tanto la oleada trae un blindado por carril, mas seguido hacia el final.
                        UnitType type = n == 0 && wave % every == every - 1 ? UnitType.Tank : n == size - 1 ? UnitType.Rifleman : UnitType.Soldier;
                        Add(type, team, At(Sign(team) * (CoreX - 3f - n * 1.3f), lane * LaneZ), lane);
                    }
        }

        /// <summary>RTS: cada tanto salen solos tres soldados por bando, uno por camino, ademas de los que se compran.</summary>
        private void Militia()
        {
            if (Time_ < _nextAuto) return;
            _nextAuto = Time_ + AutoEvery;
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
            {
                if (_story != null && team == PlayerTeam.Red) continue;   // la historia ya trae sus oleadas
                for (int lane = -1; lane <= 1 && Autos(team) < AutoCap; lane++)
                    Enlist(Add(UnitType.Soldier, team, At(Sign(team) * (CoreX - 3f), lane * 3f), lane));
            }
        }

        internal void Enlist(int slot)
        {
            if (slot >= 0) _match.UnitKinds.Set(slot, _match.UnitKinds[slot] | Auto);
        }

        private int InLane(PlayerTeam team, int lane)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.UnitKinds[i];
                if (kind != 0 && SideOf(kind) == team && IsTroop(TypeOf(kind)) && _lane[i] == lane) n++;
            }
            return n;
        }





        /// <summary>Cerca de la propia base se recupera vida; en MOBA el nivel del equipo cura en cualquier lado.</summary>
        private void Regen()
        {
            if (Time_ < _nextRegen) return;
            _nextRegen = Time_ + 1f;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || !p.Health.IsAlive) continue;
                if (Flat(p.transform.position - CorePlace(p.Team)).magnitude < 7f) p.Health.Heal(10);
                else if (Moba) p.Health.Heal(((p.Team == PlayerTeam.Blue ? _match.LevelBlue : _match.LevelRed) - 1) / 2);
            }
        }

        internal static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }













        /// <summary>A donde apunta la flecha amarilla: en RTS, el punto mas cercano sin tomar hasta tener dos.</summary>
        public static Vector3 Objective(MatchNetworkController match, PlayerTeam team, Vector3 from)
        {
            Vector3 best = CorePlace(Other(team));
            StoryChapter story = Moba ? null : Story.At(match.Level);
            if (story != null)
            {
                if (story.Goal == StoryGoal.Survive) return CorePlace(team);
                if (story.Goal == StoryGoal.Boss)
                    for (int i = 0; i < Slots; i++) if (match.UnitKinds[i] == Kind(UnitType.General, Other(team))) return match.UnitSpots[i];
                if (story.Goal == StoryGoal.Destroy && ControlPoints.Held(match, team) >= 1) return Towers(match, Other(team)) > 0 ? At(14f, 0f) : best;
                if (story.Goal == StoryGoal.Capture && ControlPoints.Held(match, team) >= ToWin) return At(0f, 0f);
            }
            if (Moba)
            {
                // Con las dos torres en pie la base no recibe dano: primero la torre mas cercana.
                if (Towers(match, Other(team)) < 2) return best;
                float closest = float.MaxValue;
                for (int i = 0; i < Slots; i++)
                {
                    if (match.UnitKinds[i] != Kind(UnitType.Tower, Other(team))) continue;
                    float d = Flat(match.UnitSpots[i] - from).sqrMagnitude;
                    if (d < closest) { closest = d; best = match.UnitSpots[i]; }
                }
                return best;
            }
            if (ControlPoints.Held(match, team) >= ToWin) return Towers(match, Other(team)) > 0 ? At(-Sign(team) * 14f, 0f) : best;
            float near = float.MaxValue;
            for (int p = 0; p < Points; p++)
            {
                if (match.PointHold[p] == (team == PlayerTeam.Blue ? 100 : -100)) continue;
                Vector3 spot = At(PointSpots[p].x, PointSpots[p].y);
                float d = Flat(spot - from).sqrMagnitude;
                if (d < near) { near = d; best = spot; }
            }
            return best;
        }



        public static int Towers(MatchNetworkController match, PlayerTeam team)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++) if (match.UnitKinds[i] == Kind(UnitType.Tower, team)) n++;
            return n;
        }

        /// <summary>Vida de la base en porcentaje.</summary>
        public static int CoreHealth(MatchNetworkController match, PlayerTeam team)
        {
            for (int i = 0; i < Slots; i++)
                if (match.UnitKinds[i] == Kind(UnitType.Core, team)) return Mathf.CeilToInt(match.UnitHealth[i] * 100f / MaxHealth((int)UnitType.Core));
            return 0;
        }

        /// <summary>IA de los soldados: en MOBA empujan su carril; en RTS toman puntos o van a la base enemiga.</summary>
        public static Vector3 BotGoal(MatchNetworkController match, NetworkPlayer self, out float near)
        {
            PlayerTeam team = self.Team;
            near = 6f;
            if (MatchSetup.Active == Mode.Rts)
            {
                int troops = 0;
                for (int i = 0; i < Slots; i++)
                    if (match.UnitKinds[i] != 0 && SideOf(match.UnitKinds[i]) == team && IsTroop(TypeOf(match.UnitKinds[i]))) troops++;
                // Solo van a la base cuando hay tropa que acompanar; si no, a tomar puntos.
                if (self.Seat / 2 % 2 == 0 || troops < 4)
                    for (int p = 0; p < Points; p++)
                    {
                        int at = (p + self.Seat) % Points;
                        if (match.PointHold[at] == (team == PlayerTeam.Blue ? 100 : -100)) continue;
                        near = 2f;
                        return At(PointSpots[at].x, PointSpots[at].y);
                    }
                if (match.Elapsed < 120f) { near = 4f; return At(Sign(team) * 6f, 0f); }   // sin asaltos al principio
                return Towers(match, Other(team)) > 0 ? At(-Sign(team) * 14f, 0f) : CorePlace(Other(team));
            }
            // Con poca vida vuelven a la base a curarse (35/85 para que no duden en la puerta).
            Vector3 home = CorePlace(team);
            bool healing = Flat(self.transform.position - home).magnitude < 7f;
            if (self.Health.CurrentHealth < (healing ? 85 : 35)) { near = 5f; return home; }
            float lane = self.Seat / 2 % 2 == 0 ? LaneZ : -LaneZ;
            // Detras de la tropa propia mas adelantada del carril, para no entrar solo bajo las torres.
            float front = -13f;
            for (int i = 0; i < Slots; i++)
            {
                int kind = match.UnitKinds[i];
                if (kind == 0 || SideOf(kind) != team || !IsTroop(TypeOf(kind))) continue;
                Vector3 spot = match.UnitSpots[i] - MapDefs.Center(MapDefs.Active);
                if (Mathf.Abs(spot.z - lane) < 5f) front = Mathf.Max(front, spot.x * -Sign(team));
            }
            near = 3f;
            return At(-Sign(team) * (front - 1.5f), lane);
        }
    }

    public class UnitTarget : MonoBehaviour, IDamageable
    {
        /// <summary>La caja de impacto de la tropa numero index, sobre el cuerpo que dibuja la vista.</summary>
        public static void Attach(GameObject body, int index, int kind)
        {
            UnitType type = War.TypeOf(kind);
            body.AddComponent<Rigidbody>().isKinematic = true;
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.radius = War.Radius[(int)type];
            capsule.height = 3.4f;
            capsule.center = new Vector3(0f, 1.6f, 0f);
            var target = body.AddComponent<UnitTarget>();
            target.Index = index;
            target.Team = War.SideOf(kind);
            if (!War.IsStructure(type))
            {
                // Las tropas no encierran a los soldados: capa propia que no choca con ellos.
                body.layer = 13;
                Physics.IgnoreLayerCollision(13, 0);
            }
        }

        public int Index;
        public PlayerTeam Team;
        public bool IsAlive => gameObject.activeSelf;
        public void TakeDamage(int amount, int attackerSeat) => WarDamage.Hit(Index, amount, attackerSeat);
    }
}
