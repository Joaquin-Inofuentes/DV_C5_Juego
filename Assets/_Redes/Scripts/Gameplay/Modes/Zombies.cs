using System.Collections.Generic;
using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>Lo que queda un rato en el piso: acido, fuego, avisos de golpe, senuelos y telas.</summary>
    public enum PoolKind { None, Acid, Fire, Flames, Warning, Lure, Web, Frag, Ink, Stun, Bear, Mine, Turret }

    /// <summary>Carta de corrupcion: un agregado distinto en cada ronda.</summary>
    public enum Rule { None, Frenzy, Hardened, Fog, Scarce, Restless }

    /// <summary>
    /// La horda (solo host). No son objetos de red: viajan como arreglos en el arbitro, asi 24 cuestan poco.
    /// Supervivencia: oleadas sin fin. Campana: capitulos con objetivos, puzzles y jefes. Un director dosifica
    /// los especiales y las avalanchas segun como venga el equipo.
    /// </summary>
    public class Zombies : IHorde
    {
        private ChapterProgress _chapterProgress;
        internal ChapterProgress Progress => _chapterProgress ?? (_chapterProgress = new ChapterProgress(this));

        private HordeSpawner _hordeSpawner;
        internal HordeSpawner Spawner => _hordeSpawner ?? (_hordeSpawner = new HordeSpawner(this));

        private EntranceBarricades _barricades_;
        internal EntranceBarricades Entrance => _barricades_ ?? (_barricades_ = new EntranceBarricades(this));

        private HazardPools _hazardPools;
        internal HazardPools Floor => _hazardPools ?? (_hazardPools = new HazardPools(this));

        private HordeGrabs _hordeGrabs;
        internal HordeGrabs Grabs => _hordeGrabs ?? (_hordeGrabs = new HordeGrabs(this));

        private HordeBehaviour _hordeBehaviour;
        internal HordeBehaviour Behaviour => _hordeBehaviour ?? (_hordeBehaviour = new HordeBehaviour(this));

        public const int Slots = 24, Pools = 20;
        public const float PlateSeconds = 3f, RefugeRadius = 5f;

        /// <summary>Se puede comprar: el refugio esta abierto y el soldado esta en el (con un metro de gracia).</summary>
        public static bool InStore(bool open, Vector3 spot, Vector3 at) => open && Vector3.Distance(at, spot) < RefugeRadius + 1f;
        private const float SpawnEvery = 0.9f, BreakSeconds = 4f;

        public static float PoolRadius(PoolKind kind) => kind == PoolKind.Frag ? 4f : kind == PoolKind.Warning || kind == PoolKind.Flames ? 3f : kind == PoolKind.Lure ? 1f : kind == PoolKind.Bear ? 0.9f : kind == PoolKind.Mine ? 1.1f : kind == PoolKind.Turret ? 0.7f : 2.2f;

        public static readonly string[] RuleNames = { "", "FRENESÍ: los muertos corren más", "ENDURECIDOS: los muertos aguantan más", "OSCURIDAD: casi no se ve", "ESCASEZ: menos suministros", "INQUIETOS: más hordas" };

        /// <summary>Avisos por radio del director; viaja solo el numero.</summary>
        public static readonly Line[] Calls =
        {
            new Line("", ""),
            new Line("CABO LUNA", "¡Escuchen... viene una horda!"),
            new Line("SARGENTO VEGA", "¡Algo grande se acerca! ¡Juntos!"),
            new Line("DRA. IBARRA", "¡Ese grito llama a los demás! ¡Cállenlo!"),
            new Line("CABO LUNA", "¡Me agarró! ¡Sáquenmelo de encima!"),
            new Line("SARGENTO VEGA", "Orden equivocado. Sonó la alarma."),
            new Line("SOFÍA", "¡Bien! ¡Uno menos!"),
            new Line("CENTRAL", "Están muy solos ahí abajo."),
            new Line("MORA", "El helicóptero llegó. ¡Todos a la zona!"),
            new Line("", ""),
            new Line("MORA", "Refugio asegurado. Compren y prepárense."),
            new Line("SARGENTO VEGA", "Se abre la puerta. ¡Vamos!")
        };

        private static Zombies _instance;

        internal readonly MatchNetworkController _match;
        internal readonly float[] _nextHit = new float[Slots], _nextTurn = new float[Slots], _ready = new float[Slots], _stun = new float[Slots], _rush = new float[Slots];
        internal readonly Vector3[] _heading = new Vector3[Slots], _charge = new Vector3[Slots];
        internal readonly NetworkPlayer[] _victim = new NetworkPlayer[Slots];
        internal readonly int[] _hurtWhileHolding = new int[Slots];
        internal readonly bool[] _awake = new bool[Slots];
        internal float _nextSpawn, _breakUntil, _nextSpecial, _nextHorde, _stress;
        internal int _queue, _bosses, _lastHealth;
        internal bool _started, _halfway;
        private float _refugeUntil, _safeTime, _nextRest;
        private float _waveAt;   // cuando empezo la oleada, en el reloj sin refugios
        private int _shopped;
        internal static bool Versus => MatchSetup.Active == Mode.Versus;
        /// <summary>Lo que cada puesto se lleva al capitulo siguiente.</summary>
        internal static readonly Dictionary<int, (int coins, int melee, int traps, int mods)> Carry = new Dictionary<int, (int, int, int, int)>();
        internal Chapter _chapter;
        internal readonly ChapterMechanics _mechanics;
        Chapter IHorde.Chapter => _chapter;
        int IHorde.Size => Size;
        int IHorde.Round => _round;
        void IHorde.AdvanceRound() => _round++;
        int IHorde.SpawnHealth(int kind) => SpawnHealth(kind);
        void IHorde.Say(int call) => Say(call);
        void IHorde.Reinforce(int kind, int count) => Reinforce(kind, count);
        internal readonly Queue<int> _extra = new Queue<int>();
        internal readonly List<Vector4> _births = new List<Vector4>();
        internal int _beat, _total, _kills, _round;

        public Zombies(MatchNetworkController match)
        {
            _match = match;
            _instance = this;
            _mechanics = new ChapterMechanics(match, this);
        }

        internal int Size => MatchSetup.Size;
        internal Rule Rule => (Rule)_match.Rule;
        // La campana dura el triple: menos zombis a la vez, mas espaciados y que pegan menos, o nadie llega al final.
        private int Cap => MatchSetup.Active == Mode.Versus ? Modes.Versus.Commons * 2 : _chapter != null ? Mathf.Min(Slots, _chapter.Goal == Goal.Hunt || _chapter.Goal == Goal.Boss || _chapter.Goal >= Goal.Plates ? 2 + 2 * Size : 4 + 2 * Size) : Mathf.Min(Slots, 6 + 4 * Size);
        private int Count(int zombies) => Mathf.RoundToInt(zombies * (0.68f + 0.22f * Size) * DifficultyDirector.WaveSize);
        internal int Tier => _chapter != null ? _chapter.Tier : _match.Wave;

        /// <summary>Vida con la que aparece: los jefes y los nidos crecen con la cantidad de soldados.</summary>
        public static int MaxHealth(int kind, int size)
        {
            Enemy e = Enemies.All[kind];
            return e.Boss ? e.Health * (2 + size) / 3 : kind == Enemies.Nest ? e.Health + 40 * size : e.Health;
        }

        internal int SpawnHealth(int kind) => Mathf.RoundToInt(MaxHealth(kind, Size) * (Rule == Rule.Hardened ? 1.3f : 1f) * DifficultyDirector.EnemyHealth);

        // ---------------------------------------------------------------- tick

        public void HostTick()
        {
            if (!_started) Begin();
            float time = _match.Elapsed - _safeTime;   // en el refugio no corre el objetivo
            int alive = 0, nests = 0, specials = 0;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == Enemies.Nest) nests++;
                else if (kind != 0)
                {
                    alive++;
                    if (kind > Enemies.Nest && kind != Enemies.Crawler) specials++;
                }
            }

            foreach (Vector4 birth in _births) Spawner.Place((int)birth.w, birth);
            _births.Clear();

            if (_match.Refuge) { Rest(); return; }
            if (Versus)
            {
                if (alive < Modes.Versus.Commons && time >= _nextSpawn && Spawner.Spawn(99)) _nextSpawn = time + 3f;
                if (alive < Modes.Versus.Commons) _queue = Mathf.Max(_queue, 1);
                if ((_queue > 0 || _extra.Count > 0) && alive < Cap && time >= _nextSpawn && Spawner.Spawn(99)) _nextSpawn = time + 1.5f;
                Floor.TickPools(_match.Elapsed);
                Behaviour.Move(_match.Elapsed);
                return;
            }
            Direct(time, alive);

            // Goteo sin fin en los objetivos que no son "matar a todos".
            if (_chapter != null && _chapter.Goal != Goal.Purge && _chapter.Goal != Goal.Boss && alive < 2 + Size) _queue = Mathf.Max(_queue, 1);

            if ((_queue > 0 || _bosses > 0 || _extra.Count > 0) && alive < Cap && alive + nests < Slots && time >= _nextSpawn && Spawner.Spawn(specials))
            {
                _nextSpawn = time + (_extra.Count > 0 ? 0.6f : _chapter != null ? SpawnEvery * 1.6f : SpawnEvery) * (_stress > 60f ? 1.8f : 1f) / DifficultyDirector.SpawnRate(time - _waveAt);
                alive++;
            }

            if (_chapter == null)
            {
                if (_queue <= 0 && _bosses <= 0 && _extra.Count == 0 && alive == 0)
                {
                    if (_breakUntil <= 0f) _breakUntil = time + BreakSeconds;
                    else if (time >= _breakUntil)
                    {
                        if (_match.Wave % 3 == 0 && _match.Wave > 0 && _shopped != _match.Wave) { _shopped = _match.Wave; StartRefuge(20f); }
                        else NextWave();
                    }
                }
                _match.ZombiesLeft = Mathf.Max(0, _queue) + _bosses + _extra.Count + alive;
            }
            else Progress.Mission(time, alive, nests);

            if (_match.Phase != MatchPhase.Playing) return;
            Floor.TickPools(_match.Elapsed);
            Entrance.Barricades();
            Behaviour.Move(_match.Elapsed);
            _mechanics.Carrying();
        }

        /// <summary>El director: mide cuanto esta sufriendo el equipo y decide si apretar o dar aire.</summary>
        private void Direct(float time, int alive)
        {
            int health = 0;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null) health += all[i].Health.CurrentHealth;
            if (health < _lastHealth) _stress += (_lastHealth - health) * 0.6f / Mathf.Max(1, Size);
            _lastHealth = health;
            _stress = Mathf.Max(0f, _stress - _match.Runner.DeltaTime * 6f);

            if (_nextHorde <= 0f) _nextHorde = time + 45f;
            if (time < _nextHorde || _stress > 40f || (_chapter != null && _chapter.Goal == Goal.Boss)) return;
            _nextHorde = time + Random.Range(55f, 80f) * (Rule == Rule.Restless ? 0.6f : 1f);
            Say(1);
            Reinforce(Enemies.Walker, 3 + Size);
            if (Tier >= 2) Reinforce(Enemies.Runner, 1 + Size / 2);
        }

        public void Say(int call)
        {
            _match.CallId = call;
            _match.CallCount++;
        }

        // ---------------------------------------------------------------- ronda

        /// <summary>Cada ronda trae su regla (oscuridad, frenesi...), salvo la primera.</summary>
        internal void NewRound()
        {
            _match.CardRound++;
            _match.Rule = _chapter != null && _chapter.Dark ? (int)Rule.Fog : _match.CardRound < 2 ? 0 : Random.Range(1, RuleNames.Length);
        }

        // ---------------------------------------------------------------- refugio y tienda

        /// <summary>Respiro entre rondas: zona a la que no entran, cura y tienda. Se sale cuando todos estan listos.</summary>
        internal void StartRefuge(float seconds)
        {
            _refugeUntil = _match.Elapsed + seconds;
            _match.Refuge = true;
            _match.RefugeSpot = Free(MapDefs.Center(MapDefs.Active));
            _match.RefugeLeft = seconds;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == 0 || kind == Enemies.Nest || Enemies.All[kind].Boss) continue;
                Grabs.Release(i, 0f);
                _match.ZombieKinds.Set(i, 0);
            }
            for (int i = 0; i < Pools; i++) if (!HazardPools.Placed((PoolKind)_match.PoolKinds[i])) _match.PoolKinds.Set(i, 0);   // trampas y torretas quedan
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null) all[i].Ready = false;
            Say(10);
        }

        private void Rest()
        {
            _safeTime += _match.Runner.DeltaTime;
            _match.RefugeLeft = Mathf.Max(0f, _refugeUntil - _match.Elapsed);
            bool beat = _match.Elapsed >= _nextRest;
            if (beat) _nextRest = _match.Elapsed + 0.5f;
            var all = PlayerRegistry.All;
            int people = 0, ready = 0;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null) continue;
                if (!p.IsBot) { people++; if (p.Ready) ready++; }
                if (beat && p.Health.IsAlive && Flat(p.transform.position - _match.RefugeSpot).magnitude < RefugeRadius) p.Health.Heal(8);
            }
            Floor.TickPools(_match.Elapsed);
            if (_match.RefugeLeft > 0f && (people == 0 || ready < people)) return;
            _match.Refuge = false;
            _breakUntil = 0f;
            _nextHorde = 0f;
            Say(11);
        }

        public void Summon(int count) => Reinforce(Enemies.Walker, count);


        internal void Reinforce(int kind, int count)
        {
            for (int i = 0; i < count; i++) _extra.Enqueue(kind);
            _total += count;
        }

        // ---------------------------------------------------------------- arranque y rondas

        private void Begin()
        {
            _started = true;
            _chapter = MatchSetup.Active == Mode.Campaign ? Campaign.At(_match.Level) : null;
            _waveAt = 0f;
            for (int i = 0; i < Slots; i++) _match.ZombieKinds.Set(i, 0);
            for (int i = 0; i < 4; i++) _match.MissionSpots.Set(i, Vector3.zero);
            for (int i = 0; i < Pools; i++) _match.PoolKinds.Set(i, 0);
            Entrance.ClearDoors();
            var all = PlayerRegistry.All;
            if (_match.Level == 0 || MatchSetup.Active != Mode.Campaign) Carry.Clear();
            if (Versus) { Modes.Versus.Reset(); _nextSpawn = _match.Elapsed + 8f; }
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                all[i].ResetSurvivor();
                if (Carry.TryGetValue(all[i].Seat, out var kept)) { all[i].Coins = kept.coins; all[i].Melee = kept.melee; all[i].Mines = kept.traps / 10; all[i].Turrets = kept.traps % 10; all[i].ModBits = kept.mods; }
                if (Versus && all[i].Team == PlayerTeam.Red) Modes.Versus.Become(all[i]);
                else if (Versus) { Survivor.Give(all[i], Item.Medkit); all[i].Health.Revive(); }
            }
            _match.Wave = 0;
            _match.MissionDone = 0;
            _match.Beat = 0;
            _match.CardRound = 0;
            _match.PuzzleStep = 0;
            _match.PuzzleSeed = Random.Range(1, 1000000);
            _round = 0;
            _match.Refuge = false;
            if (Versus) return;
            if (_chapter == null) { StartRefuge(12f); return; }

            NewRound();
            StartRefuge(15f);
            switch (_chapter.Goal)
            {
                case Goal.Purge: _queue = Count(_chapter.Target); _total = _queue; break;
                case Goal.Boss: _queue = Count(16); _total = _queue; _bosses = 1; break;
                case Goal.Hunt: Reinforce(Enemies.Brute, 1); break;
                case Goal.Nests:
                case Goal.Samples:
                case Goal.Plates:
                case Goal.Code:
                case Goal.Carry: _mechanics.PlaceTargets(); break;
            }
        }

        /// <summary>Ronda nueva: los caidos se levantan, el resto recupera vida y aparecen mas objetivos.</summary>
        internal int NextRound()
        {
            _round++;
            HealSquad(35);
            _mechanics.PlaceTargets();
            return 3;
        }

        internal void HealSquad(int amount)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                if (!all[i].Health.IsAlive) _match.Revive(all[i]);
                else all[i].Health.Heal(amount);
            }
        }

        internal static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        internal static Vector3 Free(Vector3 wanted)
        {
            Vector3 p = wanted;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                if (!Physics.CheckSphere(p + Vector3.up * 1.6f, 1.2f, ~0, QueryTriggerInteraction.Ignore)) break;
                Vector2 jitter = Random.insideUnitCircle * (1f + attempt * 0.3f);
                p = wanted + new Vector3(jitter.x, 0f, jitter.y);
            }
            return p;
        }

        private void NextWave()
        {
            _breakUntil = 0f;
            _match.Wave++;
            _waveAt = _match.Elapsed - _safeTime;
            _queue = Count(4 + 3 * _match.Wave);
            _bosses = _match.Wave % 5 == 0 ? 1 : 0;
            if (_bosses > 0) Say(2);
            // Entre oleadas vuelven los caidos y el resto recupera algo de vida.
            HealSquad(25);
            var squad = PlayerRegistry.All;
            for (int i = 0; i < squad.Count; i++)
                if (squad[i] != null && _match.Wave > 1) squad[i].Coins += 15 + _match.Wave * 2;
            NewRound();
        }







        internal static NetworkPlayer Nearest(Vector3 from, out float distance)
        {
            NetworkPlayer best = null;
            distance = float.MaxValue;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i].Infected > 0 || !all[i].Health.IsAlive) continue;
                Vector3 to = all[i].transform.position - from;
                to.y = 0f;
                if (to.magnitude < distance) { distance = to.magnitude; best = all[i]; }
            }
            return best;
        }


















        /// <summary>Golpe cuerpo a cuerpo: dana y aparta lo que hay en el arco y libera al companero agarrado.</summary>
        public void Strike(NetworkPlayer p, MeleeWeapon weapon)
        {
            Vector3 forward = p.transform.forward;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == 0 || _victim[i] == p) continue;
                Vector3 away = Flat(_match.ZombieSpots[i] - p.transform.position);
                bool holdingFriend = _victim[i] != null && Flat(_victim[i].transform.position - p.transform.position).magnitude < weapon.Range;
                if (!holdingFriend && !MeleeWeapons.Within(p.transform.position, forward, _match.ZombieSpots[i], weapon, Enemies.All[kind].Radius)) continue;
                if (holdingFriend) Grabs.Release(i, 2f);
                if (!Enemies.All[kind].Boss && kind != Enemies.Nest)
                {
                    if (!HordeBehaviour.Wall(_match.ZombieSpots[i], away.normalized, weapon.Knock)) _match.ZombieSpots.Set(i, _match.ZombieSpots[i] + away.normalized * weapon.Knock);
                    _rush[i] = 0f;
                    _stun[i] = _match.Elapsed + (p.Melee == 0 ? 1f : 0.5f);
                }
                int blow = Mathf.RoundToInt(weapon.Damage * p.Power);
                Damage(i, blow, p.Seat, false);
            }
        }



        // ---------------------------------------------------------------- dano

        internal void Damage(int index, int amount, int attackerSeat, bool aimed)
        {
            int kind = _match.ZombieKinds[index];
            if (kind == 0) return;
            Enemy e = Enemies.All[kind];
            NetworkPlayer shooter = PlayerRegistry.BySeat(attackerSeat);
            // Con escudo: de frente casi no le entra; hay que rodearlo.
            if (aimed && e.Trait == Trait.Armored && shooter != null && Vector3.Dot(_heading[index], Flat(shooter.transform.position - _match.ZombieSpots[index]).normalized) > 0.3f)
                amount = Mathf.Max(1, amount / 4);

            int health = _match.ZombieHealth[index] - amount;
            _match.ZombieHealth.Set(index, Mathf.Max(0, health));
            if (_victim[index] != null)
            {
                _hurtWhileHolding[index] += amount;
                if (health > 0 && _hurtWhileHolding[index] >= 50) Grabs.Release(index, 1.5f);
            }
            if (health > 0) return;

            Vector3 at = _match.ZombieSpots[index];
            Grabs.Release(index, 0f);
            if (kind == Enemies.Brute) _kills++;
            _match.ZombieKinds.Set(index, 0);
            if (shooter != null)
            {
                shooter.ScoreKill();
                shooter.Coins += (e.Boss ? 100 : 2 + e.Health / 25);
            }

            switch (e.Trait)
            {
                case Trait.Bloat:
                    var all = PlayerRegistry.All;
                    for (int i = 0; i < all.Count; i++)
                        if (all[i] != null && all[i].Health.IsAlive && Flat(all[i].transform.position - at).magnitude < 4.5f) all[i].Blind(4f);
                    for (int n = 0; n < 3; n++) _births.Add(new Vector4(at.x + n - 1, 0f, at.z + (n % 2), Enemies.Walker));
                    Floor.AddPool(PoolKind.Acid, at, 2f);
                    break;
                case Trait.Bomber: Floor.AddPool(PoolKind.Warning, at, 0.8f, -1, _chapter != null ? 16 : 30); break;
                case Trait.Burn: Floor.AddPool(PoolKind.Fire, at, 6f); break;
                case Trait.Splitter:
                    // La hidra se parte en dos divididos, y cada uno en dos reptadores.
                    int young = kind == Enemies.Hydra ? Enemies.Divided : Enemies.Crawler;
                    for (int n = -1; n <= 1; n += 2) _births.Add(new Vector4(at.x + n, 0f, at.z, young));
                    break;
            }
        }

        public static void Hit(int index, int amount, int attackerSeat)
        {
            var self = _instance;
            if (self == null || !self._match.Object.HasStateAuthority) return;
            self.Damage(index, amount, attackerSeat, true);
        }

        /// <summary>Cohetes y barriles tambien se llevan zombies.</summary>
        public static void Blast(Vector3 position, float radius, int damage, int attackerSeat)
        {
            var self = _instance;
            if (self == null || !MatchSetup.Zombies || self._match == null) return;
            self.Floor.Harm(position, radius, damage * 2, attackerSeat);
        }
    }

    public class ZombieTarget : MonoBehaviour, IDamageable
    {
        /// <summary>La caja de impacto del zombie numero index, sobre el cuerpo que dibuja la vista.</summary>
        public static void Attach(GameObject body, int index)
        {
            body.AddComponent<Rigidbody>().isKinematic = true;
            body.AddComponent<CapsuleCollider>();
            body.AddComponent<ZombieTarget>().Index = index;
        }

        /// <summary>Ajusta la capsula al tipo que ocupa el hueco (el cuerpo va escalado a su tamano).</summary>
        public static void Fit(Transform body, Enemy type)
        {
            var capsule = body.GetComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 1.6f, 0f);
            capsule.height = 3.2f;
            capsule.radius = type.Radius / type.Size;
        }

        public int Index;
        public bool IsAlive => gameObject.activeSelf;
        public void TakeDamage(int amount, int attackerSeat) => Zombies.Hit(Index, amount, attackerSeat);
    }
}
