using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>Como avanzan, esquivan y eligen blanco las tropas.</summary>
    public class WarMarch
    {
        private readonly War _o;

        public WarMarch(War owner) => _o = owner;

        private static readonly float[] Turns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f };

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private static bool Wall(Vector3 at, Vector3 way)
        {
            int count = Physics.SphereCastNonAlloc(at + Vector3.up * 1.2f, 0.45f, way, Hits, 1.2f, ~(1 << 13), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponentInParent<NetworkPlayer>() == null && Hits[i].collider.GetComponent<UnitTarget>() == null) return true;
            return false;
        }

        /// <summary>A donde marcha una unidad que no tiene enemigos cerca.</summary>
        private Vector3 March(int i, Vector3 at, PlayerTeam team)
        {
            Vector3 enemy = War.CorePlace(War.Other(team));
            if (War.Moba)
            {
                // Por su carril hasta pasar la torre enemiga y despues contra la base.
                float ahead = (at.x - MapDefs.Center(MapDefs.Active).x) * -War.Sign(team) / MapDefs.ScaleX;
                return ahead < 11f ? War.At(-War.Sign(team) * 12f, _o._lane[i] * War.LaneZ) : enemy;
            }
            // Siempre se ataca. Solo en el capitulo de tomar los tres puntos las tropas van a por ellos.
            // En RTS primero cruzan el medio por su camino (arriba, centro o abajo).
            if (_o._story == null && (at.x - MapDefs.Center(MapDefs.Active).x) * -War.Sign(team) < -2f) return War.At(0f, _o._lane[i] * War.LaneZ * 1.4f);
            if (_o._story == null || _o._story.Goal != StoryGoal.Capture) return _o.Count(War.Other(team), UnitType.Tower) > 0 ? War.At(-War.Sign(team) * 14f, 0f) : enemy;
            // Capturar: al punto que todavia no es propio; si son todos propios, a cuidar la base.
            Vector3 best = War.At(War.Sign(team) * 12f, 0f);
            float near = float.MaxValue;
            for (int p = 0; p < War.Points; p++)
            {
                if (_o._match.PointHold[p] == (team == PlayerTeam.Blue ? 100 : -100)) continue;
                Vector3 spot = War.At(War.PointSpots[p].x, War.PointSpots[p].y);
                float d = War.Flat(spot - at).sqrMagnitude;
                if (d < near) { near = d; best = spot; }
            }
            return best;
        }

        internal void Units()
        {
            float step = _o._match.Runner.DeltaTime;
            var all = PlayerRegistry.All;
            for (int i = 0; i < War.Slots; i++)
            {
                int kind = _o._match.UnitKinds[i];
                UnitType type = War.TypeOf(kind);
                if (kind == 0 || type == UnitType.Core) continue;
                PlayerTeam team = War.SideOf(kind);
                Vector3 at = _o._match.UnitSpots[i];
                if (_o.Time_ < _o.Specials._stun[i]) continue;

                // Unidad enemiga mas cercana; las torres atienden primero a las tropas y despues a las personas.
                int foe = -1;
                NetworkPlayer hero = null;
                float sight = type == UnitType.Tower ? War.Reach[(int)type] : Mathf.Max(_o._guard[i] ? 10f : 6f, War.Reach[(int)type]);
                if (type == UnitType.General) sight = 16f;
                float best = sight;
                for (int k = 0; k < War.Slots; k++)
                {
                    int other = _o._match.UnitKinds[k];
                    if (other == 0 || War.SideOf(other) == team || War.TypeOf(other) == UnitType.Mine || WarDamage.Shielded(_o._match, k)) continue;
                    float d = War.Flat(_o._match.UnitSpots[k] - at).magnitude - War.Radius[(int)War.TypeOf(other)];
                    if (d < best) { best = d; foe = k; }
                }
                if (foe < 0 || type != UnitType.Tower)
                    for (int k = 0; k < all.Count; k++)
                    {
                        if (all[k] == null || all[k].Team == team || !all[k].Health.IsAlive) continue;
                        // Perros y drones van por las personas antes que por la tropa.
                        float d = War.Flat(all[k].transform.position - at).magnitude - 0.6f - (type == UnitType.Hound || type == UnitType.Drone ? 3f : 0f) + (War.Moba && type != UnitType.Tower ? 2f : 0f);
                        if (d < best) { best = d; hero = all[k]; foe = -1; }
                    }

                bool found = foe >= 0 || hero != null;
                Vector3? enemy = hero != null ? hero.transform.position : foe >= 0 ? _o._match.UnitSpots[foe] : (Vector3?)null;
                float distance = enemy != null ? War.Flat(enemy.Value - at).magnitude : float.MaxValue;
                if (enemy != null) Face(i, enemy.Value - at);

                if (type == UnitType.Mine)
                {
                    if (enemy != null && distance < 1.7f && _o.Time_ >= _o.Specials._special[i])
                    {
                        _o._match.UnitKinds.Set(i, 0);
                        _o.Specials.Explode(team, at, 2.5f, War.Damage[(int)type], false);
                    }
                    continue;
                }
                bool rallied = _o.Specials.Rallied(i, team);
                float power = (rallied ? 1.5f : 1f) * (_o._story != null && team == PlayerTeam.Red ? 1.15f : 1f);
                _o.Specials.Special(i, type, team, at, enemy, distance);
                if (_o._match.UnitKinds[i] != kind || _o.Time_ < _o.Specials._busy[i]) continue;   // apuntando, cargando o saltando: quieto
                if (type == UnitType.Medic) _o.Specials.Heal(i, team, at);

                float range = War.Reach[(int)type] + (type == UnitType.Tower ? 0f : War.Radius[(int)type]);
                bool inRange = found && type != UnitType.Medic && distance - (hero != null ? 0.6f : War.Radius[(int)War.TypeOf(_o._match.UnitKinds[foe])]) <= range;
                if (inRange)
                {
                    _o.Specials.Attack_(i, type, team, at, foe, hero, best, power);
                    // El drone no se planta: sigue girando alrededor de su presa; el ingeniero retrocede.
                    if (type != UnitType.Drone && !(type == UnitType.Engineer && distance < 3.5f)) continue;
                }
                if (type == UnitType.Tower || War.Speed[(int)type] <= 0f) continue;

                Vector3 goal;
                if (type == UnitType.Drone && enemy != null)
                {
                    float angle = _o.Time_ * 1.4f + i;
                    goal = enemy.Value + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3.8f;
                }
                else if (type == UnitType.Engineer && enemy != null && distance < 3.5f) goal = at + (at - enemy.Value);
                else if (enemy != null && type != UnitType.Medic) goal = enemy.Value;
                else if (_o._guard[i]) goal = _o._home[i];
                else goal = March(i, at, team);
                Vector3 to = War.Flat(goal - at);
                // Quieta (ya llego) igual se separa de las demas.
                bool idle = to.magnitude < 0.5f;
                Vector3 wish = idle ? Vector3.zero : to.normalized, way = wish;
                foreach (float turn in Turns)
                {
                    if (idle || type == UnitType.Drone) break;
                    Vector3 candidate = Quaternion.Euler(0f, i % 2 == 0 ? turn : -turn, 0f) * wish;
                    if (Wall(at, candidate)) continue;
                    way = candidate;
                    break;
                }
                Vector3 push = Vector3.zero;
                for (int k = 0; k < War.Slots; k++)
                {
                    if (k == i || _o._match.UnitKinds[k] == 0 || War.TypeOf(_o._match.UnitKinds[k]) == UnitType.Mine) continue;
                    Vector3 away = War.Flat(at - _o._match.UnitSpots[k]);
                    float gap = War.Radius[(int)type] + War.Radius[(int)War.TypeOf(_o._match.UnitKinds[k])] - away.magnitude;
                    if (gap > 0f) push += away.normalized * gap;
                }
                if (enemy == null && !idle) Face(i, way);
                _o._match.UnitSpots.Set(i, at + (way * War.Speed[(int)type] * (rallied ? 1.5f : 1f) + push * 3f) * step);
            }
        }

        private void Face(int i, Vector3 way)
        {
            if (War.Flat(way).sqrMagnitude < 0.01f) return;
            _o._match.UnitFace.Set(i, Mathf.RoundToInt(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg));
        }
    }
}
