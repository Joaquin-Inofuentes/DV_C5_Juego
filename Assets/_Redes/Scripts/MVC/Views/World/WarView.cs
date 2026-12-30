using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Dibuja las tropas, torres, bases y puntos de MOBA y RTS desde el estado del arbitro.</summary>
    public partial class WarView : MonoBehaviour
    {
        private static readonly Color Blue = new Color(0.25f, 0.55f, 1f), Red = new Color(1f, 0.25f, 0.2f), Neutral = new Color(0.75f, 0.75f, 0.75f);

        private MatchNetworkController _match;
        private readonly Transform[] _units = new Transform[War.Slots], _bars = new Transform[War.Slots];
        private readonly int[] _kinds = new int[War.Slots], _health = new int[War.Slots];
        private readonly Renderer[] _points = new Renderer[War.Points];
        private readonly Transform[] _fills = new Transform[War.Points];
        private readonly float[] _nextShot = new float[War.Slots];

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid || !MatchSetup.War) return;
            for (int i = 0; i < War.Slots; i++) Unit(i);
            if (MatchSetup.Active == Mode.Rts) Points();
            Effects();
            Radio();
        }

        private void Points()
        {
            Vector3 center = MapDefs.Center(MapDefs.Active);
            for (int p = 0; p < War.Points; p++)
            {
                int hold = _match.PointHold[p];
                // Aro claro que se ilumina al ser de alguien, y relleno que crece con la captura.
                Color team = hold > 0 ? Blue : Red;
                if (_points[p] == null)
                {
                    var disc = new MeshKit().Cylinder(Vector3.zero, 3.5f, 0.05f, Neutral, 24).Build("Point " + p, transform, MeshKit.Glow(Neutral * 0.6f));
                    disc.transform.position = center + new Vector3(War.PointSpots[p].x, 0f, War.PointSpots[p].y);
                    _points[p] = disc.GetComponent<Renderer>();
                    var fill = new MeshKit().Cylinder(Vector3.zero, 3.1f, 0.08f, Neutral, 24).Build("Fill " + p, transform, MeshKit.Glow(Red * 0.3f));
                    fill.transform.position = disc.transform.position;
                    _fills[p] = fill.transform;
                }
                var rim = MeshKit.Glow(Mathf.Abs(hold) == 100 ? team * 0.9f : Neutral * 0.6f);
                if (_points[p].sharedMaterial != rim) _points[p].sharedMaterial = rim;
                float part = Mathf.Abs(hold) / 100f;
                _fills[p].localScale = new Vector3(part, 1f, part);
                var paint = MeshKit.Glow(team * 0.55f);
                var renderer = _fills[p].GetComponent<Renderer>();
                if (renderer.sharedMaterial != paint) renderer.sharedMaterial = paint;
            }
        }

        private static GameObject Model(int kind)
        {
            Color team = War.SideOf(kind) == PlayerTeam.Blue ? Blue : Red, dark = Color.Lerp(team, Color.black, War.IsStructure(War.TypeOf(kind)) ? 0.55f : 0.3f), steel = new Color(0.55f, 0.57f, 0.62f);
            var kit = new MeshKit();
            switch (War.TypeOf(kind))
            {
                case UnitType.Soldier:
                    // Subdito de cuerpo a cuerpo: cabezon, con casco del equipo, ojos, escudo y espada.
                    for (int x = -1; x <= 1; x += 2)
                        kit.Box(new Vector3(x * 0.18f, 0.24f, 0f), new Vector3(0.24f, 0.4f, 0.28f), dark)
                            .Box(new Vector3(x * 0.18f, 0.08f, 0.08f), new Vector3(0.3f, 0.16f, 0.46f), new Color(0.2f, 0.18f, 0.3f));
                    kit.Ball(new Vector3(0f, 0.68f, 0f), new Vector3(0.42f, 0.36f, 0.34f), Redes.Art.Pastel.Nearest(team));
                    kit.Ball(new Vector3(0f, 1.24f, 0f), new Vector3(0.38f, 0.36f, 0.36f), Redes.Art.Pastel.Peach);
                    kit.Ball(new Vector3(0f, 1.44f, -0.02f), new Vector3(0.45f, 0.3f, 0.43f), Redes.Art.Pastel.Nearest(team));
                    for (int x = -1; x <= 1; x += 2)
                    {
                        kit.Ball(new Vector3(x * 0.14f, 1.22f, 0.34f), new Vector3(0.1f, 0.12f, 0.06f), Redes.Art.Pastel.Snow);
                        kit.Ball(new Vector3(x * 0.13f, 1.21f, 0.39f), new Vector3(0.05f, 0.07f, 0.04f), Redes.Art.Pastel.Ink);
                        kit.Tube(new Vector3(x * 0.3f, 1.55f, 0f), new Vector3(x * 0.55f, 1.85f, 0f), 0.09f, 0.01f, Redes.Art.Pastel.Cream, 6);
                    }
                    kit.Box(new Vector3(-0.52f, 0.72f, 0.2f), new Vector3(0.12f, 0.66f, 0.56f), dark)
                        .Box(new Vector3(-0.6f, 0.72f, 0.2f), new Vector3(0.05f, 0.24f, 0.24f), Color.white)
                        .Box(new Vector3(0.52f, 0.72f, 0.45f), new Vector3(0.1f, 0.1f, 0.9f), new Color(0.85f, 0.88f, 0.95f))
                        .Box(new Vector3(0.52f, 0.72f, 0.05f), new Vector3(0.32f, 0.1f, 0.1f), new Color(0.95f, 0.75f, 0.2f));
                    break;
                case UnitType.Tank:
                    kit.Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.7f, 0.8f, 2.1f), dark)
                        .Box(new Vector3(0f, 1.2f, -0.1f), new Vector3(1.1f, 0.55f, 1.1f), team)
                        .Box(new Vector3(0f, 1.25f, 1f), new Vector3(0.22f, 0.22f, 1.5f), steel);
                    break;
                case UnitType.Tower:
                    kit.Cylinder(Vector3.zero, 1.2f, 0.5f, steel, 8).Cylinder(Vector3.zero, 0.7f, 3f, dark, 8)
                        .Box(new Vector3(0f, 3.4f, 0f), new Vector3(1.4f, 0.8f, 1.4f), team);
                    // Anillo en el piso con el alcance de la torre.
                    for (int a = 0; a < 28; a++)
                    {
                        float angle = a * Mathf.PI * 2f / 28f;
                        kit.Box(new Vector3(Mathf.Cos(angle) * 8.5f, 0.06f, Mathf.Sin(angle) * 8.5f), new Vector3(0.7f, 0.04f, 0.2f), team, -angle * Mathf.Rad2Deg + 90f);
                    }
                    break;
                case UnitType.Core:
                    kit.Cylinder(Vector3.zero, 2.2f, 0.8f, steel, 10).Cylinder(Vector3.zero, 1.4f, 2.2f, dark, 10)
                        .Box(new Vector3(0f, 3f, 0f), new Vector3(1.6f, 1.6f, 1.6f), team, 45f);
                    break;
                default:
                    Figure(kit, War.TypeOf(kind), team, dark, steel);
                    break;
            }
            GameObject unit = kit.Build("Unit", null);
            UnitType type = War.TypeOf(kind);
            // Los que van a pie mueven las patas; todos rebotan al recibir un tiro.
            if (!War.IsStructure(type) && type != UnitType.Tank && type != UnitType.Mine && type != UnitType.Drone && type != UnitType.Carrier && type != UnitType.Mortar)
                unit.GetComponent<MeshRenderer>().sharedMaterial = MeshKit.Walker;
            unit.AddComponent<Redes.Art.Wobble>();
            return unit;
        }

        private static PlayerTeam Mine()
        {
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Object != null && all[i].Object.HasInputAuthority && !all[i].IsBot) return all[i].Team;
            return PlayerTeam.Blue;
        }

        /// <summary>Destello de la torre hacia su blanco (tropas primero, despues personas), para que se vea quien pega.</summary>
        private void Shot(int i, int kind, Vector3 from)
        {
            if (Time.time < _nextShot[i]) return;
            _nextShot[i] = Time.time + 1f;
            var side = War.SideOf(kind);
            Vector3? target = null;
            float best = 9f;
            for (int k = 0; k < War.Slots; k++)
            {
                if (_match.UnitKinds[k] == 0 || War.SideOf(_match.UnitKinds[k]) == side) continue;
                float d = Vector3.Distance(_match.UnitSpots[k], from);
                if (d < best && d <= 8f + War.Radius[(int)War.TypeOf(_match.UnitKinds[k])]) { best = d; target = _match.UnitSpots[k]; }
            }
            var all = Redes.Player.PlayerRegistry.All;
            for (int k = 0; target == null && k < all.Count; k++)
                if (all[k] != null && all[k].Team != side && all[k].Health.IsAlive && Vector3.Distance(all[k].transform.position, from) < 8.6f) target = all[k].transform.position;
            if (target == null) return;
            Vector3 start = from + Vector3.up * 3.4f, way = target.Value + Vector3.up * 0.8f - start;
            var beam = new MeshKit().Box(Vector3.zero, new Vector3(0.18f, 0.18f, 1f), Color.white).Build("Beam", transform, MeshKit.Glow(side == PlayerTeam.Blue ? Blue : Red)).transform;
            beam.position = start + way * 0.5f;
            beam.rotation = Quaternion.LookRotation(way);
            beam.localScale = new Vector3(1f, 1f, way.magnitude);
            Destroy(beam.GetComponent<MeshFilter>().sharedMesh, 0.12f);
            Destroy(beam.gameObject, 0.12f);
        }

        private readonly GameObject[] _models = new GameObject[64];

        /// <summary>Un molde por tipo y bando: las copias comparten la malla (una oleada no crea doce mallas).</summary>
        private GameObject Clone(int kind)
        {
            if (_models[kind] == null)
            {
                _models[kind] = Model(kind);
                _models[kind].transform.SetParent(transform, false);
                _models[kind].SetActive(false);
            }
            var go = Instantiate(_models[kind]);
            go.SetActive(true);
            return go;
        }

        private void Unit(int i)
        {
            int kind = _match.UnitKinds[i];
            Transform unit = _units[i];
            if (kind != _kinds[i])
            {
                if (unit != null)
                {
                    VFXManager.Instance?.PlaySpark(unit.position + Vector3.up, Quaternion.identity);
                    Destroy(unit.gameObject);   // la malla es compartida
                    MeshKit.Dispose(_bars[i].gameObject);
                    _units[i] = unit = null;
                }
                _kinds[i] = kind;
                if (kind == 0) return;
                var go = Clone(kind);
                go.transform.SetParent(transform, false);
                go.transform.position = _match.UnitSpots[i];
                go.transform.rotation = Quaternion.Euler(0f, War.SideOf(kind) == PlayerTeam.Blue ? 90f : -90f, 0f);
                go.AddComponent<Rigidbody>().isKinematic = true;
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.radius = War.Radius[(int)War.TypeOf(kind)];
                capsule.height = 3.4f;
                capsule.center = new Vector3(0f, 1.6f, 0f);
                var target = go.AddComponent<UnitTarget>();
                target.Index = i;
                target.Team = War.SideOf(kind);
                if (!War.IsStructure(War.TypeOf(kind)))
                {
                    // Las tropas no encierran a los soldados: capa propia que no choca con ellos.
                    go.layer = 13;
                    Physics.IgnoreLayerCollision(13, 0);
                }
                _units[i] = unit = go.transform;
                _bars[i] = new MeshKit().Box(Vector3.zero, new Vector3(1f, 0.14f, 0.22f), Color.green).Build("Life", transform, MeshKit.Glow(War.SideOf(kind) == Mine() ? new Color(0.35f, 0.75f, 1f) : new Color(1f, 0.25f, 0.2f))).transform;
                _health[i] = _match.UnitHealth[i];
            }
            if (unit == null) return;
            if (War.TypeOf(kind) == UnitType.Tower && _match.Phase == MatchPhase.Playing) Shot(i, kind, unit.position);

            Vector3 at = _match.UnitSpots[i], move = at - unit.position;
            move.y = 0f;
            // Miran a donde el host dice que apuntan (el escudo tiene que verse donde protege).
            if (!War.IsStructure(War.TypeOf(kind))) unit.rotation = Quaternion.Slerp(unit.rotation, Quaternion.Euler(0f, _match.UnitFace[i], 0f), Time.deltaTime * 8f);
            unit.position = Vector3.Lerp(unit.position, at, Time.deltaTime * 10f);
            if (_match.UnitHealth[i] < _health[i]) VFXManager.Instance?.PlayHit(at + Vector3.up * 1.6f, Quaternion.identity);
            _health[i] = _match.UnitHealth[i];

            float full = War.Radius[(int)War.TypeOf(kind)] * 2f, part = Mathf.Clamp01((float)_match.UnitHealth[i] / War.MaxHealth(kind));
            float height = War.IsStructure(War.TypeOf(kind)) ? 4.6f : War.TypeOf(kind) == UnitType.General ? 4.2f : War.TypeOf(kind) == UnitType.Drone ? 3f : 2.4f;
            _bars[i].position = unit.position + new Vector3(-full * (1f - part) / 2f, height, 0f);
            _bars[i].localScale = new Vector3(full * part, 1f, 1f);
            // Tropas sanas sin barra: menos dibujos por cuadro en el telefono.
            bool show = War.TypeOf(kind) != UnitType.Mine && (part < 1f || War.IsStructure(War.TypeOf(kind)) || War.TypeOf(kind) == UnitType.General);
            if (_bars[i].gameObject.activeSelf != show) _bars[i].gameObject.SetActive(show);
        }
    }
}
