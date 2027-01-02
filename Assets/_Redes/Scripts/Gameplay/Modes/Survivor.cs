using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum Item { None, Medkit, Pills, Adrenaline, Defib }
    /// <summary>
    /// Lo que un sobreviviente sabe hacer ademas de disparar: curarse y curar, poner trampas, empujar y marcar. Todo lo decide el host.
    /// </summary>
    public static class Survivor
    {
        public const float Reach = 3f, ShoveRange = 2.8f;
        public const int MaxDowns = 3, TraumaPerDown = 15;

        private static readonly string[] ItemText = { "", "BOTIQUÍN", "PASTILLAS", "ADRENALINA", "REVIVIR" };
        public static string Name(Item item) => ItemText[(int)item];

        public static int MaxHealth(NetworkPlayer p, int basic)
        {
            if (!Core.MatchSetup.Zombies) return basic;
            return basic + (Core.MatchSetup.Active == Core.Mode.Versus ? Versus.Bonus : 0) - TraumaPerDown * Mathf.Min(p.Downs, MaxDowns);
        }

        public static void Give(NetworkPlayer p, Item item) => p.Carried = (int)item;

        private static NetworkPlayer NearestAlly(NetworkPlayer self, bool down, float range)
        {
            NetworkPlayer best = null;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || p == self || p.Health.IsAlive == down) continue;
                float d = Vector3.Distance(p.transform.position, self.transform.position);
                if (d > range) continue;
                if (!down && p.Health.CurrentHealth >= MaxHealth(p, Core.GameConstants.DEFAULT_MAX_HEALTH)) continue;
                range = d;
                best = p;
            }
            return best;
        }

        /// <summary>El botiquin cura primero al companero lastimado que este al lado: por eso conviene ir juntos.</summary>
        public static void Use(NetworkPlayer p)
        {
            const float bonus = 1f;
            switch ((Item)p.Carried)
            {
                case Item.Medkit:
                    NetworkPlayer target = NearestAlly(p, false, Reach) ?? p;
                    if (target.Downs > 0) target.Downs--;
                    target.Health.Heal(Mathf.RoundToInt(60 * bonus));
                    break;
                case Item.Pills:
                    p.Health.Heal(Mathf.RoundToInt(30 * bonus));
                    p.Movement.Boost(4f);
                    break;
                case Item.Adrenaline:
                    p.Movement.Boost(8f);
                    p.Shooting.Boost(8f);
                    break;
                case Item.Defib:
                    NetworkPlayer fallen = NearestAlly(p, true, Reach * 2f);
                    if (fallen == null) return;   // no se gasta si no hay a quien
                    fallen.Health.Revive(0.6f);
                    break;
                default: return;
            }
            p.Carried = 0;
        }

        /// <summary>Deja en el piso lo que lleva: primero las minas, despues las trampas de oso.</summary>
        public static void PlaceTrap(Zombies horde, NetworkPlayer p)
        {
            if (horde == null || (p.Mines <= 0 && p.Traps <= 0)) return;
            bool mine = p.Mines > 0;
            if (mine) p.Mines--;
            else p.Traps--;
            horde.Floor.AddPool(mine ? PoolKind.Mine : PoolKind.Bear, Ahead(p), HazardPools.TrapSeconds, p.Seat);
        }

        public static void PlaceTurret(Zombies horde, NetworkPlayer p)
        {
            if (horde == null || p.Turrets <= 0) return;
            p.Turrets--;
            horde.Floor.AddPool(PoolKind.Turret, Ahead(p), HazardPools.TurretSeconds, p.Seat);
        }

        private static Vector3 Ahead(NetworkPlayer p)
        {
            Vector3 at = p.transform.position + p.transform.forward * 1.2f;
            at.y = 0f;
            return MapDirector.Instance != null ? MapDirector.Instance.Damage.Inside(at) : at;
        }

        public static void Ping(MatchNetworkController match, Vector3 aim)
        {
            Vector3 best = aim;
            float near = 36f;
            for (int i = 0; i < Zombies.Slots; i++)
            {
                if (match.ZombieKinds[i] == 0) continue;
                float d = (match.ZombieSpots[i] - aim).sqrMagnitude;
                if (d < near) { near = d; best = match.ZombieSpots[i]; }
            }
            best.y = 0f;
            match.PingSpot = best;
            match.PingCount++;
        }
    }
}
