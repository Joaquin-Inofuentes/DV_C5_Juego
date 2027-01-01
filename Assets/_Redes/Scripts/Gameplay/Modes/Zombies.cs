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
    public enum PoolKind { None, Acid, Fire, Flames, Warning, Lure, Web, Frag }

    /// <summary>Carta de corrupcion: un agregado distinto en cada ronda.</summary>
    public enum Rule { None, Frenzy, Hardened, Fog, Scarce, Restless }

    /// <summary>
    /// La horda (solo host). No son objetos de red: viajan como arreglos en el arbitro, asi 24 cuestan poco.
    /// Supervivencia: oleadas sin fin. Campana: capitulos con objetivos, puzzles y jefes. Un director dosifica
    /// los especiales y las avalanchas segun como venga el equipo.
    /// </summary>
    public class Zombies
    {
        public const int Slots = 24, Pools = 10;
        public const float PlateSeconds = 3f, RefugeRadius = 5f;

        /// <summary>Se puede comprar: el refugio esta abierto y el soldado esta en el (con un metro de gracia).</summary>
        public static bool InStore(bool open, Vector3 spot, Vector3 at) => open && Vector3.Distance(at, spot) < RefugeRadius + 1f;
        private const float SpawnEvery = 0.9f, BreakSeconds = 4f, SampleSeconds = 4.5f, CardSeconds = 15f;

        public static float PoolRadius(PoolKind kind) => kind == PoolKind.Frag ? 4f : kind == PoolKind.Warning || kind == PoolKind.Flames ? 3f : kind == PoolKind.Lure ? 1f : 2.2f;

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
            new Line("SARGENTO VEGA", "Elijan su carta. Rápido."),
            new Line("MORA", "Refugio asegurado. Compren y prepárense."),
            new Line("SARGENTO VEGA", "Se abre la puerta. ¡Vamos!")
        };

        private static Zombies _instance;

        private readonly MatchNetworkController _match;
        private readonly float[] _nextHit = new float[Slots], _nextTurn = new float[Slots], _ready = new float[Slots], _stun = new float[Slots], _rush = new float[Slots];
        private readonly Vector3[] _heading = new Vector3[Slots], _charge = new Vector3[Slots];
        private readonly NetworkPlayer[] _victim = new NetworkPlayer[Slots];
        private readonly int[] _hurtWhileHolding = new int[Slots];
        private readonly float[] _heldFor = new float[Slots];
        private readonly bool[] _awake = new bool[Slots];
        private readonly float[] _poolEnd = new float[Pools], _poolNext = new float[Pools];
        private readonly int[] _poolSeat = new int[Pools], _poolDamage = new int[Pools];
        private readonly float[] _taking = new float[4];
        private readonly bool[] _standing = new bool[4];
        private float _nextSpawn, _breakUntil, _nextSpecial, _nextHorde, _stress, _cardDeadline, _plates;
        private int _queue, _bosses, _lastHealth;
        private bool _started, _halfCards, _evacuation;
        private float _refugeUntil, _safeTime, _nextRest;
        private float _waveAt;   // cuando empezo la oleada, en el reloj sin refugios
        private int _shopped;
        private static bool Versus => MatchSetup.Active == Mode.Versus;
        /// <summary>Lo que cada puesto se lleva al capitulo siguiente.</summary>
        private static readonly Dictionary<int, (int coins, int melee, int cards, int mods)> Carry = new Dictionary<int, (int, int, int, int)>();
        private Chapter _chapter;
        private readonly Queue<int> _extra = new Queue<int>();
        private readonly List<Vector4> _births = new List<Vector4>();
        private int _beat, _total, _kills, _round;
        private float _progress, _nextReport, _nextMedic;

        public Zombies(MatchNetworkController match)
        {
            _match = match;
            _instance = this;
        }

        private int Size => MatchSetup.Size;
        private Rule Rule => (Rule)_match.Rule;
        // La campana dura el triple: menos zombis a la vez, mas espaciados y que pegan menos, o nadie llega al final.
        private int Cap => MatchSetup.Active == Mode.Versus ? Modes.Versus.Commons * 2 : _chapter != null ? Mathf.Min(Slots, _chapter.Goal == Goal.Hunt || _chapter.Goal == Goal.Boss || _chapter.Goal >= Goal.Plates ? 2 + 2 * Size : 4 + 2 * Size) : Mathf.Min(Slots, 6 + 4 * Size);
        private int Count(int zombies) => Mathf.RoundToInt(zombies * (0.55f + 0.2f * Size) * DifficultyDirector.WaveSize);
        private int Tier => _chapter != null ? _chapter.Tier : _match.Wave;
        private int BossKind => _chapter != null ? _chapter.Boss : (Mathf.Max(0, _match.Wave / 5 - 1) % 4) switch { 1 => Enemies.Matriarch, 2 => Enemies.Warden, 3 => Enemies.AshKing, _ => Enemies.Zero };

        /// <summary>Vida con la que aparece: los jefes y los nidos crecen con la cantidad de soldados.</summary>
        public static int MaxHealth(int kind, int size)
        {
            Enemy e = Enemies.All[kind];
            return e.Boss ? e.Health * (2 + size) / 3 : kind == Enemies.Nest ? e.Health + 40 * size : e.Health;
        }

        private int SpawnHealth(int kind) => Mathf.RoundToInt(MaxHealth(kind, Size) * (Rule == Rule.Hardened ? 1.3f : 1f) * DifficultyDirector.EnemyHealth);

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

            foreach (Vector4 birth in _births) Place((int)birth.w, birth);
            _births.Clear();

            if (_match.Refuge) { Rest(); return; }
            if (Versus)
            {
                if (alive < Modes.Versus.Commons && time >= _nextSpawn && Spawn(99)) _nextSpawn = time + 3f;
                if (alive < Modes.Versus.Commons) _queue = Mathf.Max(_queue, 1);
                if ((_queue > 0 || _extra.Count > 0) && alive < Cap && time >= _nextSpawn && Spawn(99)) _nextSpawn = time + 1.5f;
                TickPools(_match.Elapsed);
                Move(_match.Elapsed);
                return;
            }
            Direct(time, alive);

            // Goteo sin fin en los objetivos que no son "matar a todos".
            if (_chapter != null && _chapter.Goal != Goal.Purge && _chapter.Goal != Goal.Boss && alive < 2 + Size) _queue = Mathf.Max(_queue, 1);

            if ((_queue > 0 || _bosses > 0 || _extra.Count > 0) && alive < Cap && alive + nests < Slots && time >= _nextSpawn && Spawn(specials))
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
            else Mission(time, alive, nests);

            if (_match.Phase != MatchPhase.Playing) return;
            Winds();
            Cards(_match.Elapsed);
            TickPools(_match.Elapsed);
            Move(_match.Elapsed);
            Carrying();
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

        // ---------------------------------------------------------------- cartas

        private void NewRound()
        {
            _match.CardRound++;
            _cardDeadline = _match.Elapsed + CardSeconds;
            _match.Rule = _match.CardRound < 2 ? 0 : _chapter != null && _chapter.Dark ? (int)Rule.Fog : Random.Range(1, RuleNames.Length);
            if (_chapter != null && _chapter.Dark) _match.Rule = (int)Rule.Fog;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && Survivor.Has(all[i], Card.Scavenger)) Survivor.Give(all[i], (Throwable)Random.Range(1, 4));
        }

        private void Cards(float time)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || p.PickedRound >= _match.CardRound) continue;
                if (p.IsBot || time > _cardDeadline) Survivor.Pick(_match, p, Random.Range(0, 3));
            }
        }

        // ---------------------------------------------------------------- refugio y tienda

        /// <summary>Respiro entre rondas: zona a la que no entran, cura y tienda. Se sale cuando todos estan listos.</summary>
        private void StartRefuge(float seconds)
        {
            _refugeUntil = _match.Elapsed + seconds;
            _match.Refuge = true;
            _match.RefugeSpot = Free(MapDefs.Center(MapDefs.Active));
            _match.RefugeLeft = seconds;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == 0 || kind == Enemies.Nest || Enemies.All[kind].Boss) continue;
                Release(i, 0f);
                _match.ZombieKinds.Set(i, 0);
            }
            for (int i = 0; i < Pools; i++) _match.PoolKinds.Set(i, 0);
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
            Cards(_match.Elapsed);
            if (_match.RefugeLeft > 0f && (people == 0 || ready < people)) return;
            _match.Refuge = false;
            _breakUntil = 0f;
            _nextHorde = 0f;
            Say(11);
        }

        public void Summon(int count) => Reinforce(Enemies.Walker, count);

        // ---------------------------------------------------------------- objetivos

        /// <summary>Avance del capitulo, avisos por radio y condicion de victoria.</summary>
        private void Mission(float time, int alive, int nests)
        {
            float progress = 0f;
            bool won = false;
            switch (_chapter.Goal)
            {
                case Goal.Purge:
                    int left = _queue + _extra.Count + alive;
                    progress = 1f - (float)left / Mathf.Max(1, _total);
                    _match.ZombiesLeft = left;
                    won = left == 0;
                    break;
                case Goal.Hold:
                    _match.ObjectiveSeconds = Mathf.Max(0f, _chapter.Target - time);
                    progress = time / _chapter.Target;
                    won = time >= _chapter.Target;
                    break;
                case Goal.Nests:
                    if (nests == 0 && _match.MissionDone < _chapter.Target && (_round + 1) * 3 < _chapter.Target && _match.MissionDone >= _round * 3)
                    {
                        _match.MissionDone = (_round + 1) * 3;
                        nests = NextRound();
                    }
                    _match.MissionDone = _round * 3 + 3 - nests;
                    progress = (float)_match.MissionDone / _chapter.Target;
                    for (int i = 0, n = 0; i < Slots && n < 3; i++)
                        if (_match.ZombieKinds[i] == Enemies.Nest) _match.MissionSpots.Set(n++, _match.ZombieSpots[i]);
                    for (int n = nests; n < 3; n++) _match.MissionSpots.Set(n, Vector3.zero);
                    won = _match.MissionDone >= _chapter.Target;
                    break;
                case Goal.Samples:
                    Collect();
                    if (_match.MissionDone == (_round + 1) * 3 && _match.MissionDone < _chapter.Target) NextRound();
                    progress = (float)_match.MissionDone / _chapter.Target;
                    won = _match.MissionDone >= _chapter.Target;
                    break;
                case Goal.Hunt:
                    _match.MissionDone = Mathf.Min(_kills, _chapter.Target);
                    progress = (float)_match.MissionDone / _chapter.Target;
                    won = _match.MissionDone >= _chapter.Target;
                    break;
                case Goal.Boss:
                    int health = -1, full = 1;
                    for (int i = 0; i < Slots; i++)
                        if (_match.ZombieKinds[i] == _chapter.Boss) { health = _match.ZombieHealth[i]; full = SpawnHealth(_chapter.Boss); }
                    bool spawned = _bosses == 0 && _births.Count == 0;
                    progress = !spawned ? 0f : health < 0 ? 1f : 1f - (float)health / full;
                    _match.MissionDone = Mathf.RoundToInt((1f - progress) * 100f);
                    won = spawned && health < 0;
                    break;
                case Goal.Plates:
                    won = Plates();
                    progress = (float)_match.MissionDone / _chapter.Target;
                    break;
                case Goal.Code:
                    won = Code();
                    progress = (_match.MissionDone * 4f + _match.PuzzleStep) / (_chapter.Target * 4f);
                    break;
                case Goal.Carry:
                    won = Deliveries();
                    progress = (float)_match.MissionDone / _chapter.Target;
                    break;
                case Goal.Escape:
                    won = Escape(time);
                    progress = _evacuation ? 0.95f : time / _chapter.Target * 0.9f;
                    break;
            }

            _progress = Mathf.Max(_progress, progress);
            if (!_halfCards && _progress >= 0.5f) { _halfCards = true; NewRound(); StartRefuge(18f); }
            if (time >= _nextMedic)
            {
                _nextMedic = time + 2f;
                var squad = PlayerRegistry.All;
                for (int i = 0; i < squad.Count; i++)
                    if (squad[i] != null && squad[i].Health.IsAlive) squad[i].Health.Heal(2);
            }
            if (time >= _nextReport)
            {
                _nextReport = time + 30f;
                RedesLog.Warn(RedesLog.MATCH, $"[BAL] level {_match.Level + 1} t={time:0}s progress={_progress:0.00}");
            }
            if (won)
            {
                var team = PlayerRegistry.All;
                for (int i = 0; i < team.Count; i++)
                    if (team[i] != null) Carry[team[i].Seat] = (team[i].Coins + 40, team[i].Melee, team[i].CardBits, team[i].ModBits);
                _match.Finish(PlayerTeam.Blue, -1, false);
                return;
            }

            if (_beat < _chapter.Beats.Length && _progress >= _chapter.Beats[_beat].At)
            {
                Beat beat = _chapter.Beats[_beat++];
                _match.Beat = _beat;
                HealSquad(20);
                float scale = 0.5f + 0.15f * Size;
                Reinforce(Enemies.Walker, Mathf.RoundToInt(beat.Walkers * scale));
                Reinforce(Enemies.Runner, Mathf.RoundToInt(beat.Runners * scale));
                Reinforce(Enemies.Brute, beat.Brutes);
            }
        }

        private void Reinforce(int kind, int count)
        {
            for (int i = 0; i < count; i++) _extra.Enqueue(kind);
            _total += count;
        }

        /// <summary>Muestras: un soldado parado encima las va extrayendo.</summary>
        private void Collect()
        {
            for (int s = 0; s < 3; s++)
            {
                Vector3 spot = _match.MissionSpots[s];
                if (spot == Vector3.zero) continue;
                bool standing = Someone(spot, 2f, false) != null;
                _taking[s] = standing ? _taking[s] + _match.Runner.DeltaTime : Mathf.Max(0f, _taking[s] - _match.Runner.DeltaTime);
                if (_taking[s] < SampleSeconds * 2.5f) continue;   // en campana extraer lleva mas
                _match.MissionSpots.Set(s, Vector3.zero);
                _match.MissionDone++;
            }
        }

        private static NetworkPlayer Someone(Vector3 spot, float radius, bool humansOnly)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i].Infected > 0 || !all[i].Health.IsAlive || (humansOnly && all[i].IsBot)) continue;
                Vector3 to = all[i].transform.position - spot;
                to.y = 0f;
                if (to.magnitude < radius) return all[i];
            }
            return null;
        }

        private static int Standing
        {
            get
            {
                int n = 0;
                var all = PlayerRegistry.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].Infected == 0 && all[i].Health.IsAlive) n++;
                return n;
            }
        }

        /// <summary>Cuantas placas hay que pisar a la vez: una por soldado en pie, hasta tres.</summary>
        private int PlatesNeeded => Mathf.Clamp(Size, 1, 3);

        /// <summary>Todas las placas pisadas al mismo tiempo durante unos segundos.</summary>
        private bool Plates()
        {
            int needed = PlatesNeeded, pressed = 0, shown = 0;
            for (int s = 0; s < needed; s++)
            {
                Vector3 spot = _match.MissionSpots[s];
                if (spot == Vector3.zero) continue;
                shown++;
                // Si quedan menos en pie que placas, las pisadas quedan trabadas un momento.
                if (Someone(spot, 1.8f, false) != null) { pressed++; _taking[s] = _match.Elapsed + (Standing < needed ? 9f : 0.2f); }
                else if (_match.Elapsed < _taking[s]) pressed++;
            }
            _plates = shown > 0 && pressed == shown ? _plates + _match.Runner.DeltaTime : 0f;
            _match.PuzzleStep = pressed;
            if (_plates < PlateSeconds) return false;
            _plates = 0f;
            _match.MissionDone++;
            Say(6);
            if (_match.MissionDone >= _chapter.Target) return true;
            _round++;
            PlaceTargets();
            Reinforce(Enemies.Walker, 2 + Size);
            return false;
        }

        /// <summary>Los colores (0..3) en el orden pedido por la semilla.</summary>
        public static int CodeColor(int seed, int step)
        {
            var order = new[] { 0, 1, 2, 3 };
            var random = new System.Random(seed);
            for (int i = 3; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order[step % 4];
        }

        /// <summary>Cuatro consolas de colores que pisan las personas en el orden que muestra la pantalla.</summary>
        private bool Code()
        {
            for (int s = 0; s < 4; s++)
            {
                bool now = Someone(_match.MissionSpots[s], 1.6f, true) != null;
                bool entered = now && !_standing[s];
                _standing[s] = now;
                if (!entered) continue;
                int done = -1;
                for (int k = 0; k < _match.PuzzleStep; k++) if (CodeColor(_match.PuzzleSeed, k) == s) done = k;
                if (done >= 0) continue;   // ya estaba bien puesta
                if (CodeColor(_match.PuzzleSeed, _match.PuzzleStep) == s) _match.PuzzleStep++;
                else
                {
                    _match.PuzzleStep = 0;
                    Say(5);
                    Reinforce(Enemies.Walker, 3 + Size);
                    Reinforce(Enemies.Runner, 2);
                }
            }
            if (_match.PuzzleStep < 4) return false;
            _match.MissionDone++;
            _match.PuzzleStep = 0;
            _match.PuzzleSeed = Random.Range(1, 1000000);
            Say(6);
            return _match.MissionDone >= _chapter.Target;
        }

        /// <summary>Bidones al generador. El que carga camina lento y no dispara: los otros lo cubren.</summary>
        private bool Deliveries()
        {
            var all = PlayerRegistry.All;
            Vector3 generator = _match.MissionSpots[3];
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || !p.Carrying) continue;
                Vector3 to = p.transform.position - generator;
                to.y = 0f;
                if (to.magnitude > 2.4f) continue;
                p.Carrying = false;
                _match.MissionDone++;
                Say(6);
                Reinforce(Enemies.Walker, 1 + Size);
            }
            return _match.MissionDone >= _chapter.Target;
        }

        private void Carrying()
        {
            if (_chapter == null || _chapter.Goal != Goal.Carry) return;
            var all = PlayerRegistry.All;
            int held = 0;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || !p.Carrying) continue;
                if (!p.Health.IsAlive)   // se le cae: queda donde cayo
                {
                    p.Carrying = false;
                    for (int s = 0; s < 3; s++)
                        if (_match.MissionSpots[s] == Vector3.zero) { _match.MissionSpots.Set(s, Flat(p.transform.position)); break; }
                    continue;
                }
                held++;
            }
            int loose = 0;
            for (int s = 0; s < 3; s++)
            {
                Vector3 can = _match.MissionSpots[s];
                if (can == Vector3.zero) continue;
                NetworkPlayer taker = Someone(can, 1.5f, true) ?? Someone(can, 1.5f, false);
                if (taker != null && !taker.Carrying && taker.HeldBy == 0)
                {
                    taker.Carrying = true;
                    _match.MissionSpots.Set(s, Vector3.zero);
                    held++;
                }
                else loose++;
            }
            if (loose == 0 && held == 0 && _match.MissionDone < _chapter.Target) PlaceTargets();
        }

        /// <summary>Final: aguantar hasta que llegue el helicoptero y subir todos juntos.</summary>
        private bool Escape(float time)
        {
            _match.ObjectiveSeconds = Mathf.Max(0f, _chapter.Target - time);
            if (time < _chapter.Target) return false;
            if (!_evacuation)
            {
                _evacuation = true;
                _match.MissionSpots.Set(0, Free(MapDefs.Center(MapDefs.Active)));
                Say(8);
                Reinforce(Enemies.Walker, 4 + 2 * Size);
                Reinforce(Enemies.Runner, Size);
            }
            Vector3 zone = _match.MissionSpots[0];
            var all = PlayerRegistry.All;
            int inside = 0, standing = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                if (!all[i].Health.IsAlive) { if (!all[i].IsBot) return false; continue; }   // nadie se queda atras
                standing++;
                Vector3 to = all[i].transform.position - zone;
                to.y = 0f;
                if (to.magnitude < 4f) inside++;
            }
            _match.PuzzleStep = inside;
            return standing > 0 && inside == standing;
        }

        private float _nextWind;

        /// <summary>SECOND WIND: quien esta casi caido se recupera de a poco hasta un tercio de la vida.</summary>
        private void Winds()
        {
            if (_match.Elapsed < _nextWind) return;
            _nextWind = _match.Elapsed + 1f;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p != null && p.Infected == 0 && p.Health.IsAlive && Survivor.Has(p, Card.SecondWind) && p.Health.CurrentHealth * 3 < p.Health.MaxHealth) p.Health.Heal(3);
            }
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
            var all = PlayerRegistry.All;
            if (_match.Level == 0 || MatchSetup.Active != Mode.Campaign) Carry.Clear();
            if (Versus) { Modes.Versus.Reset(); _nextSpawn = _match.Elapsed + 8f; }
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                all[i].ResetSurvivor();
                if (Carry.TryGetValue(all[i].Seat, out var kept)) { all[i].Coins = kept.coins; all[i].Melee = kept.melee; all[i].CardBits = kept.cards; all[i].ModBits = kept.mods; }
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
                case Goal.Carry: PlaceTargets(); break;
            }
        }

        private static readonly Vector3[] Places =
        {
            new Vector3(-13f, 0f, 8f), new Vector3(13f, 0f, 9f), new Vector3(2f, 0f, -11f),
            new Vector3(13f, 0f, -8f), new Vector3(-13f, 0f, -8f), new Vector3(0f, 0f, 12f)
        };

        /// <summary>Nidos, muestras, placas, consolas o bidones; cada ronda rota las posiciones.</summary>
        private void PlaceTargets()
        {
            Vector3 center = MapDefs.Center(MapDefs.Active);
            if (_chapter.Goal == Goal.Code)
            {
                int[] corners = { 0, 1, 4, 3 };
                for (int s = 0; s < 4; s++) _match.MissionSpots.Set(s, Free(center + Places[corners[s]]));
                return;
            }
            if (_chapter.Goal == Goal.Plates)
            {
                for (int s = 0; s < 3; s++)
                {
                    _taking[s] = 0f;
                    _match.MissionSpots.Set(s, s < PlatesNeeded ? Free(center + Places[(_round * 2 + s) % Places.Length]) : Vector3.zero);
                }
                return;
            }
            if (_chapter.Goal == Goal.Carry)
            {
                _match.MissionSpots.Set(3, Free(center + Places[3]));
                int missing = Mathf.Min(3, _chapter.Target - _match.MissionDone);
                for (int s = 0; s < 3; s++) _match.MissionSpots.Set(s, s < missing ? Free(center + Places[s == 0 ? 4 : s - 1]) : Vector3.zero);
                return;
            }

            float side = _round % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = _round == 2 ? Places[i] * 0.6f : new Vector3(Places[i].x * side, 0f, Places[i].z * side);
                Vector3 at = Free(center + offset);
                if (_chapter.Goal == Goal.Samples) { _taking[i] = 0f; _match.MissionSpots.Set(i, at); continue; }
                int slot = i;
                for (int k = Slots - 1; k >= 0; k--) if (_match.ZombieKinds[k] == 0) slot = k;
                _match.ZombieSpots.Set(slot, at);
                _match.ZombieHealth.Set(slot, SpawnHealth(Enemies.Nest));
                _match.ZombieKinds.Set(slot, Enemies.Nest);
                _match.MissionSpots.Set(i, at);
            }
        }

        /// <summary>Ronda nueva: los caidos se levantan, el resto recupera vida y aparecen mas objetivos.</summary>
        private int NextRound()
        {
            _round++;
            HealSquad(35);
            PlaceTargets();
            return 3;
        }

        private void HealSquad(int amount)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                if (!all[i].Health.IsAlive) _match.Revive(all[i]);
                else all[i].Health.Heal(amount);
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static Vector3 Free(Vector3 wanted)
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

        // ---------------------------------------------------------------- apariciones

        private int Roll(int specialsAlive)
        {
            int tier = Tier;
            float r = Random.value;
            if (Versus) return r > 0.75f ? Enemies.Runner : Enemies.Walker;
            bool allowSpecial = _match.Elapsed >= _nextSpecial && specialsAlive < 2 + Size / 2 && _stress < 75f;
            if (allowSpecial && r < Mathf.Min(0.24f + tier * 0.05f, 0.6f))
            {
                int picked = 0, seen = 0;
                // Varias veces sale uno de los que atacan de lejos: escupen o atrapan y obligan a moverse.
                bool ranged = Random.value < 0.4f;
                for (int k = Enemies.Crawler + 1; k < Enemies.Count; k++)
                {
                    Enemy e = Enemies.All[k];
                    if (e.Boss || e.Tier > tier + 2) continue;
                    if (ranged && e.Trait != Trait.Spit && e.Trait != Trait.Tongue && e.Trait != Trait.Lasso && e.Trait != Trait.Web) continue;
                    if (Random.Range(0, ++seen) == 0) picked = k;
                }
                if (picked != 0)
                {
                    _nextSpecial = _match.Elapsed + Mathf.Max(2.5f, 8f - tier);
                    return picked;
                }
            }
            if (tier >= 3 && r > 0.92f) return Enemies.Brute;
            if (tier >= 2 && r > 0.68f) return Enemies.Runner;
            if (r > 0.56f) return Enemies.Crawler;
            // La tropa comun tambien viene variada.
            int form = Random.Range(0, 6);
            return form < 2 ? Enemies.Walker : Enemies.Common + form - 2;
        }

        private bool Spawn(int specialsAlive)
        {
            if (FreeSlot() < 0 || !TryEntrance(out Vector3 at)) return false;
            int kind;
            if (_bosses > 0 && (_queue <= 6 || _chapter != null)) { _bosses--; kind = BossKind; }
            else if (_extra.Count > 0) kind = _extra.Dequeue();
            else if (_queue > 0) { _queue--; kind = Roll(specialsAlive); }
            else return false;
            // Cazando brutos: cada tanto entra otro mientras falten.
            if (_chapter != null && _chapter.Goal == Goal.Hunt && kind != Enemies.Brute && Random.value < 0.12f && !Has(Enemies.Brute)) kind = Enemies.Brute;
            // Para probar un enemigo: -zombi=N (o ?zombi=N) hace que todos salgan de ese tipo.
            if (int.TryParse(Redes.Core.RedesLog.ReadArgument("-zombi"), out int forced) && forced > 0 && forced < Enemies.Count) kind = forced;
            Place(kind, at);
            return true;
        }

        private int FreeSlot()
        {
            for (int i = 0; i < Slots; i++) if (_match.ZombieKinds[i] == 0) return i;
            return -1;
        }

        private void Place(int kind, Vector3 at)
        {
            int slot = FreeSlot();
            if (slot < 0) return;
            _ready[slot] = _match.Elapsed + 1.5f;
            _stun[slot] = 0f;
            _rush[slot] = 0f;
            _victim[slot] = null;
            _awake[slot] = false;
            _match.ZombieSpots.Set(slot, Flat(at));
            _match.ZombieHealth.Set(slot, SpawnHealth(kind));
            _match.ZombieKinds.Set(slot, kind);
        }

        private bool Has(int kind)
        {
            for (int i = 0; i < Slots; i++) if (_match.ZombieKinds[i] == kind) return true;
            return false;
        }

        /// <summary>Entran por los bordes, lejos de los soldados.</summary>
        public bool TryEntrance(out Vector3 spot)
        {
            Vector3 center = MapDefs.Center(MapDefs.Active);
            var spawner = Object.FindAnyObjectByType<PlayerSpawner>();
            Vector3[] anchors = MapDefs.Active == MapId.City && spawner != null ? spawner.Points() : null;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector3 p;
                if (anchors != null && anchors.Length > 0)
                {
                    Vector2 jitter = Random.insideUnitCircle * 6f;
                    p = anchors[Random.Range(0, anchors.Length)] + new Vector3(jitter.x, 0f, jitter.y);
                }
                else
                    p = center + (Random.value < 0.5f
                        ? new Vector3(Random.value < 0.5f ? -20.5f : 20.5f, 0f, Random.Range(-14f, 14f))
                        : new Vector3(Random.Range(-19f, 19f), 0f, Random.value < 0.5f ? -15.5f : 15.5f));
                p.y = 0f;
                if (Physics.CheckSphere(p + Vector3.up * 1.4f, 0.7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Nearest(p, out float distance) != null && distance < 11f) continue;
                spot = p;
                return true;
            }
            spot = default;
            return false;
        }

        private static NetworkPlayer Nearest(Vector3 from, out float distance)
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

        // ---------------------------------------------------------------- suelo

        public void AddPool(PoolKind kind, Vector3 at, float seconds, int seat = -1, int damage = 0)
        {
            int slot = 0;
            for (int i = 0; i < Pools; i++)
            {
                if (_match.PoolKinds[i] == 0) { slot = i; break; }
                if (_poolEnd[i] < _poolEnd[slot]) slot = i;
            }
            _poolEnd[slot] = _match.Elapsed + seconds;
            _poolNext[slot] = 0f;
            _poolSeat[slot] = seat;
            _poolDamage[slot] = damage;
            _match.PoolSpots.Set(slot, Flat(at));
            _match.PoolKinds.Set(slot, (int)kind);
        }

        private void TickPools(float time)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < Pools; i++)
            {
                var kind = (PoolKind)_match.PoolKinds[i];
                if (kind == PoolKind.None) continue;
                Vector3 at = _match.PoolSpots[i];
                float radius = PoolRadius(kind);
                bool over = time >= _poolEnd[i], beat = time >= _poolNext[i];
                if (beat) _poolNext[i] = time + 0.6f;

                if (kind == PoolKind.Flames && beat) Harm(at, radius, 14, _poolSeat[i]);
                if (over && kind == PoolKind.Lure) Harm(at, 4f, 150, _poolSeat[i]);
                if (over && kind == PoolKind.Frag) Harm(at, radius, 130, _poolSeat[i]);
                if (over && (kind == PoolKind.Lure || kind == PoolKind.Frag)) _match.BlastCount++;

                for (int k = 0; k < all.Count; k++)
                {
                    NetworkPlayer p = all[k];
                    if (p == null || p.Infected > 0 || !p.Health.IsAlive) continue;
                    if (Flat(p.transform.position - at).magnitude > radius) continue;
                    if (kind == PoolKind.Web) p.Slow(0.3f);
                    else if ((kind == PoolKind.Acid || kind == PoolKind.Fire) && beat) Hurt(p, 4, Vector3.up);
                    else if (kind == PoolKind.Warning && over) Hurt(p, _poolDamage[i], Flat(p.transform.position - at).normalized);
                }
                if (over) _match.PoolKinds.Set(i, 0);
            }
        }

        private void Hurt(NetworkPlayer p, int damage, Vector3 direction)
        {
            if (damage <= 0) return;
            if (MatchSetup.Active == Mode.Versus) damage = Mathf.Max(1, Mathf.RoundToInt(damage * Modes.Versus.Hurt));
            if (Survivor.Has(p, Card.Thick)) damage = Mathf.Max(1, damage * 3 / 4);
            p.Health.TakeHazard(damage, direction);
        }

        private void Harm(Vector3 at, float radius, int damage, int seat)
        {
            for (int i = 0; i < Slots; i++)
            {
                if (_match.ZombieKinds[i] == 0) continue;
                if (Flat(_match.ZombieSpots[i] - at).magnitude <= radius + 0.5f) Damage(i, damage, seat, false);
            }
        }

        // ---------------------------------------------------------------- conductas

        private static readonly float[] Turns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f };
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private static bool Wall(Vector3 at, Vector3 way, float length = 1.4f)
        {
            int count = Physics.SphereCastNonAlloc(at + Vector3.up * 1.4f, 0.5f, way, Hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponentInParent<NetworkPlayer>() == null && Hits[i].collider.GetComponent<ZombieTarget>() == null) return true;
            return false;
        }

        private int Blow(Enemy e)
        {
            float raw = _chapter == null ? e.Damage : Mathf.Max(1, e.Health >= 220 ? e.Damage / 3 : e.Damage / 2);
            if (raw <= 0f) return 0;
            float hit = raw * DifficultyDirector.EnemyDamage;
            int whole = Mathf.FloorToInt(hit);
            return Mathf.Max(1, whole + (Random.value < hit - whole ? 1 : 0));   // al azar: la media sigue la curva
        }

        /// <summary>Alguien lo agarro: queda fuera de combate hasta que lo suelten.</summary>
        /// <summary>Toques que hacen falta para sacarse un perro de encima.</summary>
        public const int MashNeeded = 8;

        private readonly System.Collections.Generic.Dictionary<NetworkPlayer, float> _freeUntil = new System.Collections.Generic.Dictionary<NetworkPlayer, float>();

        private void Grab(int i, NetworkPlayer p)
        {
            if (p.HeldBy != 0) return;
            // Recien soltado tiene un respiro: si no, lo encadenaban sin dejarlo jugar.
            if (_freeUntil.TryGetValue(p, out float until) && _match.Elapsed < until) return;
            p.Escape = 0;
            p.HeldBy = i + 1;
            p.Pull = Vector3.zero;
            _victim[i] = p;
            _hurtWhileHolding[i] = 0;
            _heldFor[i] = 0f;
            Say(4);
        }

        private void Release(int i, float stun)
        {
            NetworkPlayer p = _victim[i];
            _victim[i] = null;
            if (p != null && p.IsSpawned && p.HeldBy == i + 1) { p.HeldBy = 0; p.Pull = Vector3.zero; _freeUntil[p] = _match.Elapsed + 3.5f; }
            _stun[i] = _match.Elapsed + stun;
            _ready[i] = _match.Elapsed + stun + 4f;
        }

        private void Holding(int i, Enemy e, float time, Vector3 at)
        {
            NetworkPlayer p = _victim[i];
            if (p == null || !p.IsSpawned || !p.Health.IsAlive || p.HeldBy != i + 1) { Release(i, 1f); return; }
            _heldFor[i] += _match.Runner.DeltaTime;
            if (p.Escape >= MashNeeded)   // se sacudio solo: y todo alrededor explota
            {
                Release(i, 2.5f);
                Vector3 center = p.transform.position;
                for (int k = 0; k < Slots; k++)
                    if (_match.ZombieKinds[k] > 0 && (_match.ZombieSpots[k] - center).sqrMagnitude < 4.5f * 4.5f) Damage(k, 120, p.Seat, false);
                return;
            }
            // Solo (o con la carta) se suelta despues de un rato; si no, hace falta un companero.
            bool alone = Standing <= 1;
            if (e.Trait == Trait.Bite)
            {
                // El perro clava los dientes: no se puede caminar hasta sacudirselo (o hasta que se canse).
                if (_heldFor[i] >= 10f) { Release(i, 2.5f); return; }
                p.Pull = Vector3.zero;
                _match.ZombieSpots.Set(i, Flat(p.transform.position + p.transform.forward * 0.8f));
                if (time < _nextHit[i]) return;
                _nextHit[i] = time + 1f;
                Hurt(p, Mathf.Max(1, Blow(e) / 2), Vector3.up);
                return;
            }
            if (e.Trait == Trait.Lasso)
            {
                // Atrapado por el lazo: hay que forcejear (si no, suelta a los nueve segundos), arrastrado hacia el lazador.
                if (_heldFor[i] >= 9f) { Release(i, 2f); return; }
                p.Pull = Flat(at - p.transform.position).magnitude > 2f ? Flat(at - p.transform.position).normalized * 2.2f : Vector3.zero;
                if (time < _nextHit[i]) return;
                _nextHit[i] = time + 1f;
                Hurt(p, Mathf.Max(1, Blow(e) / 2), Vector3.up);
                return;
            }
            float free = Survivor.Has(p, Card.Escape) ? 2.5f : alone ? 9f : float.MaxValue;
            if (_heldFor[i] >= free) { Release(i, 2.5f); return; }

            if (e.Trait == Trait.Tongue) p.Pull = Flat(at - p.transform.position).magnitude > 1.8f ? Flat(at - p.transform.position).normalized * 3f : Vector3.zero;
            else if (e.Trait == Trait.Ride)
            {
                p.Pull = Quaternion.Euler(0f, i * 67f + time * 40f, 0f) * Vector3.forward * 3f;
                _match.ZombieSpots.Set(i, Flat(p.transform.position));
            }
            if (time < _nextHit[i]) return;
            _nextHit[i] = time + 1f;
            Hurt(p, Mathf.Max(1, Blow(e)), Vector3.up);
        }

        private bool Lured(out Vector3 spot)
        {
            for (int i = 0; i < Pools; i++)
                if (_match.PoolKinds[i] == (int)PoolKind.Lure) { spot = _match.PoolSpots[i]; return true; }
            spot = default;
            return false;
        }

        private void Move(float time)
        {
            float step = _match.Runner.DeltaTime;
            bool lured = Lured(out Vector3 lure);
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == 0 || kind == Enemies.Nest) continue;
                Enemy e = Enemies.All[kind];
                Vector3 at = _match.ZombieSpots[i];
                if (_victim[i] != null && !_victim[i].IsSpawned) _victim[i] = null;   // se fue de la partida
                if (_victim[i] != null) { Holding(i, e, time, at); continue; }
                if (time < _stun[i]) continue;

                if (_rush[i] > 0f) { Rush(i, e, at, step); continue; }

                NetworkPlayer target = Nearest(at, out float distance);
                if (target == null) continue;
                Vector3 goal = target.transform.position;
                if (lured && !e.Boss)
                {
                    goal = lure;
                    distance = Flat(lure - at).magnitude;
                    target = null;
                }
                Vector3 to = Flat(goal - at);
                float speed = e.Speed * (Rule == Rule.Frenzy ? 1.2f : 1f) * DifficultyDirector.EnemySpeed;
                if (e.Boss && _match.ZombieHealth[i] < SpawnHealth(kind) / 3) speed *= 1.6f;
                if (Rallied(i, at)) speed *= 1.35f;

                if (target != null && !Ability(i, e, time, at, target, distance, ref speed, ref to)) continue;

                if (distance < e.Radius + 1.1f && target != null)
                {
                    if (e.Trait == Trait.Ride || e.Trait == Trait.Swallow) { if (time >= _ready[i]) Grab(i, target); }
                    else if (e.Trait == Trait.Bloat) { Damage(i, 100000, -1, false); continue; }
                    else if (e.Trait == Trait.Bomber)
                    {
                        AddPool(PoolKind.Warning, at, 0.7f, -1, _chapter != null ? 16 : 30);
                        _match.ZombieKinds.Set(i, 0);
                        continue;
                    }
                    if (time >= _nextHit[i])
                    {
                        _nextHit[i] = time + 1f;
                        Hurt(target, Blow(e), to.normalized);
                    }
                    continue;
                }

                if (speed <= 0f || to.sqrMagnitude < 0.25f) continue;
                if (time >= _nextTurn[i] || time + 1f < _nextTurn[i])
                {
                    _nextTurn[i] = time + 0.3f;
                    Vector3 wish = to.normalized;
                    _heading[i] = wish;
                    foreach (float turn in Turns)
                    {
                        Vector3 way = Quaternion.Euler(0f, i % 2 == 0 ? turn : -turn, 0f) * wish;
                        if (Wall(at, way)) continue;
                        _heading[i] = way;
                        break;
                    }
                }

                Vector3 push = Vector3.zero;
                for (int k = 0; k < Slots; k++)
                {
                    if (k == i || _match.ZombieKinds[k] == 0) continue;
                    Vector3 away = at - _match.ZombieSpots[k];
                    float gap = e.Radius + Enemies.All[_match.ZombieKinds[k]].Radius - away.magnitude;
                    if (gap > 0f) push += away.normalized * gap;
                }
                _match.ZombieSpots.Set(i, at + (_heading[i] * speed + push * 3f) * step);
            }
        }

        private bool Rallied(int self, Vector3 at)
        {
            for (int k = 0; k < Slots; k++)
                if (k != self && _match.ZombieKinds[k] != 0 && Enemies.All[_match.ZombieKinds[k]].Trait == Trait.Rally && (_match.ZombieSpots[k] - at).sqrMagnitude < 36f) return true;
            return false;
        }

        /// <summary>La habilidad propia de cada uno. Devuelve false si en este tick no sigue caminando.</summary>
        private bool Ability(int i, Enemy e, float time, Vector3 at, NetworkPlayer target, float distance, ref float speed, ref Vector3 to)
        {
            bool ready = time >= _ready[i];
            bool sees = distance > 0.5f && !Wall(at, Flat(target.transform.position - at).normalized, Mathf.Max(0.1f, distance - 1.5f));
            switch (e.Trait)
            {
                case Trait.Pounce:
                    if (ready && sees && distance > 3f && distance < 9f) { _rush[i] = distance / 14f + 0.15f; _charge[i] = to.normalized * 14f; _ready[i] = time + 6f; return false; }
                    if (ready && distance < e.Radius + 1.2f) Grab(i, target);
                    return true;
                case Trait.Charge:
                    if (ready && sees && distance > 3f && distance < 13f)
                    {
                        _stun[i] = time + 0.7f;   // toma envion: es el momento de correrse
                        _rush[i] = 1.1f;
                        _charge[i] = to.normalized * 13f;
                        _ready[i] = time + 7f;
                        AddPool(PoolKind.Warning, at + to.normalized * Mathf.Min(distance, 7f), 0.7f);
                        return false;
                    }
                    return true;
                case Trait.Tongue:
                    if (ready && sees && distance > 3f && distance < 10f && target.HeldBy == 0) { Grab(i, target); return false; }
                    if (distance < 7f) speed = 0f;
                    return true;
                case Trait.Lasso:
                    if (ready && sees && distance > 3f && distance < 10f && target.HeldBy == 0) { Grab(i, target); return false; }
                    if (distance < 8f) speed = 0f;
                    return true;
                case Trait.Bite:
                    if (ready && distance < e.Radius + 1.2f) Grab(i, target);
                    return true;
                case Trait.Spit:
                case Trait.Web:
                    if (ready && sees && distance < 12f)
                    {
                        _ready[i] = time + (e.Trait == Trait.Spit ? 6f : 5f);
                        AddPool(e.Trait == Trait.Spit ? PoolKind.Acid : PoolKind.Web, target.transform.position, 5f);
                    }
                    if (distance < 7f) speed = 0f;
                    return true;
                case Trait.Tank:
                    if (ready && distance > 4f && distance < 18f)
                    {
                        _ready[i] = time + (e.Boss ? 3.5f : 6f);
                        AddPool(PoolKind.Warning, target.transform.position, 1.2f, -1, Blow(e) + 6);
                        if (e.Boss) AddPool(PoolKind.Fire, at, 4f);
                    }
                    return true;
                case Trait.Slam:
                    if (ready && distance < 3.2f)
                    {
                        _ready[i] = time + 3.5f;
                        _stun[i] = time + 1f;
                        AddPool(PoolKind.Warning, at, 0.9f, -1, Blow(e) + 4);
                        return false;
                    }
                    return true;
                case Trait.Sleeper:
                    if (!_awake[i]) _awake[i] = distance < 4f || _match.ZombieHealth[i] < SpawnHealth(_match.ZombieKinds[i]);
                    if (!_awake[i]) speed = 0f;
                    return _awake[i];
                case Trait.Screamer:
                    if (ready && sees && distance < 13f)
                    {
                        _ready[i] = time + 20f;
                        _stun[i] = time + 1.2f;
                        Say(3);
                        Reinforce(Enemies.Walker, 3 + Size);
                        Reinforce(Enemies.Runner, 2);
                        return false;
                    }
                    if (distance < 8f) to = -to;   // despues de gritar se escapa
                    return true;
                case Trait.Healer:
                    if (ready)
                    {
                        _ready[i] = time + 1.5f;
                        for (int k = 0; k < Slots; k++)
                        {
                            int other = _match.ZombieKinds[k];
                            if (k == i || other == 0 || (_match.ZombieSpots[k] - at).sqrMagnitude > 36f) continue;
                            _match.ZombieHealth.Set(k, Mathf.Min(SpawnHealth(other), _match.ZombieHealth[k] + 15));
                        }
                    }
                    if (distance < 6f) to = -to;
                    return true;
                case Trait.Brood:
                    if (ready && distance < 16f)
                    {
                        _ready[i] = time + 7f;
                        for (int n = -1; n <= 1; n += 2) _births.Add(new Vector4(at.x + n * 1.2f, 0f, at.z, Enemies.Crawler));
                        if (e.Boss) Say(3);
                    }
                    return true;
                case Trait.Blink:
                    if (ready && distance > 5f)
                    {
                        _ready[i] = time + 5f;
                        Vector3 spot = target.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 2.5f;
                        spot.y = 0f;
                        if (!Physics.CheckSphere(spot + Vector3.up * 1.4f, 0.7f, ~0, QueryTriggerInteraction.Ignore)) { _match.ZombieSpots.Set(i, spot); _stun[i] = time + 0.5f; return false; }
                    }
                    return true;
                default: return true;
            }
        }

        /// <summary>Embestida o salto: en linea recta hasta chocar.</summary>
        private void Rush(int i, Enemy e, Vector3 at, float step)
        {
            _rush[i] -= step;
            Vector3 way = _charge[i].normalized;
            if (Wall(at, way, 0.6f)) { _rush[i] = 0f; _stun[i] = _match.Elapsed + 1.5f; return; }
            at += _charge[i] * step;
            _match.ZombieSpots.Set(i, at);
            NetworkPlayer p = Nearest(at, out float distance);
            if (p == null || distance > e.Radius + 0.9f) return;
            _rush[i] = 0f;
            if (e.Trait == Trait.Pounce) { Grab(i, p); return; }
            Hurt(p, _chapter != null ? e.Damage / 2 : e.Damage, way);
            Vector3 pushed = p.transform.position + way * 4f;
            if (MapDirector.Instance != null) pushed = MapDirector.Instance.Inside(pushed);
            if (p.Health.IsAlive && !Physics.CheckSphere(pushed + Vector3.up * 1.2f, 0.5f, ~0, QueryTriggerInteraction.Ignore)) p.Movement.Place(pushed);
            _stun[i] = _match.Elapsed + 1.2f;
        }

        /// <summary>Golpe cuerpo a cuerpo: dana y aparta lo que hay en el arco y libera al companero agarrado.</summary>
        public void Strike(NetworkPlayer p, MeleeWeapon weapon)
        {
            bool bruiser = Survivor.Has(p, Card.Bruiser);
            Vector3 forward = p.transform.forward;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == 0 || _victim[i] == p) continue;
                Vector3 away = Flat(_match.ZombieSpots[i] - p.transform.position);
                bool holdingFriend = _victim[i] != null && Flat(_victim[i].transform.position - p.transform.position).magnitude < weapon.Range;
                if (!holdingFriend && !MeleeWeapons.Within(p.transform.position, forward, _match.ZombieSpots[i], weapon, Enemies.All[kind].Radius)) continue;
                if (holdingFriend) Release(i, 2f);
                if (!Enemies.All[kind].Boss && kind != Enemies.Nest)
                {
                    if (!Wall(_match.ZombieSpots[i], away.normalized, weapon.Knock)) _match.ZombieSpots.Set(i, _match.ZombieSpots[i] + away.normalized * weapon.Knock);
                    _rush[i] = 0f;
                    _stun[i] = _match.Elapsed + (p.Melee == 0 ? 1f : 0.5f);
                }
                int blow = bruiser ? weapon.Damage * 2 : weapon.Damage;
                if (Survivor.Has(p, Card.Slugger)) blow = blow * 8 / 5;
                blow = Mathf.RoundToInt(blow * p.Power);
                Damage(i, blow, p.Seat, false);
            }
        }

        /// <summary>Agarrado y solo: apretar empujar varias veces tambien zafa.</summary>
        public void Struggle(NetworkPlayer p)
        {
            if (p.HeldBy < 0) return;   // lo tiene otro jugador: hay que golpearlo
            int i = p.HeldBy - 1;
            if (i < 0 || i >= Slots || _victim[i] != p) { p.HeldBy = 0; return; }
            p.Escape++;
        }

        /// <summary>Disparar (o tocar) mientras un perro muerde tambien cuenta como sacudon.</summary>
        public void Mash(NetworkPlayer p)
        {
            int i = p.HeldBy - 1;
            if (i >= 0 && i < Slots && _victim[i] == p) p.Escape++;
        }

        // ---------------------------------------------------------------- dano

        private void Damage(int index, int amount, int attackerSeat, bool aimed)
        {
            int kind = _match.ZombieKinds[index];
            if (kind == 0) return;
            Enemy e = Enemies.All[kind];
            NetworkPlayer shooter = PlayerRegistry.BySeat(attackerSeat);
            if (shooter != null && Survivor.Has(shooter, Card.Hunter)) amount = amount * 5 / 4;
            // Con escudo: de frente casi no le entra; hay que rodearlo.
            if (aimed && e.Trait == Trait.Armored && shooter != null && Vector3.Dot(_heading[index], Flat(shooter.transform.position - _match.ZombieSpots[index]).normalized) > 0.3f)
                amount = Mathf.Max(1, amount / 4);

            int health = _match.ZombieHealth[index] - amount;
            _match.ZombieHealth.Set(index, Mathf.Max(0, health));
            if (_victim[index] != null)
            {
                _hurtWhileHolding[index] += amount;
                if (health > 0 && _hurtWhileHolding[index] >= 50) Release(index, 1.5f);
            }
            if (health > 0) return;

            Vector3 at = _match.ZombieSpots[index];
            Release(index, 0f);
            if (kind == Enemies.Brute) _kills++;
            _match.ZombieKinds.Set(index, 0);
            if (shooter != null)
            {
                shooter.ScoreKill();
                shooter.Coins += (e.Boss ? 100 : 2 + e.Health / 25) * (Survivor.Has(shooter, Card.Banker) ? 3 : 2) / 2;
                if (Survivor.Has(shooter, Card.Leech)) shooter.Health.Heal(3);
                if (Survivor.Has(shooter, Card.Sprinter)) shooter.Movement.Boost(1.5f);
            }

            switch (e.Trait)
            {
                case Trait.Bloat:
                    var all = PlayerRegistry.All;
                    for (int i = 0; i < all.Count; i++)
                        if (all[i] != null && all[i].Health.IsAlive && Flat(all[i].transform.position - at).magnitude < 4.5f) all[i].Blind(4f);
                    for (int n = 0; n < 3; n++) _births.Add(new Vector4(at.x + n - 1, 0f, at.z + (n % 2), Enemies.Walker));
                    AddPool(PoolKind.Acid, at, 2f);
                    break;
                case Trait.Bomber: AddPool(PoolKind.Warning, at, 0.8f, -1, _chapter != null ? 16 : 30); break;
                case Trait.Burn: AddPool(PoolKind.Fire, at, 6f); break;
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
            self.Harm(position, radius, damage * 2, attackerSeat);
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
