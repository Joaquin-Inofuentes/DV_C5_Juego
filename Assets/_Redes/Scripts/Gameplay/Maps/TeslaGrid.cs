using System.Collections.Generic;
using Redes.Core;
using Redes.Photon;
using UnityEngine;

namespace Redes.Maps
{
    /// <summary>Las torres electricas: al recibir un golpe (anfitrion) descargan rayos, y en todos los equipos se ven igual.</summary>
    public class TeslaGrid
    {
        private const int Towers = 4, Arcs = 3, Damage = 22;
        private const float Cooldown = 1.1f, ArcRadius = 1.6f, Top = 3.65f;
        private readonly Dictionary<MapProp, float> _zapped = new Dictionary<MapProp, float>();
        private readonly int[] _seen = new int[Towers];
        private readonly MatchNetworkController _match;
        private readonly IEnumerable<MapProp> _props;

        public TeslaGrid(MatchNetworkController match, IEnumerable<MapProp> props)
        {
            _match = match;
            _props = props;
        }

        private int Number(MapProp tower)
        {
            int n = 0;
            foreach (MapProp prop in _props)
            {
                if (prop == tower) return n;
                if (prop.Kind == MapProp.Sort.Tower) n++;
            }
            return -1;
        }

        /// <summary>Hacia donde salta el rayo numero i de la descarga: igual en todos los equipos.</summary>
        private static Vector3 End(MapProp tower, int count, int i)
        {
            var random = new System.Random(tower.Index * 131 + count * 17 + i);
            float angle = (float)random.NextDouble() * Mathf.PI * 2f, far = 3f + (float)random.NextDouble() * 4f;
            return tower.transform.position + new Vector3(Mathf.Cos(angle) * far, 0f, Mathf.Sin(angle) * far);
        }

        public void Zap(MapProp tower)
        {
            int n = Number(tower);
            if (_match == null || !_match.Object.HasStateAuthority || n < 0 || n >= Towers) return;
            if (_zapped.TryGetValue(tower, out float until) && Time.time < until) return;
            _zapped[tower] = Time.time + Cooldown;
            int count = _match.Zaps[n] + 1;
            _match.Zaps.Set(n, count);
            for (int i = 0; i < Arcs; i++) MapDirector.Blast(End(tower, count, i), ArcRadius, Damage, -1);
        }

        public void Show()
        {
            int n = 0;
            foreach (MapProp prop in _props)
            {
                if (prop.Kind != MapProp.Sort.Tower || n >= Towers) continue;
                int count = _match.Zaps[n];
                if (count != _seen[n])
                {
                    _seen[n] = count;
                    Vector3 top = prop.transform.position + Vector3.up * Top;
                    for (int i = 0; i < Arcs; i++)
                    {
                        Vector3 end = End(prop, count, i);
                        Bolts.Draw(top, end, 0.3f, 0.3f);
                        GameBus.Emit(new FxRequested(FxKind.Sparks, end + Vector3.up * 0.3f, new Color(0.7f, 0.9f, 1f), count: 18));
                        GameBus.Emit(new FxRequested(FxKind.Ring, end, new Color(0.6f, 0.85f, 1f, 0.8f), 3f, 0.3f));
                    }
                    Redes.Art.LightRig.Flash(prop.transform.position, 9f, new Color(0.7f, 1f, 1.5f), 0.25f);
                }
                n++;
            }
        }
    }
}
