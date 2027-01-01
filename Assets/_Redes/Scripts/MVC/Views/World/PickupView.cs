using Redes.Maps;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Dibuja los objetos para recoger: cada tipo tiene forma y color propios, flotando sobre un aro.</summary>
    public class PickupView : MonoBehaviour
    {
        private readonly GameObject[] _shown = new GameObject[Pickups.Slots];
        private readonly int[] _kinds = new int[Pickups.Slots];
        private MatchNetworkController _match;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletToast(string text);
#else
        private static void TabletToast(string text) { }
#endif

        /// <summary>Si lo que desaparecio estaba a los pies del soldado de este aparato, lo agarro el.</summary>
        private void Announce(PickupKind kind, Vector3 at)
        {
            var local = Redes.Player.PlayerRegistry.Local;
            if (local == null) return;
            Vector3 d = local.transform.position - at;
            if (d.x * d.x + d.z * d.z > 5f) return;
            string name = Pickups.Label(kind);
            TabletToast((Weapon.IsGun(kind) ? "Agarraste un arma: " : "Agarraste ") + name);
            UiSounds.Play(Cue.LevelUp);
            var burst = new GameObject("Got");
            burst.transform.position = at + Vector3.up;
            burst.AddComponent<GotBurst>().Color = Pickups.ColorOf(kind);
        }

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            bool alive = _match != null && _match.Object != null && _match.Object.IsValid;
            for (int i = 0; i < Pickups.Slots; i++)
            {
                int kind = alive ? _match.PickupKinds[i] : 0;
                if (kind != _kinds[i])
                {
                    if (_shown[i] != null)
                    {
                        if (kind == 0) Announce((PickupKind)_kinds[i], _shown[i].transform.position);
                        MeshKit.Dispose(_shown[i]);
                    }
                    _shown[i] = null;   // Destroy recien corre al final del cuadro
                    _kinds[i] = kind;
                    if (kind != 0) _shown[i] = Model((PickupKind)kind, transform);
                }
                if (_shown[i] == null) continue;

                Vector3 at = _match.PickupSpots[i];
                _shown[i].transform.position = at;
                Transform icon = _shown[i].transform.GetChild(1);
                icon.localPosition = new Vector3(0f, 1.1f + Mathf.Sin(Time.time * 3f + i) * 0.2f, 0f);
                icon.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
        }

        /// <summary>Chispas del color del objeto que suben y se apagan.</summary>
        private class GotBurst : MonoBehaviour
        {
            public Color Color;
            private float _age;

            private void Start()
            {
                for (int i = 0; i < 10; i++)
                {
                    var kit = new MeshKit();
                    kit.Box(Vector3.zero, Vector3.one * 0.22f, Color.white);
                    kit.Build("Spark", transform, MeshKit.Glow(Color));
                }
            }

            private void Update()
            {
                _age += Time.deltaTime;
                for (int i = 0; i < transform.childCount; i++)
                {
                    float a = i * Mathf.PI / 5f, far = 0.4f + _age * 3.5f;
                    Transform spark = transform.GetChild(i);
                    spark.localPosition = new Vector3(Mathf.Cos(a) * far, _age * 3f, Mathf.Sin(a) * far);
                    spark.localScale = Vector3.one * Mathf.Max(0f, 1f - _age * 1.8f);
                }
                if (_age < 0.55f) return;
                foreach (Transform spark in transform) MeshKit.Dispose(spark.gameObject);
                Destroy(gameObject);
            }
        }

        private static GameObject Model(PickupKind kind, Transform parent)
        {
            var root = new GameObject("Pickup " + kind);
            root.transform.SetParent(parent, false);
            Color color = Pickups.ColorOf(kind);

            var ring = new MeshKit();
            for (int s = 0; s < 16; s++)
            {
                float a = s * Mathf.PI / 8f;
                ring.Box(new Vector3(Mathf.Cos(a), 0.06f, Mathf.Sin(a)) * 1.05f, new Vector3(0.14f, 0.08f, 0.42f), Color.white, -a * Mathf.Rad2Deg);
            }
            ring.Build("Ring", root.transform, MeshKit.Glow(color));

            var icon = new MeshKit();
            Color dark = new Color(0.16f, 0.17f, 0.2f);
            switch (kind)
            {
                case PickupKind.Medkit:
                    icon.Box(Vector3.zero, new Vector3(1f, 0.7f, 0.5f), color).Box(new Vector3(0f, 0f, 0.27f), new Vector3(0.45f, 0.14f, 0.05f), Color.white)
                        .Box(new Vector3(0f, 0f, 0.27f), new Vector3(0.14f, 0.45f, 0.05f), Color.white).Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.4f, 0.14f, 0.14f), dark);
                    break;
                case PickupKind.Pills:
                    icon.Cylinder(new Vector3(0f, -0.4f, 0f), 0.32f, 0.7f, color, 8).Cylinder(new Vector3(0f, 0.3f, 0f), 0.22f, 0.18f, Color.white, 8);
                    break;
                case PickupKind.Adrenaline:
                    icon.Box(Vector3.zero, new Vector3(0.22f, 0.9f, 0.22f), color).Box(new Vector3(0f, -0.6f, 0f), new Vector3(0.06f, 0.35f, 0.06f), Color.white)
                        .Box(new Vector3(0f, 0.55f, 0f), new Vector3(0.5f, 0.12f, 0.2f), dark);
                    break;
                case PickupKind.Defib:
                    icon.Box(Vector3.zero, new Vector3(1f, 0.55f, 0.6f), color).Box(new Vector3(-0.3f, 0.4f, 0f), new Vector3(0.3f, 0.2f, 0.4f), Color.white)
                        .Box(new Vector3(0.3f, 0.4f, 0f), new Vector3(0.3f, 0.2f, 0.4f), Color.white);
                    break;
                case PickupKind.FireBottle:
                    icon.Cylinder(new Vector3(0f, -0.4f, 0f), 0.28f, 0.6f, color, 8).Cylinder(new Vector3(0f, 0.2f, 0f), 0.1f, 0.35f, color, 6)
                        .Box(new Vector3(0f, 0.65f, 0f), new Vector3(0.18f, 0.25f, 0.18f), Color.white);
                    break;
                case PickupKind.Lure:
                    icon.Cylinder(new Vector3(0f, -0.45f, 0f), 0.2f, 0.9f, color, 8).Box(new Vector3(0f, 0.55f, 0f), new Vector3(0.45f, 0.15f, 0.45f), dark);
                    break;
                case PickupKind.Frag:
                    icon.Cylinder(new Vector3(0f, -0.35f, 0f), 0.38f, 0.65f, color, 8).Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.16f, 0.28f, 0.16f), dark);
                    break;
                case PickupKind.Health:
                    icon.Box(Vector3.zero, new Vector3(1.1f, 0.7f, 1.1f), Color.white)
                        .Box(new Vector3(0f, 0.38f, 0f), new Vector3(0.8f, 0.1f, 0.28f), Color.red)
                        .Box(new Vector3(0f, 0.38f, 0f), new Vector3(0.28f, 0.1f, 0.8f), Color.red);
                    break;
                case PickupKind.Speed:
                    for (int i = 0; i < 2; i++)
                    {
                        float z = i * 0.55f - 0.35f;
                        icon.Box(new Vector3(-0.27f, 0f, z), new Vector3(0.7f, 0.22f, 0.24f), color, -40f)
                            .Box(new Vector3(0.27f, 0f, z), new Vector3(0.7f, 0.22f, 0.24f), color, 40f);
                    }
                    break;
                case PickupKind.Damage:
                    icon.Cylinder(new Vector3(0f, -0.25f, 0f), 0.4f, 0.5f, color, 6)
                        .Box(Vector3.zero, new Vector3(1.4f, 0.16f, 0.16f), color).Box(Vector3.zero, new Vector3(0.16f, 0.16f, 1.4f), color)
                        .Box(Vector3.zero, new Vector3(1.2f, 0.16f, 0.16f), color, 45f).Box(Vector3.zero, new Vector3(1.2f, 0.16f, 0.16f), color, -45f);
                    break;
                case PickupKind.Teleport:
                    icon.Cylinder(new Vector3(0f, -0.4f, 0f), 0.6f, 0.12f, color, 8).Cylinder(Vector3.zero, 0.42f, 0.12f, Color.white, 8)
                        .Cylinder(new Vector3(0f, 0.4f, 0f), 0.24f, 0.12f, color, 8);
                    break;
                default:
                    Gun(icon, kind, dark, color);
                    break;
            }
            var go = icon.Build("Icon", root.transform);
            go.transform.localScale = Vector3.one * 1.15f;
            return root;
        }

        /// <summary>Silueta de cada arma a lo largo de +Z. Sirve para el objeto del piso y para la mano del soldado.</summary>
        public static void Gun(MeshKit kit, PickupKind kind, Color dark, Color color)
        {
            switch (kind)
            {
                case PickupKind.Shotgun:
                    kit.Box(new Vector3(-0.1f, 0f, 0.25f), new Vector3(0.16f, 0.16f, 1.2f), color).Box(new Vector3(0.1f, 0f, 0.25f), new Vector3(0.16f, 0.16f, 1.2f), color)
                       .Box(new Vector3(0f, -0.05f, -0.55f), new Vector3(0.26f, 0.3f, 0.5f), dark);
                    break;
                case PickupKind.MachineGun:
                    kit.Box(Vector3.zero, new Vector3(0.3f, 0.34f, 0.9f), color).Box(new Vector3(0f, 0f, 0.65f), new Vector3(0.12f, 0.12f, 0.5f), dark)
                       .Box(new Vector3(0f, -0.35f, 0.05f), new Vector3(0.18f, 0.45f, 0.26f), dark).Box(new Vector3(0f, 0f, -0.6f), new Vector3(0.2f, 0.26f, 0.35f), dark);
                    break;
                case PickupKind.Harpoon:
                    kit.Box(new Vector3(0f, 0f, -0.15f), new Vector3(0.26f, 0.3f, 0.9f), color).Box(new Vector3(0f, 0.05f, 0.65f), new Vector3(0.07f, 0.07f, 1.1f), Color.white)
                       .Box(new Vector3(0f, 0.05f, 1.2f), new Vector3(0.34f, 0.08f, 0.12f), Color.white).Box(new Vector3(0f, -0.28f, -0.2f), new Vector3(0.14f, 0.32f, 0.2f), dark);
                    break;
                case PickupKind.Ray:
                    kit.Box(Vector3.zero, new Vector3(0.34f, 0.34f, 0.8f), dark);
                    for (int i = 0; i < 3; i++) kit.Box(new Vector3(0f, 0f, 0.45f + i * 0.24f), new Vector3(0.5f - i * 0.1f, 0.5f - i * 0.1f, 0.09f), color);
                    break;
                case PickupKind.Claws:
                    kit.Box(new Vector3(0f, 0f, -0.2f), new Vector3(0.55f, 0.22f, 0.45f), dark);
                    for (int i = -1; i <= 1; i++) kit.Box(new Vector3(i * 0.2f, 0f, 0.42f), new Vector3(0.07f, 0.07f, 0.85f), color, i * 9f);
                    break;
                case PickupKind.Flame:
                    kit.Box(Vector3.zero, new Vector3(0.24f, 0.24f, 1.1f), dark).Box(new Vector3(0f, 0f, 0.68f), new Vector3(0.36f, 0.36f, 0.24f), color)
                       .Box(new Vector3(0f, -0.32f, -0.25f), new Vector3(0.4f, 0.4f, 0.5f), color);
                    break;
                case PickupKind.Minigun:
                    kit.Box(new Vector3(0f, 0f, -0.3f), new Vector3(0.5f, 0.45f, 0.6f), color).Box(new Vector3(0.13f, 0f, 0.5f), new Vector3(0.11f, 0.11f, 1.1f), dark)
                       .Box(new Vector3(-0.13f, 0f, 0.5f), new Vector3(0.11f, 0.11f, 1.1f), dark).Box(new Vector3(0f, 0.15f, 0.5f), new Vector3(0.11f, 0.11f, 1.1f), dark);
                    break;
                case PickupKind.Sniper:
                    kit.Box(new Vector3(0f, 0f, 0.55f), new Vector3(0.11f, 0.11f, 1.3f), dark).Box(new Vector3(0f, 0f, -0.25f), new Vector3(0.22f, 0.26f, 0.8f), color)
                       .Box(new Vector3(0f, 0.22f, -0.1f), new Vector3(0.14f, 0.14f, 0.55f), color);
                    break;
                case PickupKind.Rocket:
                    kit.Box(Vector3.zero, new Vector3(0.42f, 0.42f, 1.3f), color).Box(new Vector3(0f, 0f, 0.75f), new Vector3(0.54f, 0.54f, 0.22f), dark)
                       .Box(new Vector3(0f, 0f, -0.75f), new Vector3(0.54f, 0.54f, 0.22f), dark).Box(new Vector3(0f, -0.33f, 0f), new Vector3(0.14f, 0.3f, 0.18f), dark);
                    break;
                case PickupKind.Triple:
                    for (int i = -1; i <= 1; i++) kit.Box(new Vector3(i * 0.24f, 0f, 0.3f), new Vector3(0.12f, 0.12f, 0.9f), color, i * 14f);
                    kit.Box(new Vector3(0f, -0.03f, -0.3f), new Vector3(0.5f, 0.28f, 0.45f), dark);
                    break;
                default:
                {
                    // El resto se arma segun lo que hace: tantos canos como balas, largo segun su alcance y grueso si explota.
                    Weapon w = Weapon.All[Weapon.IndexOf(kind)];
                    int barrels = Mathf.Clamp(w.Pellets, 1, 4);
                    float length = Mathf.Clamp(w.Speed * w.Life / 45f, 0.55f, 1.4f), thick = w.Blast > 0f ? 0.34f : w.Damage >= 40 ? 0.17f : 0.11f;
                    for (int i = 0; i < barrels; i++)
                        kit.Box(new Vector3((i - (barrels - 1) / 2f) * (thick + 0.07f), 0f, length * 0.5f), new Vector3(thick, thick, length), w.Blast > 0f ? color : dark, (i - (barrels - 1) / 2f) * Mathf.Min(w.Spread, 14f));
                    kit.Box(new Vector3(0f, 0f, -0.2f), new Vector3(0.3f + barrels * 0.05f, 0.3f, 0.7f), color)
                       .Box(new Vector3(0f, -0.32f, -0.15f), new Vector3(0.15f, 0.36f, 0.22f), dark);
                    if (w.Automatic) kit.Box(new Vector3(0f, -0.3f, 0.18f), new Vector3(0.17f, 0.36f, 0.2f), color);
                    if (w.Pierce > 0) kit.Box(new Vector3(0f, 0f, length + 0.12f), new Vector3(0.3f, 0.07f, 0.12f), Color.white);
                    break;
                }
            }
        }
    }
}
