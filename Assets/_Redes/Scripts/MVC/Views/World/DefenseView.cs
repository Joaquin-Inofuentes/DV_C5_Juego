using Redes.Art;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// Dibuja lo que hay contra la horda (trampas de oso, minas y torretas) y las puertas por las que entra.
    /// Solo mira el estado replicado.
    /// </summary>
    public class DefenseView : MonoBehaviour
    {
        private MatchNetworkController _match;
        private readonly Transform[] _traps = new Transform[Zombies.Pools];
        private readonly int[] _kinds = new int[Zombies.Pools];
        private readonly Transform[] _heads = new Transform[Zombies.Pools];
        private readonly float[] _shot = new float[Zombies.Pools];
        private Transform[] _signs;
        private float[] _flash;
        private Vector3[] _doors;
        private readonly int[] _zombies = new int[Zombies.Slots];

        private static readonly Color Steel = new Color(0.55f, 0.58f, 0.65f), Dark = new Color(0.1f, 0.08f, 0.1f), Warn = new Color(1f, 0.75f, 0.1f);

        public void Bind(MatchNetworkController match)
        {
            _match = match;
            Doors();
        }

        private void Doors()
        {
            _doors = Entrances.Of(MapDefs.Active);
            _signs = new Transform[_doors.Length];
            _flash = new float[_doors.Length];
            Vector3 center = MapDefs.Center(MapDefs.Active);
            for (int i = 0; i < _doors.Length; i++)
            {
                Vector3 inward = center - _doors[i];
                inward = Mathf.Abs(inward.x) / MapDefs.HalfX > Mathf.Abs(inward.z) / MapDefs.HalfZ ? new Vector3(Mathf.Sign(inward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(inward.z));
                Quaternion face = Quaternion.LookRotation(inward);
                var door = new MeshKit()
                    .Box(new Vector3(-1.6f, 1.5f, 0f), new Vector3(0.5f, 3f, 0.9f), Steel)
                    .Box(new Vector3(1.6f, 1.5f, 0f), new Vector3(0.5f, 3f, 0.9f), Steel)
                    .Box(new Vector3(0f, 3.2f, 0f), new Vector3(3.8f, 0.5f, 0.9f), Warn)
                    .Box(new Vector3(0f, 1.45f, -0.35f), new Vector3(2.7f, 2.9f, 0.1f), Dark)
                    .Box(new Vector3(0f, 0.03f, 0.9f), new Vector3(2.7f, 0.04f, 1.5f), Dark)
                    .Build("Door " + i, transform);
                door.transform.SetPositionAndRotation(_doors[i] - inward * 0.6f, face);
                _signs[i] = new MeshKit().Box(Vector3.zero, new Vector3(0.45f, 0.45f, 0.2f), Color.white).Build("Lamp " + i, transform, MeshKit.Glow(new Color(1f, 0.15f, 0.1f))).transform;
                _signs[i].SetPositionAndRotation(_doors[i] - inward * 0.6f + Vector3.up * 3.75f, face);
            }
        }

        private void LateUpdate()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            Lamps();
            for (int i = 0; i < Zombies.Pools; i++) Trap(i);
        }

        /// <summary>La luz de la puerta late cuando algo entra por ella.</summary>
        private void Lamps()
        {
            for (int k = 0; k < Zombies.Slots; k++)
            {
                int kind = _match.ZombieKinds[k];
                if (kind != 0 && _zombies[k] == 0 && kind != Enemies.Nest)
                    for (int d = 0; d < _doors.Length; d++)
                        if ((_match.ZombieSpots[k] - _doors[d]).sqrMagnitude < 6f) _flash[d] = Time.time + 1.2f;
                _zombies[k] = kind;
            }
            for (int d = 0; d < _signs.Length; d++)
                _signs[d].localScale = Vector3.one * (Time.time < _flash[d] ? 1.6f + Mathf.Sin(Time.time * 18f) * 0.6f : 1f);
        }

        private void Trap(int i)
        {
            var kind = (PoolKind)_match.PoolKinds[i];
            bool trap = kind == PoolKind.Bear || kind == PoolKind.Mine || kind == PoolKind.Turret;
            int wanted = trap ? (int)kind : 0;
            if (wanted != _kinds[i])
            {
                if (_traps[i] != null) Destroy(_traps[i].gameObject);
                _traps[i] = _heads[i] = null;
                _kinds[i] = wanted;
                if (trap) _traps[i] = Build(i, kind);
            }
            if (!trap) return;
            _traps[i].position = _match.PoolSpots[i];
            if (kind == PoolKind.Mine) _heads[i].localScale = Vector3.one * (Mathf.Repeat(Time.time * 2f, 1f) < 0.5f ? 1.4f : 0.7f);
            if (kind != PoolKind.Turret) return;

            int target = -1;
            float near = HazardPools.TurretRange * HazardPools.TurretRange;
            for (int k = 0; k < Zombies.Slots; k++)
            {
                if (_match.ZombieKinds[k] == 0) continue;
                float d = (_match.ZombieSpots[k] - _match.PoolSpots[i]).sqrMagnitude;
                if (d < near) { near = d; target = k; }
            }
            if (target < 0) return;
            Vector3 way = _match.ZombieSpots[target] - _match.PoolSpots[i];
            way.y = 0f;
            _heads[i].rotation = Quaternion.LookRotation(way.sqrMagnitude > 0.01f ? way : Vector3.forward);
            if (Time.time < _shot[i]) return;
            _shot[i] = Time.time + 0.4f;
            Vector3 muzzle = _match.PoolSpots[i] + Vector3.up * 1.25f + way.normalized * 0.9f;
            Fx.Sparks(muzzle, Warn, 5);
            Fx.Sparks(_match.ZombieSpots[target] + Vector3.up, Warn, 4);
        }

        private Transform Build(int i, PoolKind kind)
        {
            var root = new GameObject("Trap " + i).transform;
            root.SetParent(transform, false);
            var kit = new MeshKit();
            if (kind == PoolKind.Bear)
            {
                kit.Cylinder(Vector3.zero, 0.55f, 0.08f, Dark, 14);
                for (int k = 0; k < 10; k++)
                {
                    float a = k * Mathf.PI / 5f;
                    kit.Box(new Vector3(Mathf.Cos(a) * 0.68f, 0.24f, Mathf.Sin(a) * 0.68f), new Vector3(0.14f, 0.42f, 0.14f), Steel, -k * 36f);
                }
                kit.Build("Jaws", root);
            }
            else if (kind == PoolKind.Mine)
            {
                kit.Cylinder(Vector3.zero, 0.6f, 0.22f, new Color(0.3f, 0.38f, 0.22f), 12).Build("Body", root);
                _heads[i] = new MeshKit().Box(Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), Color.white).Build("Light", root, MeshKit.Glow(new Color(1f, 0.15f, 0.1f))).transform;
                _heads[i].localPosition = new Vector3(0f, 0.34f, 0f);
            }
            else
            {
                kit.Cylinder(Vector3.zero, 0.5f, 0.2f, Dark, 10).Cylinder(Vector3.zero, 0.14f, 1.1f, Steel, 8).Build("Base", root);
                _heads[i] = new MeshKit()
                    .Box(new Vector3(0f, 0f, 0f), new Vector3(0.6f, 0.5f, 0.7f), new Color(0.2f, 0.5f, 0.95f))
                    .Box(new Vector3(0f, 0f, 0.75f), new Vector3(0.16f, 0.16f, 0.8f), Dark)
                    .Box(new Vector3(0f, 0.34f, -0.1f), new Vector3(0.2f, 0.18f, 0.2f), Warn)
                    .Build("Head", root).transform;
                _heads[i].localPosition = new Vector3(0f, 1.25f, 0f);
            }
            return root;
        }
    }
}
