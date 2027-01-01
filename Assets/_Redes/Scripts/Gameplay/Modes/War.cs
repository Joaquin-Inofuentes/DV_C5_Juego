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
        public const int Slots = 96, Points = 5, ArmyCap = 12;
        private const int Auto = 64, AutoCap = 18;   // los subditos que salen solos: cuenta y tope aparte de lo que se compra
        private const float AutoEvery = 12f;
        private float _nextAuto = 4f;
        public const int SoldierCost = 50, TankCost = 140, ShotgunnerCost = 80, MedicCost = 70;
        private readonly float[] _lastCommand = { -99f, -99f };
        private const float WaveEvery = 15f, IncomeEvery = 1f;

        //                                              -  Sol Tan Tow  Core Gre Med Rif Kam Hou Rob Shi Sni Eng Min Dro Off Car Mor  Gen
        private static readonly int[] Health = { 0, 60, 220, 600, 1500, 70, 60, 55, 45, 50, 240, 160, 60, 90, 20, 35, 130, 260, 140, 2600, 90 };
        private static readonly int[] Damage = { 0, 5, 12, 12, 0, 18, 0, 6, 35, 8, 10, 7, 36, 4, 30, 3, 6, 4, 26, 16, 14 };
        private static readonly float[] Reach = { 0f, 1.6f, 2.2f, 8f, 0f, 6.5f, 4.5f, 7f, 1.4f, 1.5f, 2.2f, 1.6f, 13f, 4f, 0f, 5f, 5f, 1.6f, 18f, 2.4f, 3.4f };
        private static readonly float[] Speed = { 0f, 2.6f, 1.8f, 0f, 0f, 2.2f, 2.6f, 2.4f, 4.4f, 5f, 1.5f, 1.8f, 2f, 2.2f, 0f, 4f, 2.4f, 1.4f, 0f, 1.7f, 2.6f };
        public static readonly float[] Radius = { 0f, 0.5f, 0.9f, 1.2f, 2.2f, 0.5f, 0.5f, 0.5f, 0.5f, 0.45f, 0.9f, 0.7f, 0.5f, 0.5f, 0.4f, 0.4f, 0.5f, 1f, 0.9f, 1.4f, 0.55f };

        /// <summary>Puestos a tomar (en las mismas unidades que At: se estiran con el mapa).</summary>
        public static readonly Vector2[] PointSpots = { new Vector2(0f, -10f), new Vector2(0f, 0f), new Vector2(0f, 10f), new Vector2(-9f, 9f), new Vector2(9f, -9f) };
        private const int ToWin = 3;   // puestos que hacen falta para tomar ventaja
        private const float LaneZ = 7f, CoreX = 19.5f;

        private static War _instance;
        private readonly MatchNetworkController _match;
        private readonly float[] _nextHit = new float[Slots], _capture = new float[Points];
        private readonly int[] _lane = new int[Slots];
        private float _nextWave, _nextIncome, _nextBuy, _nextRegen;
        private int _xpBlue, _xpRed;
        private static readonly int[] LevelXp = { 15, 45, 90, 150, 225 };
        private bool _started;
        private StoryChapter _story;
        private int _cap = ArmyCap;
        private float _holding;
        private readonly bool[] _guard = new bool[Slots];
        private readonly Vector3[] _home = new Vector3[Slots];
        private float _nextReport = 30f;

        public War(MatchNetworkController match)
        {
            _match = match;
            _instance = this;
        }

        private static bool Moba => MatchSetup.Active == Mode.Moba;

        public static UnitType TypeOf(int kind) => (UnitType)(kind & 31);
        public static PlayerTeam SideOf(int kind) => (kind & 32) != 0 ? PlayerTeam.Red : PlayerTeam.Blue;
        private static int Kind(UnitType type, PlayerTeam team) => (int)type | (team == PlayerTeam.Red ? 32 : 0);
        public static bool IsStructure(UnitType type) => type == UnitType.Tower || type == UnitType.Core;
        /// <summary>Lo que camina (ni torres, ni bases, ni minas).</summary>
        public static bool IsTroop(UnitType type) => type != UnitType.None && type != UnitType.Mine && !IsStructure(type);
        private static float Sign(PlayerTeam team) => team == PlayerTeam.Blue ? -1f : 1f;
        private static PlayerTeam Other(PlayerTeam team) => team == PlayerTeam.Blue ? PlayerTeam.Red : PlayerTeam.Blue;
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

        private float Time_ => _match.Elapsed;

        private int Free()
        {
            for (int i = 0; i < Slots; i++) if (_match.UnitKinds[i] == 0) return i;
            return -1;
        }

        private int Add(UnitType type, PlayerTeam team, Vector3 at, int lane = 0)
        {
            int slot = Free();
            if (slot < 0) return -1;
            _lane[slot] = lane;
            _guard[slot] = false;
            _nextHit[slot] = _busy[slot] = _stun[slot] = 0f;
            _cycle[slot] = 0;
            _special[slot] = Time_ + (type == UnitType.Mine ? 1.5f : 2f);
            _match.UnitSpots.Set(slot, at);
            _match.UnitHealth.Set(slot, MaxHealth(Kind(type, team)));
            _match.UnitKinds.Set(slot, Kind(type, team));
            return slot;
        }

        private int Count(PlayerTeam team, UnitType type)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
                if (_match.UnitKinds[i] != 0 && SideOf(_match.UnitKinds[i]) == team && TypeOf(_match.UnitKinds[i]) == type) n++;
            return n;
        }

        /// <summary>Toda la tropa de un bando, comprada o no.</summary>
        private int Army(PlayerTeam team) => Army(_match, team) + Autos(team);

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

        private int Troops(PlayerTeam team) => Army(team);

        private void Begin()
        {
            _started = true;
            for (int i = 0; i < Slots; i++) _match.UnitKinds.Set(i, 0);
            for (int i = 0; i < Points; i++) _match.PointHold.Set(i, 0);
            _match.GoldBlue = _match.GoldRed = 100;
            _match.LevelBlue = _match.LevelRed = 1;
            _pending.Clear();
            _nextAuto = 4f;
            _story = MatchSetup.Active == Mode.Rts ? Story.At(_match.Level) : null;
            _cap = _story != null ? _story.Cap + 2 : ArmyCap;
            if (_story != null) { Prepare(); return; }
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
            {
                Add(UnitType.Core, team, CorePlace(team));
                if (Moba)
                {
                    Add(UnitType.Tower, team, At(Sign(team) * 8f, LaneZ));
                    Add(UnitType.Tower, team, At(Sign(team) * 8f, -LaneZ));
                }
                else Add(UnitType.Tower, team, At(Sign(team) * 14f, 0f));
            }
            _nextWave = 2f;
        }

        /// <summary>El campo de un capitulo: la base propia de siempre y del otro lado quien defiende.</summary>
        private void Prepare()
        {
            Add(UnitType.Core, PlayerTeam.Blue, CorePlace(PlayerTeam.Blue));
            Add(UnitType.Tower, PlayerTeam.Blue, At(-14f, 0f));
            // En todos los capitulos hay base enemiga: derribarla tambien gana.
            Add(UnitType.Core, PlayerTeam.Red, CorePlace(PlayerTeam.Red));
            for (int t = 0; t < _story.Towers; t++) Add(UnitType.Tower, PlayerTeam.Red, At(14f, _story.Towers == 1 ? 0f : t == 0 ? -5f : 5f));
            // La guardia en dos filas; del jefe hay uno solo.
            for (int n = 0; n < _story.Guards.Length * 2; n++)
            {
                UnitType type = _story.Guards[n % _story.Guards.Length];
                bool back = n >= _story.Guards.Length;
                if (back && type == UnitType.General) continue;
                Vector3 post = At(type == UnitType.Mortar ? (back ? 17f : 16f) : (back ? 12.5f : 8f) + n % 2 * 2f, (n % _story.Guards.Length - (_story.Guards.Length - 1) / 2f) * 3.2f + (back ? 1.6f : 0f));
                post = Clear(post);
                int slot = Add(type, PlayerTeam.Red, post);
                if (slot < 0) continue;
                _guard[slot] = true;
                _home[slot] = post;
            }
            _nextWave = 14f;
            _holding = 0f;
        }

        /// <summary>Los mapas de la historia tienen obstaculos: nadie aparece metido en uno.</summary>
        private static Vector3 Clear(Vector3 spot)
        {
            for (int n = 0; n < 16; n++)
            {
                Vector3 at = spot + new Vector3((n / 2 % 2 == 0 ? -1f : 1f) * (n / 4) * 1.4f, 0f, (n % 2 == 0 ? 1f : -1f) * ((n + 3) / 4) * 1.4f);
                if (!Physics.CheckSphere(at + Vector3.up * 1.2f, 0.6f, ~(1 << 13), QueryTriggerInteraction.Ignore)) return at;
            }
            return spot;
        }

        private void Assault()
        {
            if (Time_ < _nextWave) return;
            _nextWave = Time_ + _story.Every * 0.8f;
            // Cuantos mas soldados hay del lado propio, mas enemigos vienen.
            int count = Mathf.RoundToInt(_story.Wave.Length * (0.6f + 0.15f * MatchSetup.Size) * 2f);
            for (int n = 0; n < count && Troops(PlayerTeam.Red) < _cap * 2; n++)
                Add(_story.Wave[n % _story.Wave.Length], PlayerTeam.Red, Clear(At(17f - n % 3 * 1.2f, Random.Range(-8f, 8f))));
        }

        private void Progress()
        {
            if (_story.Goal == StoryGoal.Survive)
            {
                _match.StoryLeft = Mathf.Max(0, Mathf.CeilToInt(_story.Hold - Time_));
                if (Time_ >= _story.Hold) _match.Finish(PlayerTeam.Blue, -1, false);
            }
            else if (_story.Goal == StoryGoal.Capture)
            {
                _holding = Held(_match, PlayerTeam.Blue) >= ToWin ? _holding + _match.Runner.DeltaTime : 0f;
                _match.StoryLeft = Mathf.Max(0, Mathf.CeilToInt(_story.Hold - _holding));
                if (_holding >= _story.Hold) _match.Finish(PlayerTeam.Blue, -1, false);
            }
        }

        public void HostTick()
        {
            if (!_started) Begin();
            if (Moba) Waves();
            else
            {
                Economy();
                if (MatchSetup.Active == Mode.Rts) Militia();
            }
            if (_story != null) { Assault(); Progress(); }
            if (_match.Phase != MatchPhase.Playing) return;
            Resolve();
            Regen();
            Units();
            if (Time_ >= _nextReport)
            {
                _nextReport += 30f;
                RedesLog.Warn(RedesLog.MATCH, $"[BAL] {MatchSetup.Active} t={Time_:0}s base={CoreHealth(_match, PlayerTeam.Blue)}/{CoreHealth(_match, PlayerTeam.Red)} towers={Towers(_match, PlayerTeam.Blue)}/{Towers(_match, PlayerTeam.Red)} level={_match.LevelBlue}/{_match.LevelRed} army={Army(PlayerTeam.Blue)}/{Army(PlayerTeam.Red)} gold={_match.GoldBlue}/{_match.GoldRed} points={Held(_match, PlayerTeam.Blue)}/{Held(_match, PlayerTeam.Red)}");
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

        private void Enlist(int slot)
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

        private void Economy()
        {
            float dt = _match.Runner.DeltaTime;
            for (int p = 0; p < Points; p++)
            {
                Vector3 spot = At(PointSpots[p].x, PointSpots[p].y);
                int blue = Around(spot, PlayerTeam.Blue), red = Around(spot, PlayerTeam.Red);
                if (blue > 0 && red == 0) _capture[p] = Mathf.Min(100f, _capture[p] + 14f * dt);
                else if (red > 0 && blue == 0) _capture[p] = Mathf.Max(-100f, _capture[p] - 14f * dt);
                _match.PointHold.Set(p, Mathf.RoundToInt(_capture[p]));
            }
            if (Time_ >= _nextIncome)
            {
                _nextIncome = Time_ + IncomeEvery;
                _match.GoldBlue += Mathf.RoundToInt((6 + 2 * Held(_match, PlayerTeam.Blue)) * DifficultyDirector.BotSkill(PlayerTeam.Blue));
                // En la historia llegan refuerzos cuando el ejercito propio quedo diezmado.
                if (_story != null && Army(PlayerTeam.Blue) < 4) _match.GoldBlue += 8;
                _match.GoldRed += Mathf.RoundToInt((6 + 2 * Held(_match, PlayerTeam.Red)) * DifficultyDirector.BotSkill(PlayerTeam.Red));
            }
            if (Time_ < _nextBuy) return;
            _nextBuy = Time_ + 3f;
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
                if (_story == null || team == PlayerTeam.Blue) Commander(team);
        }

        /// <summary>El bando sin personas lo manda la IA; con personas, un lugarteniente gasta solo el oro que se acumula.</summary>
        private void Commander(PlayerTeam team)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].IsBot && all[i].Team == team && !(SplitScreen.Split && all[i].Seat == 1))
                {
                    float last = _lastCommand[team == PlayerTeam.Blue ? 0 : 1];
                    int purse = team == PlayerTeam.Blue ? _match.GoldBlue : _match.GoldRed;
                    // Quien todavia no toco un boton recibe la ayuda completa de la IA.
                    if (last < 0f) { if (Time_ < 15f) return; break; }
                    // Despues de mandar, solo compra soldados si hace rato que no toca nada, y deja para un blindado.
                    if (Time_ - last > 20f && purse >= SoldierCost + TankCost) Buy(team, UnitType.Soldier, true);
                    return;
                }
            int gold = team == PlayerTeam.Blue ? _match.GoldBlue : _match.GoldRed;
            if (gold >= TankCost && Random.value < 0.5f) Buy(team, UnitType.Tank, true);
            // Con tropa suficiente la IA ahorra para un blindado.
            else if (gold >= SoldierCost && (gold > TankCost || Army(team) < 6))
                Buy(team, Count(team, UnitType.Medic) == 0 && Army(team) >= 4 ? UnitType.Medic : Random.value < 0.3f ? UnitType.Shotgunner : UnitType.Soldier, true);
        }

        public static int Held(MatchNetworkController match, PlayerTeam team)
        {
            int n = 0;
            for (int p = 0; p < Points; p++) if (match.PointHold[p] == (team == PlayerTeam.Blue ? 100 : -100)) n++;
            return n;
        }

        private int Around(Vector3 spot, PlayerTeam team)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.UnitKinds[i];
                if (kind != 0 && SideOf(kind) == team && Flat(_match.UnitSpots[i] - spot).magnitude < 3.5f) n++;
            }
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Team == team && all[i].Health.IsAlive && Flat(all[i].transform.position - spot).magnitude < 3.5f) n++;
            return n;
        }

        private void Buy(PlayerTeam team, UnitType type, bool alone = false)
        {
            int cost = type == UnitType.Tank ? TankCost : type == UnitType.Shotgunner ? ShotgunnerCost : type == UnitType.Medic ? MedicCost : SoldierCost;
            int gold = team == PlayerTeam.Blue ? _match.GoldBlue : _match.GoldRed;
            if (gold < cost || (alone ? Army(team) : Army(_match, team)) >= ArmyCap) return;
            // Cada compra toma uno de los tres caminos.
            int slot = Add(type, team, At(Sign(team) * (CoreX - 3f), Random.Range(-3f, 3f)), Random.Range(-1, 2));
            if (slot < 0) return;
            if (alone) Enlist(slot);
            if (team == PlayerTeam.Blue) _match.GoldBlue -= cost;
            else _match.GoldRed -= cost;
        }

        /// <summary>Botones de mando de una persona (solo cuentan en el host y en RTS).</summary>
        public static void Command(NetworkPlayer who, InputButton button)
        {
            var self = _instance;
            if (self == null || MatchSetup.Active != Mode.Rts || !self._match.Object.HasStateAuthority || !self._started) return;
            if (button == InputButton.BuySoldier) self.Buy(who.Team, UnitType.Soldier);
            else if (button == InputButton.BuyTank) self.Buy(who.Team, UnitType.Tank);
            else if (button == InputButton.More) self.Buy(who.Team, UnitType.Shotgunner);
            else if (button == InputButton.Ready) self.Buy(who.Team, UnitType.Medic);
            else return;
            self._lastCommand[who.Team == PlayerTeam.Blue ? 0 : 1] = self.Time_;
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

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static readonly float[] Turns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f };
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private static bool Wall(Vector3 at, Vector3 way)
        {
            int count = Physics.SphereCastNonAlloc(at + Vector3.up * 1.2f, 0.45f, way, Hits, 1.2f, ~(1 << 13), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponentInParent<NetworkPlayer>() == null && Hits[i].collider.GetComponent<UnitTarget>() == null) return true;
            return false;
        }

        /// <summary>A donde marcha una unidad que no tiene enemigos cerca.</summary>
        private Vector3 March(int i, Vector3 at, PlayerTeam team)
        {
            Vector3 enemy = CorePlace(Other(team));
            if (Moba)
            {
                // Por su carril hasta pasar la torre enemiga y despues contra la base.
                float ahead = (at.x - MapDefs.Center(MapDefs.Active).x) * -Sign(team) / MapDefs.ScaleX;
                return ahead < 11f ? At(-Sign(team) * 12f, _lane[i] * LaneZ) : enemy;
            }
            // Siempre se ataca. Solo en el capitulo de tomar los tres puntos las tropas van a por ellos.
            // En RTS primero cruzan el medio por su camino (arriba, centro o abajo).
            if (_story == null && (at.x - MapDefs.Center(MapDefs.Active).x) * -Sign(team) < -2f) return At(0f, _lane[i] * LaneZ * 1.4f);
            if (_story == null || _story.Goal != StoryGoal.Capture) return Count(Other(team), UnitType.Tower) > 0 ? At(-Sign(team) * 14f, 0f) : enemy;
            // Capturar: al punto que todavia no es propio; si son todos propios, a cuidar la base.
            Vector3 best = At(Sign(team) * 12f, 0f);
            float near = float.MaxValue;
            for (int p = 0; p < Points; p++)
            {
                if (_match.PointHold[p] == (team == PlayerTeam.Blue ? 100 : -100)) continue;
                Vector3 spot = At(PointSpots[p].x, PointSpots[p].y);
                float d = Flat(spot - at).sqrMagnitude;
                if (d < near) { near = d; best = spot; }
            }
            return best;
        }

        private void Units()
        {
            float step = _match.Runner.DeltaTime;
            var all = PlayerRegistry.All;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.UnitKinds[i];
                UnitType type = TypeOf(kind);
                if (kind == 0 || type == UnitType.Core) continue;
                PlayerTeam team = SideOf(kind);
                Vector3 at = _match.UnitSpots[i];
                if (Time_ < _stun[i]) continue;

                // Unidad enemiga mas cercana; las torres atienden primero a las tropas y despues a las personas.
                int foe = -1;
                NetworkPlayer hero = null;
                float sight = type == UnitType.Tower ? Reach[(int)type] : Mathf.Max(_guard[i] ? 10f : 6f, Reach[(int)type]);
                if (type == UnitType.General) sight = 16f;
                float best = sight;
                for (int k = 0; k < Slots; k++)
                {
                    int other = _match.UnitKinds[k];
                    if (other == 0 || SideOf(other) == team || TypeOf(other) == UnitType.Mine || Shielded(_match, k)) continue;
                    float d = Flat(_match.UnitSpots[k] - at).magnitude - Radius[(int)TypeOf(other)];
                    if (d < best) { best = d; foe = k; }
                }
                if (foe < 0 || type != UnitType.Tower)
                    for (int k = 0; k < all.Count; k++)
                    {
                        if (all[k] == null || all[k].Team == team || !all[k].Health.IsAlive) continue;
                        // Perros y drones van por las personas antes que por la tropa.
                        float d = Flat(all[k].transform.position - at).magnitude - 0.6f - (type == UnitType.Hound || type == UnitType.Drone ? 3f : 0f) + (Moba && type != UnitType.Tower ? 2f : 0f);
                        if (d < best) { best = d; hero = all[k]; foe = -1; }
                    }

                bool found = foe >= 0 || hero != null;
                Vector3? enemy = hero != null ? hero.transform.position : foe >= 0 ? _match.UnitSpots[foe] : (Vector3?)null;
                float distance = enemy != null ? Flat(enemy.Value - at).magnitude : float.MaxValue;
                if (enemy != null) Face(i, enemy.Value - at);

                if (type == UnitType.Mine)
                {
                    if (enemy != null && distance < 1.7f && Time_ >= _special[i])
                    {
                        _match.UnitKinds.Set(i, 0);
                        Explode(team, at, 2.5f, Damage[(int)type], false);
                    }
                    continue;
                }
                bool rallied = Rallied(i, team);
                float power = (rallied ? 1.5f : 1f) * (_story != null && team == PlayerTeam.Red ? 1.15f : 1f);
                Special(i, type, team, at, enemy, distance);
                if (_match.UnitKinds[i] != kind || Time_ < _busy[i]) continue;   // apuntando, cargando o saltando: quieto
                if (type == UnitType.Medic) Heal(i, team, at);

                float range = Reach[(int)type] + (type == UnitType.Tower ? 0f : Radius[(int)type]);
                bool inRange = found && type != UnitType.Medic && distance - (hero != null ? 0.6f : Radius[(int)TypeOf(_match.UnitKinds[foe])]) <= range;
                if (inRange)
                {
                    Attack_(i, type, team, at, foe, hero, best, power);
                    // El drone no se planta: sigue girando alrededor de su presa; el ingeniero retrocede.
                    if (type != UnitType.Drone && !(type == UnitType.Engineer && distance < 3.5f)) continue;
                }
                if (type == UnitType.Tower || Speed[(int)type] <= 0f) continue;

                Vector3 goal;
                if (type == UnitType.Drone && enemy != null)
                {
                    float angle = Time_ * 1.4f + i;
                    goal = enemy.Value + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3.8f;
                }
                else if (type == UnitType.Engineer && enemy != null && distance < 3.5f) goal = at + (at - enemy.Value);
                else if (enemy != null && type != UnitType.Medic) goal = enemy.Value;
                else if (_guard[i]) goal = _home[i];
                else goal = March(i, at, team);
                Vector3 to = Flat(goal - at);
                // Quieta (ya llego) igual se separa de las demas.
                bool idle = to.magnitude < 0.5f;
                Vector3 wish = idle ? Vector3.zero : to.normalized, way = wish;
                foreach (float turn in Turns)
                {
                    if (idle || type == UnitType.Drone) break;
                    Vector3 candidate = Quaternion.Euler(0f, i % 2 == 0 ? turn : -turn, 0f) * wish;
                    if (Wall(at, candidate)) continue;
                    way = candidate;
                    break;
                }
                Vector3 push = Vector3.zero;
                for (int k = 0; k < Slots; k++)
                {
                    if (k == i || _match.UnitKinds[k] == 0 || TypeOf(_match.UnitKinds[k]) == UnitType.Mine) continue;
                    Vector3 away = Flat(at - _match.UnitSpots[k]);
                    float gap = Radius[(int)type] + Radius[(int)TypeOf(_match.UnitKinds[k])] - away.magnitude;
                    if (gap > 0f) push += away.normalized * gap;
                }
                if (enemy == null && !idle) Face(i, way);
                _match.UnitSpots.Set(i, at + (way * Speed[(int)type] * (rallied ? 1.5f : 1f) + push * 3f) * step);
            }
        }

        private void Face(int i, Vector3 way)
        {
            if (Flat(way).sqrMagnitude < 0.01f) return;
            _match.UnitFace.Set(i, Mathf.RoundToInt(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg));
        }

        /// <summary>La base no recibe dano mientras su bando conserve todas sus torres (MOBA: las dos).</summary>
        public static bool Shielded(MatchNetworkController match, int index)
        {
            int kind = match.UnitKinds[index];
            if (TypeOf(kind) != UnitType.Core) return false;
            int towers = 0;
            for (int i = 0; i < Slots; i++)
                if (match.UnitKinds[i] != 0 && TypeOf(match.UnitKinds[i]) == UnitType.Tower && SideOf(match.UnitKinds[i]) == SideOf(kind)) towers++;
            return towers >= (Moba ? 2 : 1);   // con la torre en pie la base no se toca
        }

        private void Hurt(int index, int amount, int attackerSeat, PlayerTeam by)
        {
            int kind = _match.UnitKinds[index];
            if (kind == 0 || SideOf(kind) == by || Shielded(_match, index)) return;
            NetworkPlayer shot = attackerSeat >= 0 ? PlayerRegistry.BySeat(attackerSeat) : null;
            if (shot != null && TypeOf(kind) == UnitType.Robot) amount = Mathf.Max(1, amount / 2);   // blindaje
            if (shot != null && TypeOf(kind) == UnitType.Shielder
                && Vector3.Dot(Quaternion.Euler(0f, _match.UnitFace[index], 0f) * Vector3.forward, Flat(shot.transform.position - _match.UnitSpots[index]).normalized) > 0.35f)
                amount = Mathf.Max(1, amount / 6);   // de frente el escudo para casi todo
            int health = _match.UnitHealth[index] - amount;
            _match.UnitHealth.Set(index, Mathf.Max(0, health));
            if (health > 0) return;
            _match.UnitKinds.Set(index, 0);
            NetworkPlayer shooter = PlayerRegistry.BySeat(attackerSeat);
            if (shooter != null) shooter.ScoreKill();
            int reward = TypeOf(kind) == UnitType.Tower ? 150 : 10;
            if (by == PlayerTeam.Blue) _match.GoldBlue += reward;
            else _match.GoldRed += reward;
            UnitType fallen = TypeOf(kind);
            Gain(by, (fallen == UnitType.Tower ? 15 : fallen == UnitType.Tank ? 4 : 1) + (shooter != null ? 1 : 0));
            if (TypeOf(kind) == UnitType.Core) _match.Finish(by, -1, false);
            else Fallen(index, fallen, SideOf(kind));
        }

        private void Gain(PlayerTeam team, int amount)
        {
            int mine = team == PlayerTeam.Blue ? _match.LevelBlue : _match.LevelRed, theirs = team == PlayerTeam.Blue ? _match.LevelRed : _match.LevelBlue;
            if (mine < theirs) amount += Mathf.Max(1, amount / 2);   // el que va atras remonta
            int xp = team == PlayerTeam.Blue ? (_xpBlue += amount) : (_xpRed += amount), level = 1;
            while (level <= LevelXp.Length && xp >= LevelXp[level - 1]) level++;
            if (team == PlayerTeam.Blue) _match.LevelBlue = level;
            else _match.LevelRed = level;
        }

        /// <summary>Experiencia de equipo por bajar a una persona o bot rival.</summary>
        public static void Xp(PlayerTeam team, int amount)
        {
            if (_instance != null && MatchSetup.War && _instance._started) _instance.Gain(team, amount);
        }

        /// <summary>En MOBA subir de nivel tambien pega mas fuerte.</summary>
        public static int Boost(PlayerTeam team, int damage)
        {
            if (_instance == null || !Moba) return damage;
            int level = team == PlayerTeam.Red ? _instance._match.LevelRed : _instance._match.LevelBlue;
            return Mathf.RoundToInt(damage * (1f + 0.08f * Mathf.Max(0, level - 1)));
        }

        private bool Escorted(int structure, PlayerTeam team)
        {
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.UnitKinds[i];
                if (kind != 0 && SideOf(kind) == team && IsTroop(TypeOf(kind)) && Flat(_match.UnitSpots[i] - _match.UnitSpots[structure]).magnitude < 9f) return true;
            }
            return false;
        }

        public static void Hit(int index, int amount, int attackerSeat)
        {
            var self = _instance;
            if (self == null || attackerSeat < 0 || !self._match.Object.HasStateAuthority || self._match.Phase != MatchPhase.Playing) return;
            // Las balas de un soldado apenas mellan torres y bases: para derribarlas hacen falta tropas.
            PlayerTeam by = MatchSetup.TeamOf(attackerSeat);
            if (IsStructure(TypeOf(self._match.UnitKinds[index])))
                amount = Mathf.Max(1, amount / (self.Escorted(index, by) ? 2 : 4));   // con tropa al lado cae el doble de rapido
            self.Hurt(index, amount, attackerSeat, by);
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
                if (story.Goal == StoryGoal.Destroy && Held(match, team) >= 1) return Towers(match, Other(team)) > 0 ? At(14f, 0f) : best;
                if (story.Goal == StoryGoal.Capture && Held(match, team) >= ToWin) return At(0f, 0f);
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
            if (Held(match, team) >= ToWin) return Towers(match, Other(team)) > 0 ? At(-Sign(team) * 14f, 0f) : best;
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

        /// <summary>Los cohetes tambien alcanzan tropas y torres.</summary>
        public static void Blast(Vector3 position, float radius, int damage, int attackerSeat)
        {
            var self = _instance;
            if (self == null || !MatchSetup.War || self._match == null || !self._started) return;
            for (int i = 0; i < Slots; i++)
            {
                int kind = self._match.UnitKinds[i];
                if (kind != 0 && Flat(self._match.UnitSpots[i] - position).magnitude <= radius + Radius[(int)TypeOf(kind)]) Hit(i, damage, attackerSeat);
            }
        }

        /// <summary>El tren arrolla a la tropa que encuentre, sea del equipo que sea.</summary>
        public static void Crush(Vector3 position, float radius, int damage)
        {
            var self = _instance;
            if (self == null || !MatchSetup.War || self._match == null || !self._started) return;
            for (int i = 0; i < Slots; i++)
            {
                int kind = self._match.UnitKinds[i];
                if (kind != 0 && !IsStructure(TypeOf(kind)) && Flat(self._match.UnitSpots[i] - position).magnitude <= radius) self.Hurt(i, damage, -1, PlayerTeam.None);
            }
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
        public void TakeDamage(int amount, int attackerSeat) => War.Hit(Index, amount, attackerSeat);
    }
}
