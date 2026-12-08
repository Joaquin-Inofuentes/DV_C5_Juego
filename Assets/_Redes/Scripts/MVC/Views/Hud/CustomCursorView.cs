using UnityEngine;
using UnityEngine.UI;
using Redes.Player;
using Fusion;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>
    /// MVC - VIEW. Replaces the system cursor while a match is being played: shoot rebound,
    /// hit tint, radial reload indicator. Hidden outside the game window and outside the Playing phase.
    /// </summary>
    public class CustomCursorView : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerEventBus _eventBus;
        [SerializeField] private GameEventBus _globalEventBus;
        
        [Header("Cursor Sprites")]
        [SerializeField] private Sprite _cursorBase;
        [SerializeField] private Sprite _cursorShoot;
        [SerializeField] private Sprite _cursorHit;
        [SerializeField] private Sprite _cursorReload;

        [Header("Cursor Settings")]
        public float CursorSize = 96f;

        private Canvas _canvas;
        private RectTransform _cursorRect;
        private Image _cursorImage;
        private Image _reloadProgressImage;

        private const float HitDuration = 0.2f;
        private const float HitStartScale = 1.4f;
        private const float ShootStartScale = 1.5f;
        private const float TeleportStartScale = 2.0f;

        private Redes.Controllers.GameFlowController _flow;
        private Redes.Models.GameStateModel _flowModel;
        private static System.Reflection.FieldInfo _modelField;
        private bool _offlineTesterPresent;
        private float _nextLookupTime;
        private float _nextBindTime;

        private float _reloadTimer;
        private float _reloadDuration = 1.5f;
        private bool _isReloading;
        private float _shootReboundScale = 1f;
        private float _hitScale = 1f;
        private bool _isHitting;
        private float _hitTimer;

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();
            
            GameObject cursorGo = new GameObject("CustomCursor", typeof(RectTransform));
            cursorGo.transform.SetParent(transform, false);
            _cursorRect = cursorGo.GetComponent<RectTransform>();
            _cursorRect.sizeDelta = new Vector2(CursorSize, CursorSize);
            _cursorRect.pivot = new Vector2(0.5f, 0.5f);
            
            _cursorImage = cursorGo.AddComponent<Image>();
            _cursorBase = _cursorBase != null ? _cursorBase : LoadEditorFallbackSprite();
            _cursorImage.sprite = _cursorBase;
            _cursorImage.raycastTarget = false;

            // Create reloading radial sub-image
            GameObject reloadGo = new GameObject("RadialProgress", typeof(RectTransform));
            reloadGo.transform.SetParent(cursorGo.transform, false);
            var reloadRect = reloadGo.GetComponent<RectTransform>();
            reloadRect.anchorMin = Vector2.zero;
            reloadRect.anchorMax = Vector2.one;
            reloadRect.sizeDelta = Vector2.zero;

            _reloadProgressImage = reloadGo.AddComponent<Image>();
            _cursorReload = _cursorReload != null ? _cursorReload : LoadEditorFallbackSprite();
            _reloadProgressImage.sprite = _cursorReload;
            _reloadProgressImage.type = Image.Type.Filled;
            _reloadProgressImage.fillMethod = Image.FillMethod.Radial360;
            _reloadProgressImage.fillOrigin = (int)Image.Origin360.Top;
            _reloadProgressImage.fillClockwise = true;
            _reloadProgressImage.color = Color.yellow;
            _reloadProgressImage.raycastTarget = false;
            _reloadProgressImage.gameObject.SetActive(false);
        }

        private static Sprite LoadEditorFallbackSprite()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
#else
            return null;
#endif
        }

        private void OnEnable()
        {
            TryBindLocalPlayer();
            if (_globalEventBus != null)
            {
                _globalEventBus.OnPlayerTookDamage += HandleGlobalPlayerTookDamage;
            }
            Cursor.visible   = false;
            Cursor.lockState = CursorLockMode.None;
        }

        private void OnDisable()
        {
            UnbindEventBus();
            if (_globalEventBus != null)
            {
                _globalEventBus.OnPlayerTookDamage -= HandleGlobalPlayerTookDamage;
            }
            Cursor.visible   = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private void HandleGlobalPlayerTookDamage(PlayerRef victim, int newHealth, PlayerRef attacker)
        {
            if (_eventBus == null) return;
            var np = _eventBus.GetComponent<Redes.Player.NetworkPlayer>();
            if (np != null && np.Object != null && np.Object.IsValid && attacker == np.Object.InputAuthority)
            {
                TriggerHit();
            }
        }

        private void TryBindLocalPlayer()
        {
            if (_eventBus != null || Time.unscaledTime < _nextBindTime) return;
            _nextBindTime = Time.unscaledTime + 0.5f;

            var netPlayers = FindObjectsByType<Redes.Player.NetworkPlayer>(FindObjectsSortMode.None);
            foreach (var np in netPlayers)
            {
                if (np.Object != null && np.Object.IsValid && np.Object.HasInputAuthority)
                {
                    _eventBus = np.GetComponent<PlayerEventBus>();
                    break;
                }
            }

            // Offline test harness has no NetworkPlayer.
            if (_eventBus == null)
            {
                var tester = FindFirstObjectByType<Redes.Test.OfflinePlayerTester>();
                if (tester != null)
                {
                    _eventBus = tester.GetComponent<PlayerEventBus>();
                }
            }

            if (_eventBus != null)
            {
                _eventBus.OnShoot       += HandleShoot;
                _eventBus.OnReload      += HandleReload;
                _eventBus.OnAmmoChanged += HandleAmmoChanged;
                _eventBus.OnTookDamage  += HandleTookDamage;
                _eventBus.OnTeleport    += HandleTeleport;
            }
        }

        private void UnbindEventBus()
        {
            if (_eventBus != null)
            {
                _eventBus.OnShoot       -= HandleShoot;
                _eventBus.OnReload      -= HandleReload;
                _eventBus.OnAmmoChanged -= HandleAmmoChanged;
                _eventBus.OnTookDamage  -= HandleTookDamage;
                _eventBus.OnTeleport    -= HandleTeleport;
                _eventBus = null;
            }
        }

        /// <summary>Flashes the hit cursor (called when the local player's shot lands).</summary>
        public void TriggerHit()
        {
            _isHitting = true;
            _hitTimer = HitDuration;
            _hitScale = HitStartScale;
            RedesLog.Info(RedesLog.COMBAT, "Cursor hit marker shown");
        }

        private void HandleShoot(float speed)
        {
            if (!_isReloading)
            {
                _shootReboundScale = ShootStartScale;
            }
        }

        private void HandleReload()
        {
            _isReloading = true;
            _reloadTimer = _reloadDuration;
            if (_reloadProgressImage != null)
            {
                _reloadProgressImage.gameObject.SetActive(true);
                _reloadProgressImage.fillAmount = 1f;
            }
        }

        private void HandleAmmoChanged(int currentAmmo, int maxAmmo)
        {
            if (currentAmmo != maxAmmo || !_isReloading) return;
            _isReloading = false;
            if (_reloadProgressImage != null)
            {
                _reloadProgressImage.gameObject.SetActive(false);
            }
        }

        private void HandleTookDamage(int attackerId, GameObject bullet)
        {
            _isHitting = true;
            _hitTimer  = HitDuration;
            _hitScale  = HitStartScale;
        }

        private void HandleTeleport(Vector3 origin, Vector3 destination)
        {
            _shootReboundScale = TeleportStartScale;
        }

        private bool IsMatchPlaying()
        {
            if (_flow == null && Time.unscaledTime >= _nextLookupTime)
            {
                _flowModel = null;
                _nextLookupTime = Time.unscaledTime + 0.5f;
                _flow = FindFirstObjectByType<Redes.Controllers.GameFlowController>();
                _offlineTesterPresent = _flow == null && FindFirstObjectByType<Redes.Test.OfflinePlayerTester>() != null;
                if (_flow != null)
                {
                    // GameFlowController exposes no phase accessor; read its private model once.
                    _modelField ??= typeof(Redes.Controllers.GameFlowController).GetField("_model", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    _flowModel = _modelField?.GetValue(_flow) as Redes.Models.GameStateModel;
                }
            }

            if (_flow != null && _flowModel != null) return _flowModel.Phase == Redes.Core.GamePhase.Playing;
            return _flow == null && _offlineTesterPresent;
        }

        private void Update()
        {
            TryBindLocalPlayer();

            bool isPlaying = IsMatchPlaying();

            if (!isPlaying)
            {
                _cursorImage.enabled = false;
                if (_reloadProgressImage != null) _reloadProgressImage.enabled = false;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                return;
            }

            Cursor.visible = false;

            Vector3 mousePos = Input.mousePosition;
            bool insideWindow = mousePos.x >= 0 && mousePos.x <= Screen.width &&
                                mousePos.y >= 0 && mousePos.y <= Screen.height;

            if (insideWindow)
            {
                _cursorImage.enabled = true;
                if (_isReloading && _reloadProgressImage != null)
                    _reloadProgressImage.enabled = true;
            }
            else
            {
                _cursorImage.enabled = false;
                if (_reloadProgressImage != null)
                    _reloadProgressImage.enabled = false;
                return;
            }

            if (_cursorRect != null)
            {
                _cursorRect.sizeDelta = new Vector2(CursorSize, CursorSize);
            }

            Vector2 localPoint;
            RectTransform canvasRect = _canvas.GetComponent<RectTransform>();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                mousePos,
                _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera,
                out localPoint
            );

            if (_cursorRect != null)
            {
                _cursorRect.anchoredPosition = localPoint;
            }

            if (_isReloading)
            {
                _reloadTimer -= Time.deltaTime;
                if (_reloadTimer <= 0f)
                {
                    _reloadTimer = 0f;
                    _isReloading = false;
                    _reloadProgressImage.gameObject.SetActive(false);
                }
                else if (_reloadProgressImage != null)
                {
                    _reloadProgressImage.fillAmount = 1f - (_reloadTimer / _reloadDuration);
                }
            }

            if (_isHitting)
            {
                _hitTimer -= Time.deltaTime;
                if (_hitTimer <= 0f)
                {
                    _isHitting = false;
                }
            }

            // Priority: Hit > Reload > Shoot (momentary) > Base.
            if (_isHitting)
            {
                _cursorImage.sprite = _cursorHit;
                _cursorImage.color = Color.red;
                _hitScale = Mathf.MoveTowards(_hitScale, 1.0f, Time.deltaTime * 3f);
                _cursorRect.localScale = Vector3.one * _hitScale;
            }
            else if (_isReloading)
            {
                _cursorImage.sprite = _cursorBase;
                _cursorImage.color = Color.yellow;
                _cursorRect.localScale = Vector3.one;
            }
            else if (_shootReboundScale > 1f)
            {
                _cursorImage.sprite = _cursorShoot;
                _cursorImage.color = new Color(1f, 0.6f, 0f);
                _shootReboundScale = Mathf.MoveTowards(_shootReboundScale, 1f, Time.deltaTime * 5f);
                _cursorRect.localScale = Vector3.one * _shootReboundScale;
            }
            else
            {
                _cursorImage.sprite = _cursorBase;
                _cursorImage.color = Color.white;
                _cursorRect.localScale = Vector3.one;
            }
        }
    }
}
