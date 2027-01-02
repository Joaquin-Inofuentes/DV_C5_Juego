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
    /// <summary>Lo que queda en el piso: acido, fuego, avisos, trampas, minas y torretas.</summary>
    public class HazardPools
    {
        private readonly Zombies _o;

        public HazardPools(Zombies owner) => _o = owner;

        private readonly float[] _poolEnd = new float[Zombies.Pools], _poolNext = new float[Zombies.Pools];

        private readonly int[] _poolSeat = new int[Zombies.Pools], _poolDamage = new int[Zombies.Pools];

        // ---------------------------------------------------------------- suelo

        public void AddPool(PoolKind kind, Vector3 at, float seconds, int seat = -1, int damage = 0)
        {
            // Un hueco libre; si no hay, el charco que antes se apaga (nunca una trampa puesta por un soldado).
            int slot = -1;
            for (int i = 0; i < Zombies.Pools; i++)
            {
                if (_o._match.PoolKinds[i] == 0) { slot = i; break; }
                if (!Placed((PoolKind)_o._match.PoolKinds[i]) && (slot < 0 || _poolEnd[i] < _poolEnd[slot])) slot = i;
            }
            if (slot < 0) slot = 0;
            _poolEnd[slot] = _o._match.Elapsed + seconds;
            _poolNext[slot] = 0f;
            _poolSeat[slot] = seat;
            _poolDamage[slot] = damage;
            _o._match.PoolSpots.Set(slot, Zombies.Flat(at));
            _o._match.PoolKinds.Set(slot, (int)kind);
        }

        internal void TickPools(float time)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < Zombies.Pools; i++)
            {
                var kind = (PoolKind)_o._match.PoolKinds[i];
                if (kind == PoolKind.None) continue;
                Vector3 at = _o._match.PoolSpots[i];
                if (Placed(kind)) { TickTrap(i, kind, at, time); continue; }
                float radius = Zombies.PoolRadius(kind);
                bool over = time >= _poolEnd[i], beat = time >= _poolNext[i];
                if (beat) _poolNext[i] = time + 0.6f;

                if (kind == PoolKind.Flames && beat) Harm(at, radius, 14, _poolSeat[i]);
                if (over && kind == PoolKind.Lure) Harm(at, 4f, 150, _poolSeat[i]);
                if (over && kind == PoolKind.Frag) Harm(at, radius, 130, _poolSeat[i]);
                if (over && (kind == PoolKind.Lure || kind == PoolKind.Frag)) { _o._match.BlastSpot = at; _o._match.BlastCount++; }
                if (over && (kind == PoolKind.Ink || kind == PoolKind.Stun)) Splash(kind, at);

                for (int k = 0; k < all.Count; k++)
                {
                    NetworkPlayer p = all[k];
                    if (p == null || p.Infected > 0 || !p.Health.IsAlive) continue;
                    if (Zombies.Flat(p.transform.position - at).magnitude > radius) continue;
                    if (kind == PoolKind.Web) p.Slow(0.3f);
                    else if ((kind == PoolKind.Acid || kind == PoolKind.Fire) && beat) Hurt(p, 4, Vector3.up);
                    else if (kind == PoolKind.Warning && over) Hurt(p, _poolDamage[i], Zombies.Flat(p.transform.position - at).normalized);
                }
                if (over) _o._match.PoolKinds.Set(i, 0);
            }
        }

        internal void Hurt(NetworkPlayer p, int damage, Vector3 direction)
        {
            if (damage <= 0) return;
            if (MatchSetup.Active == Mode.Versus) damage = Mathf.Max(1, Mathf.RoundToInt(damage * Modes.Versus.Hurt));
            p.Health.TakeHazard(damage, direction);
        }

        internal void Harm(Vector3 at, float radius, int damage, int seat)
        {
            for (int i = 0; i < Zombies.Slots; i++)
            {
                if (_o._match.ZombieKinds[i] == 0) continue;
                if (Zombies.Flat(_o._match.ZombieSpots[i] - at).magnitude <= radius + 0.5f) _o.Damage(i, damage, seat, false);
            }
        }

        public const float TurretRange = 9f, TurretSeconds = 45f, TrapSeconds = 120f;

        private const float MineRadius = 3.6f, TurretEvery = 0.4f;

        private const int BearDamage = 90, MineDamage = 260, TurretDamage = 13;

        internal static bool Placed(PoolKind kind) => kind == PoolKind.Bear || kind == PoolKind.Mine || kind == PoolKind.Turret;

        private void TickTrap(int slot, PoolKind kind, Vector3 at, float time)
        {
            int seat = _poolSeat[slot];
            if (kind == PoolKind.Turret)
            {
                if (time >= _poolNext[slot])
                {
                    int target = ClosestZombie(at, TurretRange);
                    _poolNext[slot] = time + TurretEvery;
                    if (target >= 0) { Log("torreta"); _o.Damage(target, TurretDamage, seat, false); }
                }
            }
            else
            {
                int stepped = ClosestZombie(at, Zombies.PoolRadius(kind));
                if (stepped >= 0)
                {
                    Log(kind == PoolKind.Bear ? "trampa" : "mina");
                    if (kind == PoolKind.Bear)
                    {
                        _o._stun[stepped] = _o._match.Elapsed + (Enemies.All[_o._match.ZombieKinds[stepped]].Boss ? 1f : 3.5f);
                        _o._rush[stepped] = 0f;
                        _o.Damage(stepped, BearDamage, seat, false);
                    }
                    else
                    {
                        Harm(at, MineRadius, MineDamage, seat);
                        _o._match.BlastSpot = at;
                        _o._match.BlastCount++;
                    }
                    _o._match.PoolKinds.Set(slot, 0);
                    return;
                }
            }
            if (time >= _poolEnd[slot]) _o._match.PoolKinds.Set(slot, 0);
        }

        private static void Log(string what) => RedesLog.Info(RedesLog.MATCH, "defensa " + what);

        private int ClosestZombie(Vector3 at, float reach)
        {
            int best = -1;
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _o._match.ZombieKinds[i];
                if (kind == 0) continue;
                float d = Zombies.Flat(_o._match.ZombieSpots[i] - at).magnitude - Enemies.All[kind].Radius;
                if (d < reach) { reach = d; best = i; }
            }
            return best;
        }

        /// <summary>Lo que arrojan el cegador y el paralizador: al caer moja a los que estan debajo.</summary>
        private void Splash(PoolKind kind, Vector3 at)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || p.Infected > 0 || !p.Health.IsAlive || Zombies.Flat(p.transform.position - at).magnitude > Zombies.PoolRadius(kind)) continue;
                if (kind == PoolKind.Ink) p.Blind(3f);
                else p.Stun(2f);
                Hurt(p, 3, Vector3.up);
            }
        }
    }
}
