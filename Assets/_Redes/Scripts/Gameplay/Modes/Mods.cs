using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public enum Mod { Extended, Quick, Hollow, Pierce, Rapid }

    /// <summary>Accesorios del arma: se compran en el refugio, valen para cualquier arma y duran la partida.</summary>
    public static class Mods
    {
        private static readonly string[] Names = { "CARGADOR AMPLIADO", "RECARGA RÁPIDA", "PUNTA HUECA", "PERFORANTE", "GATILLO RÁPIDO" };
        private static readonly string[] Short = { "CARG.", "RECARGA", "HUECA", "PERFORA", "RÁPIDO" };
        public static readonly int[] Prices = { 50, 40, 70, 60, 70 };

        public static string Name(Mod mod) => Names[(int)mod];
        public static bool Has(NetworkPlayer p, Mod mod) => p != null && p.Object != null && p.Object.IsValid && (p.ModBits & (1 << (int)mod)) != 0;

        public static string List(NetworkPlayer p)
        {
            string text = "";
            for (int i = 0; i < Names.Length; i++)
                if (Has(p, (Mod)i)) text += (text.Length > 0 ? " · " : "") + Short[i];
            return text;
        }
    }
}
