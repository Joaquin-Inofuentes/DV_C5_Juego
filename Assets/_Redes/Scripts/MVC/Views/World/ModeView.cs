using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Lo que cada modo agrega al escenario (banderas, limusina, zombies), dibujado desde el estado del arbitro.</summary>
    public class ModeView : MonoBehaviour
    {
        private static readonly Color Blue = new Color(0.25f, 0.55f, 1f), Red = new Color(1f, 0.2f, 0.15f);
        private static readonly Color[] Skin = { Color.clear, new Color(0.42f, 0.62f, 0.34f), new Color(0.72f, 0.66f, 0.3f), new Color(0.52f, 0.34f, 0.6f), new Color(0.6f, 0.16f, 0.14f), new Color(0.75f, 0.2f, 0.45f) };
        private static readonly float[] Sizes = { 0f, 1f, 0.85f, 1.45f, 2.3f, 1.5f };
        private static Mesh[] _meshes;

        private MatchNetworkController _match;
        private readonly Transform[] _flags = new Transform[2];
        private Transform _limo;
        private readonly Transform[] _zombies = new Transform[Zombies.Slots];
        private readonly int[] _kinds = new int[Zombies.Slots], _health = new int[Zombies.Slots];

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            if (MatchSetup.Active == Mode.Flags) Flags();
            else if (MatchSetup.Active == Mode.Escort) Limo();
            else if (MatchSetup.Zombies)
            {
                Horde();
                Downed();
                if (MatchSetup.Active == Mode.Campaign && Campaign.At(_match.Level).Goal == Goal.Samples) Samples();
            }
        }

        private void Flags()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_flags[i] == null)
                {
                    Color color = i == 0 ? Blue : Red;
                    var kit = new MeshKit()
                        .Cylinder(Vector3.zero, 0.12f, 4.4f, new Color(0.85f, 0.85f, 0.85f), 6)
                        .Box(new Vector3(0.85f, 3.8f, 0f), new Vector3(1.6f, 1f, 0.12f), color);
                    _flags[i] = kit.Build("Flag " + i, transform, MeshKit.Glow(color)).transform;
                }
                Vector3 at = _match.FlagSpots[i];
                if (at == Vector3.zero) { _flags[i].gameObject.SetActive(false); continue; }
                _flags[i].gameObject.SetActive(true);
                bool carried = _match.FlagCarriers[i] > 0;
                var carrier = carried ? Redes.Player.PlayerRegistry.BySeat(_match.FlagCarriers[i] - 1) : null;
                _flags[i].position = carrier != null ? carrier.transform.position + new Vector3(-0.5f, 1.2f, -0.3f) : at;
                _flags[i].rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 3f + i) * 15f, 0f);
            }
        }

        private void Limo()
        {
            Vector3 at = Objectives.OnPath(_match.LimoTravel, out Vector3 way);
            if (_limo == null)
            {
                Color body = new Color(0.09f, 0.09f, 0.11f), glass = new Color(0.45f, 0.7f, 0.9f), chrome = new Color(0.8f, 0.82f, 0.86f);
                var kit = new MeshKit()
                    .Box(new Vector3(0f, 0.9f, 0f), new Vector3(2.2f, 0.9f, 5.6f), body)
                    .Box(new Vector3(0f, 1.65f, -0.4f), new Vector3(2f, 0.7f, 3.4f), glass)
                    .Box(new Vector3(0f, 2.07f, -0.4f), new Vector3(2.1f, 0.18f, 3.2f), body)
                    .Box(new Vector3(0f, 0.75f, 2.85f), new Vector3(2.1f, 0.3f, 0.15f), chrome)
                    .Box(new Vector3(0f, 0.75f, -2.85f), new Vector3(2.1f, 0.3f, 0.15f), chrome)
                    .Box(new Vector3(0.9f, 1.55f, 2.6f), new Vector3(0.1f, 0.5f, 0.1f), Color.white)
                    .Box(new Vector3(0.9f, 1.9f, 2.45f), new Vector3(0.06f, 0.3f, 0.4f), Red);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        kit.Box(new Vector3(x * 1.1f, 0.45f, z * 1.9f), new Vector3(0.35f, 0.9f, 0.9f), new Color(0.03f, 0.03f, 0.03f));
                _limo = kit.Build("Limo", transform).transform;
                _limo.gameObject.AddComponent<Rigidbody>().isKinematic = true;
                var box = _limo.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.3f, 0f);
                box.size = new Vector3(2.3f, 2.4f, 5.7f);
                _limo.gameObject.layer = 6;
                _limo.gameObject.AddComponent<LimoTarget>();
                _limo.position = at;
            }
            _limo.position = Vector3.Lerp(_limo.position, at, Time.deltaTime * 8f);
            _limo.rotation = Quaternion.Slerp(_limo.rotation, Quaternion.LookRotation(way), Time.deltaTime * 4f);
        }

        private readonly Transform[] _rings = new Transform[MatchSetup.MaxSoldiers], _fills = new Transform[MatchSetup.MaxSoldiers], _samples = new Transform[3];

        private Transform Disc(string name, float radius, float height, Color color)
        {
            var disc = new MeshKit().Cylinder(Vector3.zero, radius, height, color, 16).Build(name, transform, MeshKit.Glow(color));
            return disc.transform;
        }

        /// <summary>Sobre cada caido: aro amarillo que late y un disco verde que crece mientras lo levantan.</summary>
        private void Downed()
        {
            for (int seat = 0; seat < MatchSetup.MaxSoldiers; seat++)
            {
                var p = Redes.Player.PlayerRegistry.BySeat(seat);
                bool down = p != null && !p.Health.IsAlive;
                if (_rings[seat] == null)
                {
                    if (!down) continue;
                    _rings[seat] = Disc("Down " + seat, 1.6f, 0.04f, new Color(0.95f, 0.75f, 0.1f));
                    _fills[seat] = Disc("Revive " + seat, 1.5f, 0.06f, new Color(0.2f, 1f, 0.35f));
                }
                _rings[seat].gameObject.SetActive(down);
                _fills[seat].gameObject.SetActive(down && p.Reviving > 0.02f);
                if (!down) continue;
                Vector3 at = p.transform.position;
                at.y = 0.05f;
                _rings[seat].position = at;
                _rings[seat].localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 6f) * 0.08f);
                _fills[seat].position = at + Vector3.up * 0.03f;
                _fills[seat].localScale = new Vector3(p.Reviving, 1f, p.Reviving);
            }
        }

        /// <summary>Muestras a extraer: columna verde que gira donde hay que pararse.</summary>
        private void Samples()
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = _match.MissionSpots[i];
                if (_samples[i] == null)
                {
                    if (at == Vector3.zero) continue;
                    var kit = new MeshKit()
                        .Cylinder(Vector3.zero, 1.6f, 0.08f, new Color(0.15f, 0.8f, 0.35f), 16)
                        .Box(new Vector3(0f, 1.6f, 0f), new Vector3(0.7f, 1.1f, 0.7f), new Color(0.4f, 1f, 0.55f));
                    _samples[i] = kit.Build("Sample " + i, transform, MeshKit.Glow(new Color(0.3f, 1f, 0.5f))).transform;
                }
                _samples[i].gameObject.SetActive(at != Vector3.zero);
                _samples[i].position = at;
                _samples[i].rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
        }

        /// <summary>Un solo dibujo por zombie: cuerpo entero en una malla compartida por tipo, animado con balanceo.</summary>
        private static Mesh ZombieMesh(int kind)
        {
            if (_meshes == null) _meshes = new Mesh[6];
            if (_meshes[kind] != null) return _meshes[kind];
            if (kind == (int)ZombieKind.Nest)
            {
                var nest = new MeshKit()
                    .Cylinder(Vector3.zero, 1f, 0.5f, new Color(0.25f, 0.05f, 0.12f), 8)
                    .Cylinder(Vector3.zero, 0.65f, 1.4f, Skin[kind], 8)
                    .Box(new Vector3(0f, 1.6f, 0f), new Vector3(0.6f, 0.6f, 0.6f), new Color(1f, 0.55f, 0.65f));
                var shell = nest.Build("Nest", null);
                _meshes[kind] = shell.GetComponent<MeshFilter>().sharedMesh;
                Destroy(shell);
                return _meshes[kind];
            }
            Color skin = Skin[kind], cloth = Color.Lerp(skin, Color.black, 0.55f);
            var kit = new MeshKit()
                .Box(new Vector3(-0.28f, 0.6f, 0f), new Vector3(0.34f, 1.2f, 0.4f), cloth)
                .Box(new Vector3(0.28f, 0.6f, 0.15f), new Vector3(0.34f, 1.2f, 0.4f), cloth)
                .Box(new Vector3(0f, 1.75f, 0.05f), new Vector3(1f, 1.15f, 0.6f), cloth)
                .Box(new Vector3(0f, 2.68f, 0.18f), new Vector3(0.66f, 0.66f, 0.62f), skin)
                .Box(new Vector3(-0.66f, 2.05f, 0.6f), new Vector3(0.26f, 0.26f, 1.2f), skin)
                .Box(new Vector3(0.66f, 1.95f, 0.55f), new Vector3(0.26f, 0.26f, 1.15f), skin)
                .Box(new Vector3(-0.15f, 2.76f, 0.5f), new Vector3(0.12f, 0.1f, 0.05f), new Color(1f, 0.85f, 0.2f))
                .Box(new Vector3(0.15f, 2.76f, 0.5f), new Vector3(0.12f, 0.1f, 0.05f), new Color(1f, 0.85f, 0.2f));
            var temp = kit.Build("Zombie", null);
            _meshes[kind] = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            return _meshes[kind];
        }

        private void Horde()
        {
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _match.ZombieKinds[i];
                Transform z = _zombies[i];
                if (kind == 0)
                {
                    if (z != null && z.gameObject.activeSelf)
                    {
                        VFXManager.Instance?.PlayBlood(z.position + Vector3.up * 1.6f, Vector3.up, 1.5f);
                        z.gameObject.SetActive(false);
                    }
                    _kinds[i] = 0;
                    continue;
                }

                Vector3 at = _match.ZombieSpots[i];
                if (z == null)
                {
                    var go = new GameObject("Zombie " + i);
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>();
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = MeshKit.Solid;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    go.AddComponent<Rigidbody>().isKinematic = true;
                    go.AddComponent<CapsuleCollider>();
                    go.AddComponent<ZombieTarget>().Index = i;
                    _zombies[i] = z = go.transform;
                    _kinds[i] = 0;
                }
                if (_kinds[i] != kind)
                {
                    _kinds[i] = kind;
                    _health[i] = _match.ZombieHealth[i];
                    z.GetComponent<MeshFilter>().sharedMesh = ZombieMesh(kind);
                    z.localScale = Vector3.one * Sizes[kind];
                    var capsule = z.GetComponent<CapsuleCollider>();
                    capsule.center = new Vector3(0f, 1.6f, 0f);
                    capsule.height = 3.2f;
                    capsule.radius = Zombies.Radius[kind] / Sizes[kind];
                    z.gameObject.SetActive(true);
                    z.position = at;
                }

                if (kind == (int)ZombieKind.Nest)
                {
                    z.localScale = Vector3.one * Sizes[kind] * (1f + Mathf.Sin(Time.time * 4f + i) * 0.07f);
                    if (_match.ZombieHealth[i] < _health[i]) VFXManager.Instance?.PlayBlood(at + Vector3.up * 1.6f, Vector3.up, 0.7f);
                    _health[i] = _match.ZombieHealth[i];
                    continue;
                }

                Vector3 move = at - z.position;
                move.y = 0f;
                if (move.sqrMagnitude > 0.02f) z.forward = Vector3.Slerp(z.forward, move.normalized, Time.deltaTime * 8f);
                float yaw = z.eulerAngles.y;
                z.position = Vector3.Lerp(z.position, at, Time.deltaTime * 10f);
                z.rotation = Quaternion.Euler(6f, yaw, Mathf.Sin(Time.time * 7f + i) * 7f);
                if (_match.ZombieHealth[i] < _health[i]) VFXManager.Instance?.PlayHit(at + Vector3.up * 2f, Quaternion.identity);
                _health[i] = _match.ZombieHealth[i];
            }
        }
    }
}
