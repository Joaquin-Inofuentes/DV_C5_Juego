using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum Good { Medkit, Adrenaline, Melee, Frag, FireBottle, Armor, Gun, Defib, Lure, Hunter, Extended, Quick, Hollow, Pierce, Rapid }

    /// <summary>La tienda del refugio. Las monedas salen de matar y de sobrevivir cada ronda.</summary>
    public static class Shop
    {
        public const int PageSize = 3, StartCoins = 60;
        private const int Count = 15;
        public static int Pages => (Count + PageSize - 1) / PageSize;

        public static Good At(int page, int option) => (Good)((page % Pages * PageSize + option) % Count);

        public static int Price(Good good, NetworkPlayer p)
        {
            if (good >= Good.Extended) return Mods.Has(p, (Mod)(good - Good.Extended)) ? -1 : Mods.Prices[good - Good.Extended];
            switch (good)
            {
                case Good.Medkit: return 30;
                case Good.Adrenaline: return 20;
                case Good.Melee: return p.Melee + 1 < MeleeWeapons.All.Length ? MeleeWeapons.All[p.Melee + 1].Price : -1;
                case Good.Frag: return 25;
                case Good.FireBottle: return 25;
                case Good.Armor: return Survivor.Has(p, Card.Tough) ? -1 : 80;
                case Good.Gun: return 45;
                case Good.Defib: return 50;
                case Good.Lure: return 20;
                default: return Survivor.Has(p, Card.Hunter) ? -1 : 100;
            }
        }

        public static string Name(Good good, NetworkPlayer p)
        {
            if (good >= Good.Extended) return Mods.Name((Mod)(good - Good.Extended));
            switch (good)
            {
                case Good.Medkit: return "BOTIQUÍN";
                case Good.Adrenaline: return "ADRENALINA";
                case Good.Melee: return p.Melee + 1 < MeleeWeapons.All.Length ? MeleeWeapons.All[p.Melee + 1].Name : "MEJOR FILO";
                case Good.Frag: return "GRANADA";
                case Good.FireBottle: return "BOTELLA FUEGO";
                case Good.Armor: return "BLINDAJE +25";
                case Good.Gun: return "ARMA PESADA";
                case Good.Defib: return "DESFIBRILAR";
                case Good.Lure: return "CEBO SONORO";
                default: return "DAÑO +25%";
            }
        }

        /// <summary>Host: compra si alcanza. Devuelve si se concreto.</summary>
        public static bool Buy(NetworkPlayer p, Good good)
        {
            int price = Price(good, p);
            if (price < 0 || p.Coins < price) return false;
            p.Coins -= price;
            if (good >= Good.Extended) { p.ModBits |= 1 << (good - Good.Extended); return true; }
            switch (good)
            {
                case Good.Medkit: Survivor.Give(p, Item.Medkit); break;
                case Good.Adrenaline: Survivor.Give(p, Item.Adrenaline); break;
                case Good.Melee: p.Melee++; break;
                case Good.Frag: Survivor.Give(p, Throwable.Frag); break;
                case Good.FireBottle: Survivor.Give(p, Throwable.Fire); break;
                case Good.Armor: p.CardBits |= 1 << (int)Card.Tough; p.Health.Heal(25); break;
                case Good.Gun: p.Shooting.Equip(Random.Range(1, 6)); break;
                case Good.Defib: Survivor.Give(p, Item.Defib); break;
                case Good.Lure: Survivor.Give(p, Throwable.Lure); break;
                default: p.CardBits |= 1 << (int)Card.Hunter; break;
            }
            return true;
        }
    }
}
