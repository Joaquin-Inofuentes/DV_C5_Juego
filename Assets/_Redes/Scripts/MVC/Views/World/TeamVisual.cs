using System.Collections.Generic;
using UnityEngine;
using Redes.Core;
using Redes.Maps;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>
    /// Como se ve un soldado: entero rojo o azul segun su bando; el color que eligio la persona va solo en el
    /// anillo del suelo. Ademas el nombre debajo, el titileo al recibir dano y la vibracion cuando esta en racha.
    /// </summary>
    public class TeamVisual : MonoBehaviour
    {
        private const float RingHeight = 0.6f;
        private const float RingSize = 1.9f;
        private const float FlashSeconds = 0.3f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Sprite _ringSprite;

        private struct Limb { public Renderer Renderer; public int Index; }

        private SpriteRenderer _ring;
        private MaterialPropertyBlock _block;
        private readonly List<Limb> _limbs = new List<Limb>();
        private readonly List<Renderer> _body = new List<Renderer>();
        private Material _paint;
        private NetworkPlayer _player;
        private TextMesh _name, _shadow;
        private Transform _model;
        private Vector3 _modelAt;
        private Color _color = Color.white, _own = Color.white;
        private int _hue = -1, _health;
        private float _flashUntil;
        private bool _flashing, _frenzy, _split;

        public static Color ColorOf(PlayerTeam team)
        {
            switch (team)
            {
                case PlayerTeam.Red: return new Color(1f, 0.12f, 0.1f);
                case PlayerTeam.Blue: return new Color(0.25f, 0.5f, 1f);
                default: return Color.white;
            }
        }

        public void Apply(PlayerTeam team) => Apply(team, 0);

        public void Apply(PlayerTeam team, int seat)
        {
            // En todos contra todos no hay bandos: cada uno se ve azul y ve rojos a los rivales, como las barras de vida.
            // En pantalla dividida el segundo jugador es el rojo, para distinguirlos.
            bool mine = TryGetComponent(out NetworkPlayer me) && !me.IsBot && me.Object.HasInputAuthority && (!SplitScreen.Enabled || seat == 0);
            _color = ColorOf(team != PlayerTeam.None ? team : mine ? PlayerTeam.Blue : PlayerTeam.Red);
            Split();
            Tint(Color.Lerp(Color.white, _color, 0.95f), _color * Glow());
            _hue = -1;   // LateUpdate vuelve a pintar el anillo con el color elegido
            ShowRing(_color);
        }

        /// <summary>Separa brazos, manos y cabeza en una submalla aparte para pintarlos de otro color.</summary>
        private void Split()
        {
            if (_split) return;
            _split = true;
            foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh source = skin.sharedMesh;
                if (source == null || !source.isReadable) continue;
                Transform[] bones = skin.bones;
                var painted = new bool[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    string n = bones[i] != null ? bones[i].name.ToLower() : "";
                    painted[i] = n.Contains("arm") || n.Contains("hand") || n.Contains("head") || n.Contains("finger") || n.Contains("neck");
                }
                BoneWeight[] weights = source.boneWeights;
                if (weights.Length == 0) continue;
                Mesh mesh = Instantiate(source);
                var limb = new List<int>();
                var rest = new List<int>();
                int parts = source.subMeshCount;
                var kept = new List<int[]>();
                for (int s = 0; s < parts; s++)
                {
                    int[] triangles = source.GetTriangles(s);
                    rest.Clear();
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        List<int> to = painted[weights[triangles[t]].boneIndex0] ? limb : rest;
                        to.Add(triangles[t]); to.Add(triangles[t + 1]); to.Add(triangles[t + 2]);
                    }
                    kept.Add(rest.ToArray());
                }
                if (limb.Count == 0) continue;
                mesh.subMeshCount = parts + 1;
                for (int s = 0; s < parts; s++) mesh.SetTriangles(kept[s], s);
                mesh.SetTriangles(limb, parts);
                skin.sharedMesh = mesh;
                if (_paint == null) _paint = new Material(MeshKit.Solid) { mainTexture = Texture2D.whiteTexture };
                var materials = new List<Material>(skin.sharedMaterials);
                while (materials.Count < parts) materials.Add(materials[materials.Count - 1]);
                materials.Add(_paint);
                skin.sharedMaterials = materials.ToArray();
                _limbs.Add(new Limb { Renderer = skin, Index = parts });
            }
        }

        // Sin luz propia el uniforme oscuro se ve casi negro, sobre todo en rojo.
        private float Glow() => _color.r > _color.b ? 0.5f : 0.22f;

        private void Tint(Color tint, Color glow)
        {
            _block ??= new MaterialPropertyBlock();
            _body.Clear();
            GetComponentsInChildren(true, _body);
            foreach (Renderer renderer in _body)
            {
                if (renderer is SpriteRenderer || renderer is ParticleSystemRenderer || renderer == _ring) continue;

                renderer.GetPropertyBlock(_block);
                _block.SetColor(ColorId, tint);
                _block.SetColor(BaseColorId, tint);
                _block.SetColor(EmissionId, glow);
                renderer.SetPropertyBlock(_block);
            }
            PaintLimbs(_flashing ? tint : _color * 0.55f, _flashing ? glow : _color * 0.6f);
        }

        private void PaintLimbs(Color color, Color glow)
        {
            _block ??= new MaterialPropertyBlock();
            foreach (Limb limb in _limbs)
            {
                if (limb.Renderer == null) continue;
                limb.Renderer.GetPropertyBlock(_block, limb.Index);
                _block.SetColor(ColorId, color);
                _block.SetColor(BaseColorId, color);
                _block.SetColor(EmissionId, glow);
                limb.Renderer.SetPropertyBlock(_block, limb.Index);
            }
        }

        private void LateUpdate()
        {
            if (_player == null && !TryGetComponent(out _player)) return;
            if (_player.Object == null || !_player.Object.IsValid || _player.Health == null || _player.Health.Object == null) return;

            int hue = _player.Hue > 0 ? _player.Hue - 1 : _player.Seat % Hues.Count;
            bool frenzy = _player.InFrenzy;
            if (hue != _hue || _frenzy != frenzy)
            {
                _hue = hue;
                _frenzy = frenzy;
                _own = Hues.Of(hue);
                PaintLimbs(_color * 0.55f, _color * 0.6f);
                ShowRing(_own);
                if (!frenzy)
                {
                    Tint(Color.Lerp(Color.white, _color, 0.95f), _color * Glow());
                    if (_model != null) _model.localPosition = _modelAt;
                }
            }

            int health = _player.Health.CurrentHealth;
            if (health < _health) _flashUntil = Time.time + FlashSeconds;
            _health = health;
            bool flash = Time.time < _flashUntil;
            if (flash)
            {
                _flashing = true;
                bool white = Mathf.Repeat(Time.time, 0.1f) < 0.05f;
                Tint(white ? new Color(3f, 3f, 3f) : new Color(1f, 0.05f, 0.05f), white ? Color.white * 0.8f : new Color(0.7f, 0f, 0f));
            }
            else if (_flashing)
            {
                _flashing = false;
                Tint(Color.Lerp(Color.white, _color, 0.95f), _color * Glow());
            }

            if (frenzy)
            {
                Color wild = Color.HSVToRGB(Mathf.Repeat(Time.time * 2.5f, 1f), 1f, 1f);
                if (!flash) Tint(wild, wild * 0.5f);
                if (_model == null)
                {
                    var animator = GetComponentInChildren<Animator>();
                    if (animator != null && animator.transform != transform) { _model = animator.transform; _modelAt = _model.localPosition; }
                }
                if (_model != null) _model.localPosition = _modelAt + Random.insideUnitSphere * 0.12f;
            }

            Name();
        }

        private void Name()
        {
            if (_name == null)
            {
                _name = Label("Name " + _player.Seat);
                _shadow = Label("Name shadow " + _player.Seat);
                _shadow.color = new Color(0f, 0f, 0f, 0.9f);
            }
            bool show = _player.Health.IsAlive;
            if (_name.gameObject.activeSelf != show) { _name.gameObject.SetActive(show); _shadow.gameObject.SetActive(show); }
            if (!show) return;
            string text = _player.Nickname;
            if (_name.text != text) { _name.text = text; _shadow.text = text; }
            _name.color = Color.white;
            Camera view = Camera.main;
            Quaternion facing = view != null ? view.transform.rotation : Quaternion.Euler(60f, 0f, 0f);
            Vector3 at = transform.position + new Vector3(0f, 0.3f, -1.9f);
            _name.transform.SetPositionAndRotation(at, facing);
            _shadow.transform.SetPositionAndRotation(at + facing * new Vector3(0.09f, -0.09f, 0.05f), facing);
        }

        private static TextMesh Label(string name)
        {
            var mesh = new GameObject(name).AddComponent<TextMesh>();
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
            mesh.fontSize = 48;
            mesh.characterSize = 0.15f;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            return mesh;
        }

        private void OnDisable()
        {
            if (_name != null) Destroy(_name.gameObject);
            if (_shadow != null) Destroy(_shadow.gameObject);
        }

        private void ShowRing(Color color)
        {
            if (_ringSprite == null) return;

            if (_ring == null)
            {
                var go = new GameObject("TeamRing");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, RingHeight, 0f);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _ring = go.AddComponent<SpriteRenderer>();
                _ring.sprite = _ringSprite;
            }

            float scale = RingSize / _ringSprite.bounds.size.x;
            _ring.transform.localScale = new Vector3(scale, scale, 1f);
            _ring.color = new Color(color.r, color.g, color.b, 0.9f);
        }
    }
}
