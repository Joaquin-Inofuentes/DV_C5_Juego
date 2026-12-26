using System.Collections.Generic;

namespace Redes.Player
{
    /// <summary>Jugadores vivos en la sesion. Evita recorrer la escena entera en cada frame.</summary>
    public static class PlayerRegistry
    {
        private static readonly List<NetworkPlayer> Players = new List<NetworkPlayer>(8);

        public static IReadOnlyList<NetworkPlayer> All => Players;

        public static NetworkPlayer Local
        {
            get
            {
                for (int i = 0; i < Players.Count; i++)
                    if (Players[i] != null && Players[i].Object != null && Players[i].Object.IsValid && Players[i].Object.HasInputAuthority) return Players[i];
                return null;
            }
        }

        public static NetworkPlayer BySeat(int seat)
        {
            for (int i = 0; i < Players.Count; i++)
                if (Players[i] != null && Players[i].Object != null && Players[i].Object.IsValid && Players[i].Seat == seat) return Players[i];
            return null;
        }

        public static void Add(NetworkPlayer player) { if (!Players.Contains(player)) Players.Add(player); }
        public static void Remove(NetworkPlayer player) => Players.Remove(player);
    }
}
