using System.Collections.Generic;
using UnityEngine;
using Redes.Core;
using Redes.Maps;
using Redes.Player;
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

        private SpriteRenderer _ring;
        private MaterialPropertyBlock _block;
        private readonly List<Renderer> _body = new List<Renderer>();
        private NetworkPlayer _player;
        private TextMesh _name, _shadow;
        private Transform _model;
        private Vector3 _modelAt;
        private Color _color = Color.white, _own = Color.white;
        private int _hue = -1, _health;
        private float _flashUntil;
        private bool _flashing, _frenzy;
        private Redes.Art.ISoldierAnimator _rig;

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
            // El uniforme pinta casco, hombreras, munequeras y piernas; el resto usa los pasteles del soldado.
            _rig = Redes.Art.SoldierAnimators.Of(gameObject);
            _rig.Dress(_color.r > _color.b, seat);
            Tint(Color.white, Color.black);
            _hue = -1;   // LateUpdate vuelve a pintar el anillo con el color elegido
            ShowRing(_color);
        }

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
                ShowRing(_own);
                if (!frenzy)
                {
                    Tint(Color.white, Color.black);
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
                Tint(Color.white, Color.black);
            }

            if (frenzy)
            {
                Color wild = Color.HSVToRGB(Mathf.Repeat(Time.time * 2.5f, 1f), 1f, 1f);
                if (!flash) Tint(wild, wild * 0.5f);
                if (_model == null)
                {
                    var soldier = transform.Find("Soldier");
                    if (soldier != null) { _model = soldier; _modelAt = _model.localPosition; }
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
            // De noche, al rival que esta en la oscuridad no se le ve ni el nombre ni el anillo.
            NetworkPlayer local = PlayerRegistry.Local;
            bool rival = local != null && local != _player && (_player.Team == PlayerTeam.None || local.Team != _player.Team);
            bool hidden = rival && Redes.Art.LightRig.Seen(transform.position + Vector3.up) < 0.18f;
            if (_ring != null) _ring.enabled = !hidden;
            bool show = _player.Health.IsAlive && !hidden;
            if (_name.gameObject.activeSelf != show) { _name.gameObject.SetActive(show); _shadow.gameObject.SetActive(show); }
            if (!show) return;
            string text = _player.Nickname;
            if (_name.text != text) { _name.text = text; _shadow.text = text; }
            // Aliados (y uno mismo) en amarillo; enemigos en rojo.
            _name.color = rival ? new Color(1f, 0.22f, 0.18f) : new Color(1f, 0.86f, 0.1f);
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
            mesh.characterSize = 0.1f;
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
