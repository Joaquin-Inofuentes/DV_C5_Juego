using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;

namespace Redes.Modes
{
    /// <summary>Los puestos del mapa de guerra (solo anfitrion): quien los pisa solo los va tomando y cada uno da oro.</summary>
    public class ControlPoints
    {
        private const float PerSecond = 14f, Radius = 3.5f, Full = 100f;
        private readonly MatchNetworkController _match;
        private readonly float[] _capture = new float[War.Points];

        public ControlPoints(MatchNetworkController match) => _match = match;

        public void Tick(float dt)
        {
            for (int p = 0; p < War.Points; p++)
            {
                Vector3 spot = War.At(War.PointSpots[p].x, War.PointSpots[p].y);
                int blue = Around(spot, PlayerTeam.Blue), red = Around(spot, PlayerTeam.Red);
                if (blue > 0 && red == 0) _capture[p] = Mathf.Min(Full, _capture[p] + PerSecond * dt);
                else if (red > 0 && blue == 0) _capture[p] = Mathf.Max(-Full, _capture[p] - PerSecond * dt);
                _match.PointHold.Set(p, Mathf.RoundToInt(_capture[p]));
            }
        }

        public static int Held(MatchNetworkController match, PlayerTeam team)
        {
            int n = 0;
            for (int p = 0; p < War.Points; p++) if (match.PointHold[p] == (team == PlayerTeam.Blue ? Full : -Full)) n++;
            return n;
        }

        private int Around(Vector3 spot, PlayerTeam team)
        {
            int n = 0;
            for (int i = 0; i < War.Slots; i++)
            {
                int kind = _match.UnitKinds[i];
                if (kind != 0 && War.SideOf(kind) == team && Near(_match.UnitSpots[i], spot)) n++;
            }
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Team == team && all[i].Health.IsAlive && Near(all[i].transform.position, spot)) n++;
            return n;
        }

        private static bool Near(Vector3 at, Vector3 spot)
        {
            Vector3 to = at - spot;
            to.y = 0f;
            return to.magnitude < Radius;
        }
    }
}
