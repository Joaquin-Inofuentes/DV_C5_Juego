using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum ZombieKind { None, Walker, Runner, Brute, Boss, Nest }

    /// <summary>
    /// La horda (solo host). No son objetos de red: viajan como arreglos en el arbitro, asi 24 cuestan poco.
    /// Supervivencia: oleadas sin fin. Campana: limpiar el patio, aguantar en el deposito y matar al jefe.
    /// </summary>
    public class Zombies
    {
        public const int Slots = 24;
        public static readonly int[] Health = { 0, 50, 32, 220, 1400, 200 };
        public static readonly float[] Radius = { 0f, 0.6f, 0.55f, 0.9f, 1.5f, 1.3f };
        private static readonly float[] Speed = { 0f, 2.3f, 4.1f, 1.8f, 2.1f, 0f };
        private static readonly int[] Damage = { 0, 4, 4, 10, 14, 0 };
        private const float SpawnEvery = 0.9f, BreakSeconds = 4f, SampleSeconds = 4.5f;

        private static Zombies _instance;

        private readonly MatchNetworkController _match;
        private readonly float[] _nextHit = new float[Slots], _nextTurn = new float[Slots];
        private readonly Vector3[] _heading = new Vector3[Slots];
        private float _nextSpawn, _breakUntil;
        private int _queue, _bosses;
        private bool _started;
        private Chapter _chapter;
        private readonly System.Collections.Generic.Queue<ZombieKind> _extra = new System.Collections.Generic.Queue<ZombieKind>();
        private readonly float[] _taking = new float[3];
        private int _beat, _total, _kills, _round;
        private float _progress, _nextReport, _nextMedic;

        public Zombies(MatchNetworkController match)
        {
            _match = match;
            _instance = this;
        }

        private int Size => MatchSetup.Size;
        // La campana dura el triple: menos zombis a la vez, mas espaciados y que pegan menos, o nadie llega al final.
        private int Cap => _chapter != null ? Mathf.Min(Slots, _chapter.Goal == Goal.Hunt || _chapter.Goal == Goal.Boss ? 2 + 2 * Size : 4 + 2 * Size) : Mathf.Min(Slots, 6 + 4 * Size);
        private int Count(int zombies) => Mathf.RoundToInt(zombies * (0.55f + 0.2f * Size));

        /// <summary>Vida con la que aparece: el jefe y los nidos crecen con la cantidad de soldados.</summary>
        public static int MaxHealth(ZombieKind kind, int size) =>
            kind == ZombieKind.Boss ? Health[(int)kind] * (2 + size) / 3 : kind == ZombieKind.Nest ? Health[(int)kind] + 40 * size : Health[(int)kind];

        /// <summary>Vida maxima del jefe.</summary>
        private int BossHealth => MaxHealth(ZombieKind.Boss, Size) * (_chapter != null ? 3 : 2) / 2;

        public void HostTick()
        {
            if (!_started) Begin();
            float time = _match.Elapsed;
            int alive = 0, nests = 0;
            for (int i = 0; i < Slots; i++)
            {
                if (_match.ZombieKinds[i] == (int)ZombieKind.Nest) nests++;
                else if (_match.ZombieKinds[i] != 0) alive++;
            }

            // Goteo sin fin en los objetivos que no son "matar a todos".
            if (_chapter != null && (_chapter.Goal == Goal.Hold || _chapter.Goal == Goal.Hunt)) _queue = Mathf.Max(_queue, 1);
            if (_chapter != null && (_chapter.Goal == Goal.Nests || _chapter.Goal == Goal.Samples) && alive < 2 + Size) _queue = Mathf.Max(_queue, 1);

            if ((_queue > 0 || _bosses > 0 || _extra.Count > 0) && alive < Cap && alive + nests < Slots && time >= _nextSpawn && Spawn())
            {
                _nextSpawn = time + (_extra.Count > 0 ? 0.6f : _chapter != null ? SpawnEvery * 1.6f : SpawnEvery);
                alive++;
            }

            if (_chapter == null)
            {
                if (_queue <= 0 && _bosses <= 0 && alive == 0)
                {
                    if (_breakUntil <= 0f) _breakUntil = time + BreakSeconds;
                    else if (time >= _breakUntil) NextWave();
                }
                _match.ZombiesLeft = Mathf.Max(0, _queue) + _bosses + alive;
            }
            else Mission(time, alive, nests);

            if (_match.Phase == MatchPhase.Playing) Move(time);
        }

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
                        if (_match.ZombieKinds[i] == (int)ZombieKind.Nest) _match.MissionSpots.Set(n++, _match.ZombieSpots[i]);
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
                    int health = -1;
                    for (int i = 0; i < Slots; i++)
                        if (_match.ZombieKinds[i] == (int)ZombieKind.Boss) health = _match.ZombieHealth[i];
                    bool spawned = _bosses == 0;
                    progress = !spawned ? 0f : health < 0 ? 1f : 1f - (float)health / BossHealth;
                    _match.MissionDone = Mathf.RoundToInt((1f - progress) * 100f);
                    won = spawned && health < 0;
                    break;
            }

            _progress = Mathf.Max(_progress, progress);
            if (time >= _nextMedic)
            {
                _nextMedic = time + 2f;
                var squad = PlayerRegistry.All;
                for (int i = 0; i < squad.Count; i++)
                    if (squad[i] != null && squad[i].Health.IsAlive) squad[i].Health.Heal(3);
            }
            if (time >= _nextReport)
            {
                _nextReport = time + 30f;
                Core.RedesLog.Warn(Core.RedesLog.MATCH, $"[BAL] level {_match.Level + 1} t={time:0}s progress={_progress:0.00}");
            }
            if (won) { _match.Finish(PlayerTeam.Blue, -1, false); return; }

            if (_beat < _chapter.Beats.Length && _progress >= _chapter.Beats[_beat].At)
            {
                Beat beat = _chapter.Beats[_beat++];
                _match.Beat = _beat;
                HealSquad(20);
                float scale = 0.5f + 0.15f * Size;
                Reinforce(ZombieKind.Walker, Mathf.RoundToInt(beat.Walkers * scale));
                Reinforce(ZombieKind.Runner, Mathf.RoundToInt(beat.Runners * scale));
                Reinforce(ZombieKind.Brute, beat.Brutes);
            }
        }

        private void Reinforce(ZombieKind kind, int count)
        {
            for (int i = 0; i < count; i++) _extra.Enqueue(kind);
            _total += count;
        }

        /// <summary>Muestras: un soldado parado encima las va extrayendo.</summary>
        private void Collect()
        {
            var all = PlayerRegistry.All;
            for (int s = 0; s < 3; s++)
            {
                Vector3 spot = _match.MissionSpots[s];
                if (spot == Vector3.zero) continue;
                bool standing = false;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] == null || !all[i].Health.IsAlive) continue;
                    Vector3 to = all[i].transform.position - spot;
                    to.y = 0f;
                    standing |= to.magnitude < 2f;
                }
                _taking[s] = standing ? _taking[s] + _match.Runner.DeltaTime : Mathf.Max(0f, _taking[s] - _match.Runner.DeltaTime);
                if (_taking[s] < SampleSeconds * 2.5f) continue;   // en campana extraer lleva mas
                _match.MissionSpots.Set(s, Vector3.zero);
                _match.MissionDone++;
            }
        }

        private bool BossEnraged(int index) => _match.ZombieHealth[index] < BossHealth / 3;

        private void Begin()
        {
            _started = true;
            _chapter = MatchSetup.Active == Mode.Campaign ? Campaign.At(_match.Level) : null;
            for (int i = 0; i < Slots; i++) _match.ZombieKinds.Set(i, 0);
            for (int i = 0; i < 3; i++) _match.MissionSpots.Set(i, Vector3.zero);
            _match.Wave = 0;
            _match.MissionDone = 0;
            _match.Beat = 0;
            _round = 0;
            if (_chapter == null) { NextWave(); return; }

            switch (_chapter.Goal)
            {
                case Goal.Purge: _queue = Count(_chapter.Target); _total = _queue; break;
                case Goal.Boss: _queue = Count(16); _total = _queue; _bosses = 1; break;
                case Goal.Hunt: Reinforce(ZombieKind.Brute, 1); break;
                case Goal.Nests:
                case Goal.Samples: PlaceTargets(); break;
            }
        }

        /// <summary>Tres nidos o tres muestras; cada ronda rota las posiciones.</summary>
        private void PlaceTargets()
        {
            Vector3 center = MapDefs.Center(MapDefs.Active);
            Vector3[] places = { new Vector3(-13f, 0f, 8f), new Vector3(13f, 0f, 9f), new Vector3(2f, 0f, -11f) };
            float side = _round % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = _round == 2 ? places[i] * 0.6f : new Vector3(places[i].x * side, 0f, places[i].z * side);
                Vector3 at = Free(center + offset);
                if (_chapter.Goal == Goal.Samples) { _taking[i] = 0f; _match.MissionSpots.Set(i, at); continue; }
                int slot = i;
                for (int k = Slots - 1; k >= 0; k--) if (_match.ZombieKinds[k] == 0) slot = k;
                _match.ZombieSpots.Set(slot, at);
                _match.ZombieHealth.Set(slot, MaxHealth(ZombieKind.Nest, Size));
                _match.ZombieKinds.Set(slot, (int)ZombieKind.Nest);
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
            _queue = Count(4 + 3 * _match.Wave);
            _bosses = _match.Wave % 5 == 0 ? 1 : 0;
            // Entre oleadas vuelven los caidos y el resto recupera algo de vida.
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                if (!all[i].Health.IsAlive) _match.Revive(all[i]);
                else all[i].Health.Heal(25);
            }
        }

        private ZombieKind Roll()
        {
            int tier = _chapter == null ? _match.Wave : _match.Level == 0 ? 1 : _match.Level < 3 ? 2 : 3;
            float r = Random.value;
            if (tier >= 3 && r < 0.1f) return ZombieKind.Brute;
            if (tier >= 2 && r < 0.35f) return ZombieKind.Runner;
            return ZombieKind.Walker;
        }

        private bool Spawn()
        {
            int slot = -1;
            for (int i = 0; i < Slots && slot < 0; i++) if (_match.ZombieKinds[i] == 0) slot = i;
            if (slot < 0 || !TryEntrance(out Vector3 at)) return false;
            ZombieKind kind;
            if (_extra.Count > 0) kind = _extra.Dequeue();
            else if (_bosses > 0 && (_queue <= 6 || _chapter != null)) { _bosses--; kind = ZombieKind.Boss; }
            else if (_queue > 0) { _queue--; kind = Roll(); }
            else return false;
            // Cazando brutos: cada tanto entra otro mientras falten.
            if (_chapter != null && _chapter.Goal == Goal.Hunt && kind != ZombieKind.Brute && Random.value < 0.12f && !Has(ZombieKind.Brute)) kind = ZombieKind.Brute;
            _match.ZombieSpots.Set(slot, at);
            _match.ZombieHealth.Set(slot, kind == ZombieKind.Boss ? BossHealth : MaxHealth(kind, Size));
            _match.ZombieKinds.Set(slot, (int)kind);
            return true;
        }

        private bool Has(ZombieKind kind)
        {
            for (int i = 0; i < Slots; i++) if (_match.ZombieKinds[i] == (int)kind) return true;
            return false;
        }

        /// <summary>Entran por los bordes, lejos de los soldados.</summary>
        private bool TryEntrance(out Vector3 spot)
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
                if (all[i] == null || !all[i].Health.IsAlive) continue;
                Vector3 to = all[i].transform.position - from;
                to.y = 0f;
                if (to.magnitude < distance) { distance = to.magnitude; best = all[i]; }
            }
            return best;
        }

        private static readonly float[] Turns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f };
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private static bool Wall(Vector3 at, Vector3 way)
        {
            int count = Physics.SphereCastNonAlloc(at + Vector3.up * 1.4f, 0.5f, way, Hits, 1.4f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponentInParent<NetworkPlayer>() == null && Hits[i].collider.GetComponent<ZombieTarget>() == null) return true;
            return false;
        }

        private void Move(float time)
        {
            float step = _match.Runner.DeltaTime;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == 0 || kind == (int)ZombieKind.Nest) continue;
                Vector3 at = _match.ZombieSpots[i];
                NetworkPlayer target = Nearest(at, out float distance);
                if (target == null) continue;
                Vector3 to = target.transform.position - at;
                to.y = 0f;

                if (distance < Radius[kind] + 1.1f)
                {
                    if (time >= _nextHit[i])
                    {
                        _nextHit[i] = time + 1f;
                        target.Health.TakeHazard(_chapter != null ? Mathf.Max(1, kind >= (int)ZombieKind.Brute ? Damage[kind] / 3 : Damage[kind] / 2) : Damage[kind], to.normalized);
                    }
                    continue;
                }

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
                    float gap = Radius[kind] + Radius[_match.ZombieKinds[k]] - away.magnitude;
                    if (gap > 0f) push += away.normalized * gap;
                }
                _match.ZombieSpots.Set(i, at + (_heading[i] * Speed[kind] * (kind == (int)ZombieKind.Boss && BossEnraged(i) ? 1.6f : 1f) + push * 3f) * step);
            }
        }

        public static void Hit(int index, int amount, int attackerSeat)
        {
            var self = _instance;
            if (self == null || !self._match.Object.HasStateAuthority || self._match.ZombieKinds[index] == 0) return;
            int health = self._match.ZombieHealth[index] - amount;
            self._match.ZombieHealth.Set(index, Mathf.Max(0, health));
            if (health > 0) return;
            if (self._match.ZombieKinds[index] == (int)ZombieKind.Brute) self._kills++;
            self._match.ZombieKinds.Set(index, 0);
            NetworkPlayer shooter = PlayerRegistry.BySeat(attackerSeat);
            if (shooter != null) shooter.Kills++;
        }

        /// <summary>Cohetes y barriles tambien se llevan zombies.</summary>
        public static void Blast(Vector3 position, float radius, int damage, int attackerSeat)
        {
            var self = _instance;
            if (self == null || !MatchSetup.Zombies || self._match == null) return;
            for (int i = 0; i < Slots; i++)
            {
                if (self._match.ZombieKinds[i] == 0) continue;
                Vector3 away = self._match.ZombieSpots[i] - position;
                away.y = 0f;
                if (away.magnitude <= radius + 0.5f) Hit(i, damage * 2, attackerSeat);
            }
        }
    }

    public class ZombieTarget : MonoBehaviour, IDamageable
    {
        public int Index;
        public bool IsAlive => gameObject.activeSelf;
        public void TakeDamage(int amount, int attackerSeat) => Zombies.Hit(Index, amount, attackerSeat);
    }
}
