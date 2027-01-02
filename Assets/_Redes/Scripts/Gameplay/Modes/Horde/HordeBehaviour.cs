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
    /// <summary>Como se mueve y que habilidad usa cada infectado (solo anfitrion).</summary>
    public class HordeBehaviour
    {
        private readonly Zombies _o;

        public HordeBehaviour(Zombies owner) => _o = owner;

        // ---------------------------------------------------------------- conductas

        private static readonly float[] Turns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f };

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        internal static bool Wall(Vector3 at, Vector3 way, float length = 1.4f)
        {
            int count = Physics.SphereCastNonAlloc(at + Vector3.up * 1.4f, 0.5f, way, Hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponentInParent<NetworkPlayer>() == null && Hits[i].collider.GetComponent<ZombieTarget>() == null) return true;
            return false;
        }

        internal int Blow(Enemy e)
        {
            float raw = _o._chapter == null ? e.Damage : Mathf.Max(1, e.Health >= 220 ? e.Damage / 3 : e.Damage / 2);
            if (raw <= 0f) return 0;
            float hit = raw * DifficultyDirector.EnemyDamage;
            int whole = Mathf.FloorToInt(hit);
            return Mathf.Max(1, whole + (Random.value < hit - whole ? 1 : 0));   // al azar: la media sigue la curva
        }

        private bool Lured(out Vector3 spot)
        {
            for (int i = 0; i < Zombies.Pools; i++)
                if (_o._match.PoolKinds[i] == (int)PoolKind.Lure) { spot = _o._match.PoolSpots[i]; return true; }
            spot = default;
            return false;
        }

        internal void Move(float time)
        {
            float step = _o._match.Runner.DeltaTime;
            bool lured = Lured(out Vector3 lure);
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _o._match.ZombieKinds[i];
                if (kind == 0 || kind == Enemies.Nest) continue;
                Enemy e = Enemies.All[kind];
                Vector3 at = _o._match.ZombieSpots[i];
                if (_o._victim[i] != null && !_o._victim[i].IsSpawned) _o._victim[i] = null;   // se fue de la partida
                if (_o._victim[i] != null) { _o.Grabs.Holding(i, e, time, at); continue; }
                if (time < _o._stun[i]) continue;
                if (_o.Entrance.Chewing(e, at, step)) continue;

                if (_o._rush[i] > 0f) { Rush(i, e, at, step); continue; }

                NetworkPlayer target = Zombies.Nearest(at, out float distance);
                if (target == null) continue;
                Vector3 goal = target.transform.position;
                if (lured && !e.Boss)
                {
                    goal = lure;
                    distance = Zombies.Flat(lure - at).magnitude;
                    target = null;
                }
                Vector3 to = Zombies.Flat(goal - at);
                float speed = e.Speed * (_o.Rule == Rule.Frenzy ? 1.2f : 1f) * DifficultyDirector.EnemySpeed;
                if (e.Boss && _o._match.ZombieHealth[i] < _o.SpawnHealth(kind) / 3) speed *= 1.6f;
                if (Rallied(i, at)) speed *= 1.35f;

                if (target != null && !Ability(i, e, time, at, target, distance, ref speed, ref to)) continue;

                if (distance < e.Radius + 1.1f && target != null)
                {
                    if (e.Trait == Trait.Ride || e.Trait == Trait.Swallow) { if (time >= _o._ready[i]) _o.Grabs.Grab(i, target); }
                    else if (e.Trait == Trait.Bloat) { _o.Damage(i, 100000, -1, false); continue; }
                    else if (e.Trait == Trait.Bomber)
                    {
                        _o.Floor.AddPool(PoolKind.Warning, at, 0.7f, -1, _o._chapter != null ? 16 : 30);
                        _o._match.ZombieKinds.Set(i, 0);
                        continue;
                    }
                    if (time >= _o._nextHit[i])
                    {
                        _o._nextHit[i] = time + 1f;
                        _o.Floor.Hurt(target, Blow(e), to.normalized);
                    }
                    continue;
                }

                if (speed <= 0f || to.sqrMagnitude < 0.25f) continue;
                if (time >= _o._nextTurn[i] || time + 1f < _o._nextTurn[i])
                {
                    _o._nextTurn[i] = time + 0.3f;
                    Vector3 wish = to.normalized;
                    _o._heading[i] = wish;
                    foreach (float turn in Turns)
                    {
                        Vector3 way = Quaternion.Euler(0f, i % 2 == 0 ? turn : -turn, 0f) * wish;
                        if (Wall(at, way)) continue;
                        _o._heading[i] = way;
                        break;
                    }
                }

                Vector3 push = Vector3.zero;
                for (int k = 0; k < Zombies.Slots; k++)
                {
                    if (k == i || _o._match.ZombieKinds[k] == 0) continue;
                    Vector3 away = at - _o._match.ZombieSpots[k];
                    float gap = e.Radius + Enemies.All[_o._match.ZombieKinds[k]].Radius - away.magnitude;
                    if (gap > 0f) push += away.normalized * gap;
                }
                _o._match.ZombieSpots.Set(i, at + (_o._heading[i] * speed + push * 3f) * step);
            }
        }

        private bool Rallied(int self, Vector3 at)
        {
            for (int k = 0; k < Zombies.Slots; k++)
                if (k != self && _o._match.ZombieKinds[k] != 0 && Enemies.All[_o._match.ZombieKinds[k]].Trait == Trait.Rally && (_o._match.ZombieSpots[k] - at).sqrMagnitude < 36f) return true;
            return false;
        }

        /// <summary>La habilidad propia de cada uno. Devuelve false si en este tick no sigue caminando.</summary>
        private bool Ability(int i, Enemy e, float time, Vector3 at, NetworkPlayer target, float distance, ref float speed, ref Vector3 to)
        {
            bool ready = time >= _o._ready[i];
            bool sees = distance > 0.5f && !Wall(at, Zombies.Flat(target.transform.position - at).normalized, Mathf.Max(0.1f, distance - 1.5f));
            switch (e.Trait)
            {
                case Trait.Pounce:
                    if (ready && sees && distance > 3f && distance < 9f) { _o._rush[i] = distance / 14f + 0.15f; _o._charge[i] = to.normalized * 14f; _o._ready[i] = time + 6f; return false; }
                    if (ready && distance < e.Radius + 1.2f) _o.Grabs.Grab(i, target);
                    return true;
                case Trait.Charge:
                    if (ready && sees && distance > 3f && distance < 13f)
                    {
                        _o._stun[i] = time + 0.7f;   // toma envion: es el momento de correrse
                        _o._rush[i] = 1.1f;
                        _o._charge[i] = to.normalized * 13f;
                        _o._ready[i] = time + 7f;
                        _o.Floor.AddPool(PoolKind.Warning, at + to.normalized * Mathf.Min(distance, 7f), 0.7f);
                        return false;
                    }
                    return true;
                case Trait.Tongue:
                    if (ready && sees && distance > 3f && distance < 10f && target.HeldBy == 0) { _o.Grabs.Grab(i, target); return false; }
                    if (distance < 7f) speed = 0f;
                    return true;
                case Trait.Lasso:
                    if (ready && sees && distance > 3f && distance < 10f && target.HeldBy == 0) { _o.Grabs.Grab(i, target); return false; }
                    if (distance < 8f) speed = 0f;
                    return true;
                case Trait.Bite:
                    if (ready && distance < e.Radius + 1.2f) _o.Grabs.Grab(i, target);
                    return true;
                case Trait.Ink:
                case Trait.Shock:
                    if (ready && sees && distance < 11f)
                    {
                        _o._ready[i] = time + 7f;
                        _o.Floor.AddPool(e.Trait == Trait.Ink ? PoolKind.Ink : PoolKind.Stun, target.transform.position, 0.9f);   // avisa antes de caer
                    }
                    if (distance < 7f) speed = 0f;
                    return true;
                case Trait.Spit:
                case Trait.Web:
                    if (ready && sees && distance < 12f)
                    {
                        _o._ready[i] = time + (e.Trait == Trait.Spit ? 6f : 5f);
                        _o.Floor.AddPool(e.Trait == Trait.Spit ? PoolKind.Acid : PoolKind.Web, target.transform.position, 5f);
                    }
                    if (distance < 7f) speed = 0f;
                    return true;
                case Trait.Tank:
                    if (ready && distance > 4f && distance < 18f)
                    {
                        _o._ready[i] = time + (e.Boss ? 3.5f : 6f);
                        _o.Floor.AddPool(PoolKind.Warning, target.transform.position, 1.2f, -1, Blow(e) + 6);
                        if (e.Boss) _o.Floor.AddPool(PoolKind.Fire, at, 4f);
                    }
                    return true;
                case Trait.Slam:
                    if (ready && distance < 3.2f)
                    {
                        _o._ready[i] = time + 3.5f;
                        _o._stun[i] = time + 1f;
                        _o.Floor.AddPool(PoolKind.Warning, at, 0.9f, -1, Blow(e) + 4);
                        return false;
                    }
                    return true;
                case Trait.Sleeper:
                    if (!_o._awake[i]) _o._awake[i] = distance < 4f || _o._match.ZombieHealth[i] < _o.SpawnHealth(_o._match.ZombieKinds[i]);
                    if (!_o._awake[i]) speed = 0f;
                    return _o._awake[i];
                case Trait.Screamer:
                    if (ready && sees && distance < 13f)
                    {
                        _o._ready[i] = time + 20f;
                        _o._stun[i] = time + 1.2f;
                        _o.Say(3);
                        _o.Reinforce(Enemies.Walker, 3 + _o.Size);
                        _o.Reinforce(Enemies.Runner, 2);
                        return false;
                    }
                    if (distance < 8f) to = -to;   // despues de gritar se escapa
                    return true;
                case Trait.Healer:
                    if (ready)
                    {
                        _o._ready[i] = time + 1.5f;
                        for (int k = 0; k < Zombies.Slots; k++)
                        {
                            int other = _o._match.ZombieKinds[k];
                            if (k == i || other == 0 || (_o._match.ZombieSpots[k] - at).sqrMagnitude > 36f) continue;
                            _o._match.ZombieHealth.Set(k, Mathf.Min(_o.SpawnHealth(other), _o._match.ZombieHealth[k] + 15));
                        }
                    }
                    if (distance < 6f) to = -to;
                    return true;
                case Trait.Brood:
                    if (ready && distance < 16f)
                    {
                        _o._ready[i] = time + 7f;
                        for (int n = -1; n <= 1; n += 2) _o._births.Add(new Vector4(at.x + n * 1.2f, 0f, at.z, Enemies.Crawler));
                        if (e.Boss) _o.Say(3);
                    }
                    return true;
                case Trait.Blink:
                    if (ready && distance > 5f)
                    {
                        _o._ready[i] = time + 5f;
                        Vector3 spot = target.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 2.5f;
                        spot.y = 0f;
                        if (!Physics.CheckSphere(spot + Vector3.up * 1.4f, 0.7f, ~0, QueryTriggerInteraction.Ignore)) { _o._match.ZombieSpots.Set(i, spot); _o._stun[i] = time + 0.5f; return false; }
                    }
                    return true;
                default: return true;
            }
        }

        /// <summary>Embestida o salto: en linea recta hasta chocar.</summary>
        private void Rush(int i, Enemy e, Vector3 at, float step)
        {
            _o._rush[i] -= step;
            Vector3 way = _o._charge[i].normalized;
            if (Wall(at, way, 0.6f)) { _o._rush[i] = 0f; _o._stun[i] = _o._match.Elapsed + 1.5f; return; }
            at += _o._charge[i] * step;
            _o._match.ZombieSpots.Set(i, at);
            NetworkPlayer p = Zombies.Nearest(at, out float distance);
            if (p == null || distance > e.Radius + 0.9f) return;
            _o._rush[i] = 0f;
            if (e.Trait == Trait.Pounce) { _o.Grabs.Grab(i, p); return; }
            _o.Floor.Hurt(p, _o._chapter != null ? e.Damage / 2 : e.Damage, way);
            Vector3 pushed = p.transform.position + way * 4f;
            if (MapDirector.Instance != null) pushed = MapDirector.Instance.Damage.Inside(pushed);
            if (p.Health.IsAlive && !Physics.CheckSphere(pushed + Vector3.up * 1.2f, 0.5f, ~0, QueryTriggerInteraction.Ignore)) p.Movement.Place(pushed);
            _o._stun[i] = _o._match.Elapsed + 1.2f;
        }
    }
}
