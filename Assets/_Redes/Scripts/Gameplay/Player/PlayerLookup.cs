using Fusion;
using UnityEngine;

namespace Redes.Player
{
    /// <summary>Resolves the NetworkObject that belongs to a PlayerRef.</summary>
    public static class PlayerLookup
    {
        /// <summary>
        /// Runner.GetPlayerObject is only populated when the spawner registers it, so fall back
        /// to scanning the spawned NetworkPlayers by InputAuthority.
        /// </summary>
        public static NetworkObject Find(NetworkRunner runner, PlayerRef player)
        {
            if (runner == null) return null;

            var playerObject = runner.GetPlayerObject(player);
            if (playerObject != null) return playerObject;

            foreach (var networkPlayer in UnityEngine.Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
            {
                if (networkPlayer.Object != null && networkPlayer.Object.InputAuthority == player)
                    return networkPlayer.Object;
            }
            return null;
        }
    }
}
