using Redes.Art;
using System.Collections.Generic;
using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Maps
{
    /// <summary>Lo que el mapa dana y rompe (solo anfitrion): lava, geiseres, laseres, tren, barriles y cajas.</summary>
    public class MapDamage
    {
        private readonly MapDirector _o;

        public MapDamage(MapDirector owner) => _o = owner;

        private readonly List<int> _detonations = new List<int>();

        internal readonly List<float> _propBack = new List<float>();

        private readonly List<int> _breaks = new List<int>();

        private const float PropRespawn = 25f;

        private readonly Dictionary<NetworkPlayer, float> _immuneUntil = new Dictionary<NetworkPlayer, float>();

        // ---------------------------------------------------------------- dano (solo host)

        /// <summary>El punto mas cercano dentro de las paredes (la ciudad ya tiene las suyas).</summary>
        public Vector3 Inside(Vector3 position)
        {
            if (_o.Id == MapId.City) return position;
            position.x = Mathf.Clamp(position.x, _o._center.x - MapDefs.HalfX + 0.8f, _o._center.x + MapDefs.HalfX - 0.8f);
            position.z = Mathf.Clamp(position.z, _o._center.z - MapDefs.HalfZ + 0.8f, _o._center.z + MapDefs.HalfZ - 0.8f);
            return position;
        }

        /// <summary>Lugares donde no conviene dejar un objeto ni teletransportar a alguien.</summary>
        public bool IsHazard(Vector3 position)
        {
            Vector3 at = position - _o._center;
            var flat = new Vector2(at.x, at.z);
            if (_o._train != null && Mathf.Abs(at.z) < 3f) return true;
            for (int i = 0; i < _o._lava.Count; i++)
                if (flat.x > _o._lava[i].xMin - 1f && flat.x < _o._lava[i].xMax + 1f && flat.y > _o._lava[i].yMin - 1f && flat.y < _o._lava[i].yMax + 1f) return true;
            for (int i = 0; i < _o._geysers.Count; i++)
                if ((flat - _o._geysers[i]).sqrMagnitude < (MapDirector.GeyserRadius + 0.6f) * (MapDirector.GeyserRadius + 0.6f)) return true;
            for (int i = 0; i < _o._lasers.Count; i++)
                if ((position - _o._lasers[i].position).sqrMagnitude < 9f) return true;
            return false;
        }

        public void Detonate(int barrel)
        {
            if (barrel >= 0 && barrel < _o._barrels.Count && !_detonations.Contains(barrel)) _detonations.Add(barrel);
        }

        public void BreakProp(int prop)
        {
            if (prop >= 0 && prop < _o._props.Count && !_breaks.Contains(prop)) _breaks.Add(prop);
        }

        private void PropsTick(float time)
        {
            foreach (NetworkPlayer p in PlayerRegistry.All)   // los globos se revientan al tocarlos
            {
                if (p == null || p.Object == null || !p.Object.IsValid || !p.Health.IsAlive) continue;
                foreach (MapProp prop in _o._props)
                    if (prop.IsAlive && prop.Kind == MapProp.Sort.Balloon && (prop.transform.position - p.transform.position).sqrMagnitude < 2.2f) BreakProp(prop.Index);
            }
            long down = _o._match.PropsDown;
            foreach (int i in _breaks)
            {
                if ((down & (1L << i)) != 0) continue;
                down |= 1L << i;
                _propBack[i] = time + PropRespawn;
            }
            _breaks.Clear();
            for (int i = 0; i < _o._props.Count; i++)
                if ((down & (1L << i)) != 0 && time >= _propBack[i] && !Occupied(_o._props[i].transform.position)) down &= ~(1L << i);
            _o._match.PropsDown = down;
        }

        public void HostTick(float deltaTime)
        {
            float time = _o.Elapsed;
            PropsTick(time);

            // Barriles: explotan en el tick siguiente, asi la cadena se ve propagarse.
            if (_detonations.Count > 0)
            {
                var batch = _detonations.ToArray();
                _detonations.Clear();
                foreach (int i in batch)
                {
                    if ((_o._match.BarrelsDown & (1 << i)) != 0) continue;
                    _o._match.BarrelsDown |= 1 << i;
                    _o._barrelBack[i] = time + MapDirector.BarrelRespawn;
                    MapDirector.Blast(_o._barrels[i].transform.position, MapDirector.BarrelBlast, 45, -1);
                }
            }
            for (int i = 0; i < _o._barrels.Count; i++)
                if ((_o._match.BarrelsDown & (1 << i)) != 0 && time >= _o._barrelBack[i] && !Occupied(_o._barrels[i].transform.position))
                    _o._match.BarrelsDown &= ~(1 << i);

            TrainCrush(time);
            if (_o.Weather != null) _o.Weather.HostTick(time, deltaTime);
            if (_o.Traps != null) _o.Traps.HostTick(time, Hurt);

            foreach (NetworkPlayer p in PlayerRegistry.All)
            {
                if (p == null || p.Object == null || !p.Object.IsValid || !p.Health.IsAlive) continue;
                Vector3 at = p.transform.position - _o._center;

                if (_o._train != null)
                {
                    float x = MapDirector.TrainX(time, out _, out float direction);
                    if (!float.IsNaN(x) && Mathf.Abs(at.z) < 2f)
                    {
                        float behind = (x - at.x) * direction;   // 0 = la trompa
                        // El tren mata de una, sin inmunidad que valga.
                        if (behind > -3.5f && behind < MapDirector.TrainLength - 3f) p.Health.TakeHazard(TrainDamage, Vector3.right * direction);
                    }
                }

                foreach (Rect pool in _o._lava)
                    if (pool.Contains(new Vector2(at.x, at.z))) Hurt(p, 8, Vector3.up, 0.5f);

                for (int i = 0; i < _o._geysers.Count; i++)
                    if (MapDirector.GeyserPhase(i, time) >= MapDirector.GeyserWarning && (new Vector2(at.x, at.z) - _o._geysers[i]).sqrMagnitude < MapDirector.GeyserRadius * MapDirector.GeyserRadius)
                        Hurt(p, 30, Vector3.up, MapDirector.GeyserBurst);

                for (int i = 0; i < _o._lasers.Count; i++)
                {
                    Vector3 offset = p.transform.position - new Vector3(_o._lasers[i].position.x, p.transform.position.y, _o._lasers[i].position.z);
                    Vector3 local = Quaternion.Euler(0f, -_o.LaserAngle(i, time), 0f) * offset;
                    if (Mathf.Abs(local.x) < 0.65f && Mathf.Abs(local.z) < MapDirector.LaserLength + 0.6f) Hurt(p, 20, offset.normalized, 0.8f);
                }
            }
        }

        private const int TrainDamage = 100000;

        /// <summary>Lo demas que este en las vias (zombies, tropas, cajas, barriles) tambien se lo lleva puesto.</summary>
        private void TrainCrush(float time)
        {
            if (_o._train == null) return;
            float x = MapDirector.TrainX(time, out _, out float direction);
            if (float.IsNaN(x)) return;
            for (float back = 0f; back < MapDirector.TrainLength - 3f; back += 3f)
            {
                Vector3 car = _o._center + new Vector3(x - back * direction, 0f, 0f);
                Modes.Zombies.Blast(car, 2f, TrainDamage, -1);
                Modes.WarDamage.Crush(car, 2f, TrainDamage);
                foreach (ExplosiveBarrel barrel in _o._barrels)
                    if (barrel.IsAlive && (barrel.transform.position - car).sqrMagnitude < 4f) Detonate(barrel.Index);
                foreach (MapProp prop in _o._props)
                    if (prop.IsAlive && (prop.transform.position - car).sqrMagnitude < 5f) BreakProp(prop.Index);
            }
        }

        /// <summary>El tornado destroza lo que encuentra a su paso.</summary>
        public void Wreck(Vector3 at, float radius)
        {
            foreach (ExplosiveBarrel barrel in _o._barrels)
                if (barrel.IsAlive && (barrel.transform.position - at).sqrMagnitude < radius * radius) Detonate(barrel.Index);
            foreach (MapProp prop in _o._props)
                if (prop.IsAlive && (prop.transform.position - at).sqrMagnitude < radius * radius) BreakProp(prop.Index);
        }

        private bool Hurt(NetworkPlayer p, int damage, Vector3 direction, float immunity)
        {
            if (_immuneUntil.TryGetValue(p, out float until) && Time.time < until) return false;
            _immuneUntil[p] = Time.time + immunity;
            p.Health.TakeHazard(damage, direction);
            return true;
        }

        private static bool Occupied(Vector3 position)
        {
            foreach (NetworkPlayer p in PlayerRegistry.All)
                if (p != null && (p.transform.position - position).sqrMagnitude < 4f) return true;
            return false;
        }
    }
}
