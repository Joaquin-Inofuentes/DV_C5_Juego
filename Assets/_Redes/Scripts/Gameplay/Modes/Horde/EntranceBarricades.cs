using System.Collections.Generic;
using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>Las tablas de las entradas: clavarlas y como las rompen.</summary>
    public class EntranceBarricades
    {
        private readonly Zombies _o;

        public EntranceBarricades(Zombies owner) => _o = owner;

        private const float BoardSeconds = 4f, Chew = 11f;

        private readonly float[] _planks = new float[Entrances.Doors];

        private Vector3[] _doors;

        internal void ClearDoors()
        {
            _doors = null;
            for (int i = 0; i < Entrances.Doors; i++) { _planks[i] = 0f; _o._match.Planks.Set(i, 0); }
        }

        internal void Barricades()
        {
            if (_doors == null) _doors = Entrances.Of(MapDefs.Active);
            var all = PlayerRegistry.All;
            for (int d = 0; d < _doors.Length && d < Entrances.Doors; d++)
            {
                Vector3 boards = Entrances.Boards(_doors[d], out _);
                for (int i = 0; i < all.Count; i++)
                {
                    var p = all[i];
                    if (p == null || p.Infected > 0 || !p.Health.IsAlive || Zombies.Flat(p.transform.position - boards).magnitude > 2.8f) continue;
                    _planks[d] = Mathf.Min(100f, _planks[d] + 100f / BoardSeconds * _o._match.Runner.DeltaTime);
                    break;
                }
                int shown = Mathf.CeilToInt(_planks[d]);
                if (_o._match.Planks[d] != shown) _o._match.Planks.Set(d, shown);
            }
        }

        /// <summary>Si esta detras de una puerta tapada, no avanza: la va rompiendo.</summary>
        internal bool Chewing(Enemy e, Vector3 at, float step)
        {
            if (_doors == null) return false;
            for (int d = 0; d < _doors.Length && d < Entrances.Doors; d++)
            {
                if (_planks[d] <= 0f) continue;
                Vector3 boards = Entrances.Boards(_doors[d], out Vector3 inward), off = Zombies.Flat(at - boards);
                float ahead = Vector3.Dot(off, inward);
                if (ahead > 0.3f || ahead < -3f || (off - inward * ahead).magnitude > 2.2f) continue;
                _planks[d] = Mathf.Max(0f, _planks[d] - Chew * (e.Boss ? 4f : 1f) * step);
                return true;
            }
            return false;
        }
    }
}
