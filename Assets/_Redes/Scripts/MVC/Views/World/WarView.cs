using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Dibuja las tropas, torres, bases y puntos de MOBA y RTS desde el estado del arbitro.</summary>
    public class WarView : MonoBehaviour
    {
        private static readonly Color Blue = new Color(0.25f, 0.55f, 1f), Red = new Color(1f, 0.25f, 0.2f), Neutral = new Color(0.75f, 0.75f, 0.75f);

        private MatchNetworkController _match;
        private readonly Transform[] _units = new Transform[War.Slots], _bars = new Transform[War.Slots];
        private readonly int[] _kinds = new int[War.Slots], _health = new int[War.Slots];
        private readonly Renderer[] _points = new Renderer[War.Points];

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid || !MatchSetup.War) return;
            for (int i = 0; i < War.Slots; i++) Unit(i);
            if (MatchSetup.Active == Mode.Rts) Points();
        }

        private void Points()
        {
            Vector3 center = MapDefs.Center(MapDefs.Active);
            for (int p = 0; p < War.Points; p++)
            {
                int hold = _match.PointHold[p];
                // El color se va llenando con la captura (en 5 pasos, para no crear un material por valor).
                Color color = Color.Lerp(Neutral, hold > 0 ? Blue : Red, Mathf.Round(Mathf.Abs(hold) / 20f) / 5f);
                if (_points[p] == null)
                {
                    var disc = new MeshKit().Cylinder(Vector3.zero, 3.2f, 0.05f, Neutral, 24).Build("Point " + p, transform, MeshKit.Glow(Neutral * 0.5f));
                    disc.transform.position = center + new Vector3(War.PointSpots[p].x, 0f, War.PointSpots[p].y);
                    _points[p] = disc.GetComponent<Renderer>();
                }
                var material = MeshKit.Glow(color * 0.5f);
                if (_points[p].sharedMaterial != material) _points[p].sharedMaterial = material;
            }
        }

        private static GameObject Model(int kind)
        {
            Color team = War.SideOf(kind) == PlayerTeam.Blue ? Blue : Red, dark = Color.Lerp(team, Color.black, 0.55f), steel = new Color(0.55f, 0.57f, 0.62f);
            var kit = new MeshKit();
            switch (War.TypeOf(kind))
            {
                case UnitType.Soldier:
                    kit.Box(new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 0.45f), dark)
                        .Box(new Vector3(0f, 1.45f, 0f), new Vector3(0.6f, 0.6f, 0.6f), team)
                        .Box(new Vector3(0.45f, 0.9f, 0.4f), new Vector3(0.18f, 0.18f, 1f), steel);
                    break;
                case UnitType.Tank:
                    kit.Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.7f, 0.8f, 2.1f), dark)
                        .Box(new Vector3(0f, 1.2f, -0.1f), new Vector3(1.1f, 0.55f, 1.1f), team)
                        .Box(new Vector3(0f, 1.25f, 1f), new Vector3(0.22f, 0.22f, 1.5f), steel);
                    break;
                case UnitType.Tower:
                    kit.Cylinder(Vector3.zero, 1.2f, 0.5f, steel, 8).Cylinder(Vector3.zero, 0.7f, 3f, dark, 8)
                        .Box(new Vector3(0f, 3.4f, 0f), new Vector3(1.4f, 0.8f, 1.4f), team);
                    break;
                default:
                    kit.Cylinder(Vector3.zero, 2.2f, 0.8f, steel, 10).Cylinder(Vector3.zero, 1.4f, 2.2f, dark, 10)
                        .Box(new Vector3(0f, 3f, 0f), new Vector3(1.6f, 1.6f, 1.6f), team, 45f);
                    break;
            }
            return kit.Build("Unit", null);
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
                    MeshKit.Dispose(unit.gameObject);
                    Destroy(_bars[i].gameObject);
                    _units[i] = unit = null;
                }
                _kinds[i] = kind;
                if (kind == 0) return;
                var go = Model(kind);
                go.transform.SetParent(transform, false);
                go.transform.position = _match.UnitSpots[i];
                go.transform.rotation = Quaternion.Euler(0f, War.SideOf(kind) == PlayerTeam.Blue ? 90f : -90f, 0f);
                go.AddComponent<Rigidbody>().isKinematic = true;
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.radius = War.Radius[kind & 7];
                capsule.height = 3.4f;
                capsule.center = new Vector3(0f, 1.6f, 0f);
                var target = go.AddComponent<UnitTarget>();
                target.Index = i;
                target.Team = War.SideOf(kind);
                if (War.TypeOf(kind) <= UnitType.Tank)
                {
                    // Las tropas no encierran a los soldados: capa propia que no choca con ellos.
                    go.layer = 13;
                    Physics.IgnoreLayerCollision(13, 0);
                }
                _units[i] = unit = go.transform;
                _bars[i] = new MeshKit().Box(Vector3.zero, new Vector3(1f, 0.14f, 0.22f), Color.green).Build("Life", transform, MeshKit.Glow(new Color(0.2f, 0.9f, 0.3f))).transform;
                _health[i] = _match.UnitHealth[i];
            }
            if (unit == null) return;

            Vector3 at = _match.UnitSpots[i], move = at - unit.position;
            move.y = 0f;
            if (move.sqrMagnitude > 0.02f) unit.forward = Vector3.Slerp(unit.forward, move.normalized, Time.deltaTime * 8f);
            unit.position = Vector3.Lerp(unit.position, at, Time.deltaTime * 10f);
            if (_match.UnitHealth[i] < _health[i]) VFXManager.Instance?.PlayHit(at + Vector3.up * 1.6f, Quaternion.identity);
            _health[i] = _match.UnitHealth[i];

            float full = War.Radius[kind & 7] * 2f, part = Mathf.Clamp01((float)_match.UnitHealth[i] / War.MaxHealth(kind));
            float height = War.TypeOf(kind) >= UnitType.Tower ? 4.6f : 2.3f;
            _bars[i].position = unit.position + new Vector3(-full * (1f - part) / 2f, height, 0f);
            _bars[i].localScale = new Vector3(full * part, 1f, 1f);
        }
    }
}
