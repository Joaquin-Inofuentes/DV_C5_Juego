using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>A quien apunta una unidad. La usan la regla (anfitrion) y el dibujo del disparo: asi coinciden.</summary>
    public static class WarSight
    {
        /// <summary>Enemigo mas cercano a la vista: una unidad (foe) o una persona (hero). Devuelve a que distancia.</summary>
        public static float Find(MatchNetworkController match, UnitType type, PlayerTeam team, Vector3 at, float sight, out int foe, out NetworkPlayer hero)
        {
            foe = -1;
            hero = null;
            float best = sight;
            for (int k = 0; k < War.Slots; k++)
            {
                int other = match.UnitKinds[k];
                if (other == 0 || War.SideOf(other) == team || War.TypeOf(other) == UnitType.Mine || WarDamage.Shielded(match, k)) continue;
                float d = War.Flat(match.UnitSpots[k] - at).magnitude - War.Radius[(int)War.TypeOf(other)];
                if (d < best) { best = d; foe = k; }
            }
            // Las torres atienden primero a las tropas y despues a las personas.
            if (foe >= 0 && type == UnitType.Tower) return best;
            var all = PlayerRegistry.All;
            for (int k = 0; k < all.Count; k++)
            {
                if (all[k] == null || all[k].Team == team || !all[k].Health.IsAlive) continue;
                // Perros y drones van por las personas antes que por la tropa.
                float d = War.Flat(all[k].transform.position - at).magnitude - 0.6f - (type == UnitType.Hound || type == UnitType.Drone ? 3f : 0f) + (War.Moba && type != UnitType.Tower ? 2f : 0f);
                if (d < best) { best = d; hero = all[k]; foe = -1; }
            }
            return best;
        }
    }
}
