using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum UnitType { None, Soldier, Tank, Tower, Core }

    /// <summary>
    /// MOBA y RTS: dos ejercitos y una base por bando. Igual que la horda, las unidades no son objetos de red: viajan
    /// como arreglos en el arbitro y solo el host decide. MOBA: oleadas por dos carriles y torres. RTS: se gana oro
    /// controlando tres puntos y cada bando compra tropas y les ordena atacar o defender.
    /// </summary>
    public class War
    {
        public const int Slots = 32, Points = 3, ArmyCap = 12;
        public const int SoldierCost = 50, TankCost = 140;
        public const int Attack = 0, Capture = 1, Follow = 2;
        public static readonly string[] OrderNames = { "ATTACK", "CAPTURE", "FOLLOW ME" };
        private readonly float[] _lastCommand = { -99f, -99f };
        private const float WaveEvery = 15f, IncomeEvery = 1f;

        private static readonly int[] Health = { 0, 60, 220, 600, 1500 };
        private static readonly int[] Damage = { 0, 5, 12, 12, 0 };
        private static readonly float[] Reach = { 0f, 1.6f, 2.2f, 8f, 0f };
        private static readonly float[] Speed = { 0f, 2.6f, 1.8f, 0f, 0f };
        public static readonly float[] Radius = { 0f, 0.5f, 0.9f, 1.2f, 2.2f };

        public static readonly Vector2[] PointSpots = { new Vector2(0f, -10f), new Vector2(0f, 0f), new Vector2(0f, 10f) };
        private const float LaneZ = 7f, CoreX = 19.5f;

        private static War _instance;
        private readonly MatchNetworkController _match;
        private readonly float[] _nextHit = new float[Slots], _capture = new float[Points];
        private readonly int[] _lane = new int[Slots];
        private float _nextWave, _nextIncome, _nextBuy, _nextRegen;
        private int _xpBlue, _xpRed;
        private static readonly int[] LevelXp = { 15, 45, 90, 150, 225 };
        private bool _started;
        private float _nextReport = 30f;

        public War(MatchNetworkController match)
        {
            _match = match;
            _instance = this;
        }

        private static bool Moba => MatchSetup.Active == Mode.Moba;

        public static UnitType TypeOf(int kind) => (UnitType)(kind & 7);
        public static PlayerTeam SideOf(int kind) => (kind & 8) != 0 ? PlayerTeam.Red : PlayerTeam.Blue;
        private static int Kind(UnitType type, PlayerTeam team) => (int)type | (team == PlayerTeam.Red ? 8 : 0);
        private static float Sign(PlayerTeam team) => team == PlayerTeam.Blue ? -1f : 1f;
        private static PlayerTeam Other(PlayerTeam team) => team == PlayerTeam.Blue ? PlayerTeam.Red : PlayerTeam.Blue;
        public static int MaxHealth(int kind) => Health[kind & 7] * (!Moba && TypeOf(kind) == UnitType.Core ? 2 : 1);

        private static Vector3 At(float x, float z) => MapDefs.Center(MapDefs.Active) + new Vector3(x, 0f, z);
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
            _match.UnitSpots.Set(slot, at);
            _match.UnitHealth.Set(slot, MaxHealth((int)type));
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

        private int Army(PlayerTeam team) => Army(_match, team);

        public static int Army(MatchNetworkController match, PlayerTeam team)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
            {
                int kind = match.UnitKinds[i];
                if (kind != 0 && SideOf(kind) == team && TypeOf(kind) <= UnitType.Tank) n++;
            }
            return n;
        }

        private void Begin()
        {
            _started = true;
            for (int i = 0; i < Slots; i++) _match.UnitKinds.Set(i, 0);
            for (int i = 0; i < Points; i++) _match.PointHold.Set(i, 0);
            _match.GoldBlue = _match.GoldRed = 100;
            _match.OrderBlue = _match.OrderRed = Capture;
            _match.LevelBlue = _match.LevelRed = 1;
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

        public void HostTick()
        {
            if (!_started) Begin();
            if (Moba) Waves();
            else Economy();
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
            int size = Time_ >= 240f ? 4 : 3, every = Time_ >= 420f ? 1 : Time_ >= 240f ? 2 : 4, wave = Mathf.FloorToInt(Time_ / WaveEvery);
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
                for (int lane = -1; lane <= 1; lane += 2)
                    for (int n = 0; n < size && InLane(team, lane) < 6; n++)
                    {
                        // Cada tanto la oleada trae un blindado por carril, mas seguido hacia el final.
                        UnitType type = n == 0 && wave % every == every - 1 ? UnitType.Tank : UnitType.Soldier;
                        Add(type, team, At(Sign(team) * (CoreX - 3f - n * 1.3f), lane * LaneZ), lane);
                    }
        }

        private int InLane(PlayerTeam team, int lane)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.UnitKinds[i];
                if (kind != 0 && SideOf(kind) == team && TypeOf(kind) <= UnitType.Tank && _lane[i] == lane) n++;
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
                _match.GoldBlue += 6 + 2 * Held(_match, PlayerTeam.Blue);
                _match.GoldRed += 6 + 2 * Held(_match, PlayerTeam.Red);
            }
            if (Time_ < _nextBuy) return;
            _nextBuy = Time_ + 3f;
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red }) Commander(team);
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
                    if (Time_ - last > 20f && purse >= SoldierCost + TankCost) Buy(team, UnitType.Soldier);
                    return;
                }
            int gold = team == PlayerTeam.Blue ? _match.GoldBlue : _match.GoldRed;
            if (gold >= TankCost && Random.value < 0.5f) Buy(team, UnitType.Tank);
            else if (gold >= SoldierCost && (gold > TankCost || Army(team) < 6)) Buy(team, UnitType.Soldier);
            int army = Army(team);
            if (army >= 7 && Time_ >= 120f) Order(team, Attack);
            else if (army <= 2) Order(team, Capture);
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

        private void Buy(PlayerTeam team, UnitType type)
        {
            int cost = type == UnitType.Tank ? TankCost : SoldierCost;
            int gold = team == PlayerTeam.Blue ? _match.GoldBlue : _match.GoldRed;
            if (gold < cost || Army(team) >= ArmyCap) return;
            if (Add(type, team, At(Sign(team) * (CoreX - 3f), Random.Range(-3f, 3f))) < 0) return;
            if (team == PlayerTeam.Blue) _match.GoldBlue -= cost;
            else _match.GoldRed -= cost;
        }

        public static int OrderOf(MatchNetworkController match, PlayerTeam team) => team == PlayerTeam.Red ? match.OrderRed : match.OrderBlue;

        private void Order(PlayerTeam team, int order)
        {
            if (team == PlayerTeam.Blue) _match.OrderBlue = order;
            else _match.OrderRed = order;
        }

        /// <summary>Botones de mando de una persona (solo cuentan en el host y en RTS).</summary>
        public static void Command(NetworkPlayer who, InputButton button)
        {
            var self = _instance;
            if (self == null || MatchSetup.Active != Mode.Rts || !self._match.Object.HasStateAuthority || !self._started) return;
            if (button == InputButton.BuySoldier) self.Buy(who.Team, UnitType.Soldier);
            else if (button == InputButton.BuyTank) self.Buy(who.Team, UnitType.Tank);
            else self.Order(who.Team, (OrderOf(self._match, who.Team) + 1) % 3);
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
                float ahead = (at.x - MapDefs.Center(MapDefs.Active).x) * -Sign(team);
                return ahead < 11f ? At(-Sign(team) * 12f, _lane[i] * LaneZ) : enemy;
            }
            int order = OrderOf(_match, team);
            if (order == Attack) return Count(Other(team), UnitType.Tower) > 0 ? At(-Sign(team) * 14f, 0f) : enemy;
            if (order == Follow)
            {
                NetworkPlayer leader = null;
                float closest = float.MaxValue;
                var all = PlayerRegistry.All;
                for (int k = 0; k < all.Count; k++)
                {
                    if (all[k] == null || all[k].IsBot || all[k].Team != team || !all[k].Health.IsAlive) continue;
                    float d = Flat(all[k].transform.position - at).sqrMagnitude;
                    if (d < closest) { closest = d; leader = all[k]; }
                }
                // Se quedan a unos pasos para no encimar al que mandan.
                if (leader != null) return Flat(leader.transform.position - at).magnitude < 2.5f ? at : leader.transform.position;
            }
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

                // Unidad enemiga mas cercana; las torres atienden primero a las tropas y despues a las personas.
                int foe = -1;
                NetworkPlayer hero = null;
                float best = type == UnitType.Tower ? Reach[(int)type] : 6f;
                for (int k = 0; k < Slots; k++)
                {
                    int other = _match.UnitKinds[k];
                    if (other == 0 || SideOf(other) == team || Shielded(_match, k)) continue;
                    float d = Flat(_match.UnitSpots[k] - at).magnitude - Radius[other & 7];
                    if (d < best) { best = d; foe = k; }
                }
                if (foe < 0 || type != UnitType.Tower)
                    for (int k = 0; k < all.Count; k++)
                    {
                        if (all[k] == null || all[k].Team == team || !all[k].Health.IsAlive) continue;
                        float d = Flat(all[k].transform.position - at).magnitude - 0.6f;
                        if (d < best) { best = d; hero = all[k]; foe = -1; }
                    }

                bool found = foe >= 0 || hero != null;
                if (found && best <= Reach[(int)type] + (type == UnitType.Tower ? 0f : Radius[(int)type]))
                {
                    if (Time_ < _nextHit[i] && _nextHit[i] - Time_ < 2f) continue;
                    _nextHit[i] = Time_ + 1f;
                    int level = team == PlayerTeam.Blue ? _match.LevelBlue : _match.LevelRed;
                    int hit = Mathf.RoundToInt(Damage[(int)type] * (1f + 0.15f * (level - 1)));
                    // Pasados los 5 minutos las tropas demuelen cada vez mas rapido, para que la partida termine.
                    if (foe >= 0 && TypeOf(_match.UnitKinds[foe]) >= UnitType.Tower)
                        hit = Mathf.RoundToInt(hit * (1f + Mathf.Max(0f, Time_ - 300f) / 90f));
                    if (hero != null) hero.Health.TakeHazard(Moba && type == UnitType.Tower ? hit * 2 : hit, Flat(hero.transform.position - at).normalized);
                    else Hurt(foe, hit, -1, team);
                    continue;
                }
                if (type == UnitType.Tower) continue;

                Vector3 goal = hero != null ? hero.transform.position : foe >= 0 ? _match.UnitSpots[foe] : March(i, at, team);
                Vector3 to = Flat(goal - at);
                // Quieta (ya llego) igual se separa de las demas.
                bool idle = to.magnitude < 0.5f;
                Vector3 wish = idle ? Vector3.zero : to.normalized, way = wish;
                foreach (float turn in Turns)
                {
                    if (idle) break;
                    Vector3 candidate = Quaternion.Euler(0f, i % 2 == 0 ? turn : -turn, 0f) * wish;
                    if (Wall(at, candidate)) continue;
                    way = candidate;
                    break;
                }
                Vector3 push = Vector3.zero;
                for (int k = 0; k < Slots; k++)
                {
                    if (k == i || _match.UnitKinds[k] == 0) continue;
                    Vector3 away = Flat(at - _match.UnitSpots[k]);
                    float gap = Radius[(int)type] + Radius[_match.UnitKinds[k] & 7] - away.magnitude;
                    if (gap > 0f) push += away.normalized * gap;
                }
                _match.UnitSpots.Set(i, at + (way * Speed[(int)type] + push * 3f) * step);
            }
        }

        /// <summary>La base no recibe dano mientras su bando conserve todas sus torres (MOBA: las dos).</summary>
        public static bool Shielded(MatchNetworkController match, int index)
        {
            int kind = match.UnitKinds[index];
            if (TypeOf(kind) != UnitType.Core) return false;
            int towers = 0;
            for (int i = 0; i < Slots; i++)
                if (match.UnitKinds[i] != 0 && TypeOf(match.UnitKinds[i]) == UnitType.Tower && SideOf(match.UnitKinds[i]) == SideOf(kind)) towers++;
            return towers >= (Moba ? 2 : 1);
        }

        private void Hurt(int index, int amount, int attackerSeat, PlayerTeam by)
        {
            int kind = _match.UnitKinds[index];
            if (kind == 0 || SideOf(kind) == by || Shielded(_match, index)) return;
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
                if (kind != 0 && SideOf(kind) == team && TypeOf(kind) <= UnitType.Tank && Flat(_match.UnitSpots[i] - _match.UnitSpots[structure]).magnitude < 9f) return true;
            }
            return false;
        }

        public static void Hit(int index, int amount, int attackerSeat)
        {
            var self = _instance;
            if (self == null || attackerSeat < 0 || !self._match.Object.HasStateAuthority || self._match.Phase != MatchPhase.Playing) return;
            // Las balas de un soldado apenas mellan torres y bases: para derribarlas hacen falta tropas.
            PlayerTeam by = MatchSetup.TeamOf(attackerSeat);
            if (TypeOf(self._match.UnitKinds[index]) >= UnitType.Tower)
                amount = Mathf.Max(1, amount / (self.Escorted(index, by) ? 5 : 20));   // sin tropa al lado casi no se mella
            self.Hurt(index, amount, attackerSeat, by);
        }

        /// <summary>A donde apunta la flecha amarilla: en RTS, el punto mas cercano sin tomar hasta tener dos.</summary>
        public static Vector3 Objective(MatchNetworkController match, PlayerTeam team, Vector3 from)
        {
            Vector3 best = CorePlace(Other(team));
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
            if (Held(match, team) >= 2) return Towers(match, Other(team)) > 0 ? At(-Sign(team) * 14f, 0f) : best;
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
                if (kind != 0 && Flat(self._match.UnitSpots[i] - position).magnitude <= radius + Radius[kind & 7]) Hit(i, damage, attackerSeat);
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
                    if (match.UnitKinds[i] != 0 && SideOf(match.UnitKinds[i]) == team && TypeOf(match.UnitKinds[i]) <= UnitType.Tank) troops++;
                // Solo van a la base cuando hay tropa que acompanar; si no, a tomar puntos.
                if (self.Seat / 2 % 2 == 0 || troops < 4 || OrderOf(match, team) != Attack)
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
                if (kind == 0 || SideOf(kind) != team || TypeOf(kind) > UnitType.Tank) continue;
                Vector3 spot = match.UnitSpots[i] - MapDefs.Center(MapDefs.Active);
                if (Mathf.Abs(spot.z - lane) < 5f) front = Mathf.Max(front, spot.x * -Sign(team));
            }
            near = 3f;
            return At(-Sign(team) * (front - 1.5f), lane);
        }
    }

    public class UnitTarget : MonoBehaviour, IDamageable
    {
        public int Index;
        public PlayerTeam Team;
        public bool IsAlive => gameObject.activeSelf;
        public void TakeDamage(int amount, int attackerSeat) => War.Hit(Index, amount, attackerSeat);
    }
}
