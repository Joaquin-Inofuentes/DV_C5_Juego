using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum Item { None, Medkit, Pills, Adrenaline, Defib }
    public enum Throwable { None, Fire, Lure, Frag }
    public enum Card { Tough, Hunter, Swift, Medic, Scavenger, Leech, Bruiser, Thick, Escape, Sprinter }

    /// <summary>
    /// Lo que un sobreviviente sabe hacer ademas de disparar: curarse y curar, tirar cosas, empujar, marcar y
    /// elegir cartas. Todo lo decide el host.
    /// </summary>
    public static class Survivor
    {
        public const float Reach = 3f, ShoveRange = 2.8f;
        public const int MaxDowns = 3, TraumaPerDown = 15, Cards = 10;

        private static readonly string[] CardText =
        {
            "TOUGH: +25 max health", "HUNTER: +25% damage", "SWIFT: +12% speed", "MEDIC: heal and revive faster",
            "SCAVENGER: a throwable every round", "LEECH: kills heal you", "BRUISER: shove hits and kills",
            "THICK SKIN: -25% damage taken", "ESCAPE ARTIST: break free alone", "ADRENALINE JUNKIE: fast after a kill"
        };
        private static readonly string[] ItemText = { "", "MEDKIT", "PILLS", "ADRENALINE", "DEFIB" };
        private static readonly string[] ThrowText = { "", "FIRE BOTTLE", "PIPE LURE", "FRAG" };

        public static string Name(Card card) => CardText[(int)card];
        public static string Name(Item item) => ItemText[(int)item];
        public static string Name(Throwable thing) => ThrowText[(int)thing];

        public static bool Has(NetworkPlayer p, Card card) => (p.CardBits & (1 << (int)card)) != 0;

        public static int MaxHealth(NetworkPlayer p, int basic)
        {
            if (!Core.MatchSetup.Zombies) return basic;
            return basic + (Core.MatchSetup.Active == Core.Mode.Versus ? Versus.Bonus : 0) + (Has(p, Card.Tough) ? 25 : 0) - TraumaPerDown * Mathf.Min(p.Downs, MaxDowns);
        }

        /// <summary>Las tres cartas que le tocan a un puesto en una ronda: iguales en el host y en su pantalla.</summary>
        public static void Offer(int round, int seat, int[] three)
        {
            var random = new System.Random(round * 397 + seat * 31 + 5);
            for (int i = 0; i < 3; i++)
            {
                int card;
                do card = random.Next(Cards);
                while ((i > 0 && card == three[0]) || (i > 1 && card == three[1]));
                three[i] = card;
            }
        }

        private static readonly int[] Three = new int[3];

        public static void Pick(MatchNetworkController match, NetworkPlayer p, int option)
        {
            if (p.PickedRound >= match.CardRound) return;
            Offer(match.CardRound, p.Seat, Three);
            p.PickedRound = match.CardRound;
            p.CardBits |= 1 << Three[option];
            if (Three[option] == (int)Card.Tough && p.Health.IsAlive) p.Health.Heal(25);
        }

        public static void Give(NetworkPlayer p, Item item) => p.Carried = (int)item;
        public static void Give(NetworkPlayer p, Throwable thing) => p.Thrown = (int)thing;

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
            float bonus = Has(p, Card.Medic) ? 1.4f : 1f;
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

        public static void Throw(Zombies horde, NetworkPlayer p, Vector3 aim)
        {
            var thing = (Throwable)p.Thrown;
            if (thing == Throwable.None || horde == null) return;
            Vector3 way = aim - p.transform.position;
            way.y = 0f;
            way = way.sqrMagnitude > 0.01f ? way.normalized : p.transform.forward;
            Vector3 at = p.transform.position + way * 7.5f;
            at.y = 0f;
            if (MapDirector.Instance != null) at = MapDirector.Instance.Inside(at);
            p.Thrown = 0;
            switch (thing)
            {
                case Throwable.Fire: horde.AddPool(PoolKind.Flames, at, 7f, p.Seat); break;
                case Throwable.Lure: horde.AddPool(PoolKind.Lure, at, 6f, p.Seat); break;
                default: horde.AddPool(PoolKind.Frag, at, 0.6f, p.Seat); break;
            }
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
