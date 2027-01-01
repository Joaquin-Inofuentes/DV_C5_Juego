using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum Good { Medkit, Turret, Mine }

    /// <summary>La tienda de los momentos de calma: tres cosas y nada mas. Las monedas salen de matar.</summary>
    public static class Shop
    {
        public const int Goods = 3, StartCoins = 60, MaxOfEach = 3;

        public static int Price(Good good) => good == Good.Medkit ? 30 : good == Good.Turret ? 70 : 40;

        public static bool Full(NetworkPlayer p, Good good) =>
            good == Good.Medkit ? p.Carried == (int)Item.Medkit : good == Good.Turret ? p.Turrets >= MaxOfEach : p.Mines >= MaxOfEach;

        /// <summary>Host: compra si alcanza y tiene lugar. Devuelve si se concreto.</summary>
        public static bool Buy(NetworkPlayer p, Good good)
        {
            if (Full(p, good) || p.Coins < Price(good)) return false;
            p.Coins -= Price(good);
            if (good == Good.Medkit) Survivor.Give(p, Item.Medkit);
            else if (good == Good.Turret) p.Turrets++;
            else p.Mines++;
            return true;
        }
    }
}
