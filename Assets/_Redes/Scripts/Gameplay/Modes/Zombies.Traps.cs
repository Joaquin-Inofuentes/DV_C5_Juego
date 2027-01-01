using Redes.Core;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>
    /// Lo que los soldados dejan en el piso contra la horda: trampa de oso, mina explosiva y torreta automatica.
    /// Solo lastiman a los enemigos.
    /// </summary>
    public partial class Zombies
    {
        public const float TurretRange = 9f, TurretSeconds = 45f, TrapSeconds = 120f;
        private const float MineRadius = 3.6f, TurretEvery = 0.4f;
        private const int BearDamage = 90, MineDamage = 260, TurretDamage = 13;

        private static bool Placed(PoolKind kind) => kind == PoolKind.Bear || kind == PoolKind.Mine || kind == PoolKind.Turret;

        private void TickTrap(int slot, PoolKind kind, Vector3 at, float time)
        {
            int seat = _poolSeat[slot];
            if (kind == PoolKind.Turret)
            {
                if (time >= _poolNext[slot])
                {
                    int target = ClosestZombie(at, TurretRange);
                    _poolNext[slot] = time + TurretEvery;
                    if (target >= 0) { Log("torreta"); Damage(target, TurretDamage, seat, false); }
                }
            }
            else
            {
                int stepped = ClosestZombie(at, PoolRadius(kind));
                if (stepped >= 0)
                {
                    Log(kind == PoolKind.Bear ? "trampa" : "mina");
                    if (kind == PoolKind.Bear)
                    {
                        _stun[stepped] = _match.Elapsed + (Enemies.All[_match.ZombieKinds[stepped]].Boss ? 1f : 3.5f);
                        _rush[stepped] = 0f;
                        Damage(stepped, BearDamage, seat, false);
                    }
                    else
                    {
                        Harm(at, MineRadius, MineDamage, seat);
                        _match.BlastSpot = at;
                        _match.BlastCount++;
                    }
                    _match.PoolKinds.Set(slot, 0);
                    return;
                }
            }
            if (time >= _poolEnd[slot]) _match.PoolKinds.Set(slot, 0);
        }

        private static void Log(string what) => RedesLog.Info(RedesLog.MATCH, "defensa " + what);

        private int ClosestZombie(Vector3 at, float reach)
        {
            int best = -1;
            for (int i = 0; i < Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                if (kind == 0) continue;
                float d = Flat(_match.ZombieSpots[i] - at).magnitude - Enemies.All[kind].Radius;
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
                if (p == null || p.Infected > 0 || !p.Health.IsAlive || Flat(p.transform.position - at).magnitude > PoolRadius(kind)) continue;
                if (kind == PoolKind.Ink) p.Blind(3f);
                else p.Stun(2f);
                Hurt(p, 3, Vector3.up);
            }
        }
    }
}
