using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Redes.Player;

namespace Redes.Views
{
    /// <summary>
    /// MVC - VIEW. Radial teleport cooldown. Reads CooldownProgress from PlayerTeleport (model),
    /// listens to OnTeleport for the "used" animation and never runs game logic.
    /// Yellow = ready, blue = charging, green = use animation. On teleport the player shrinks and grows back.
    /// </summary>
    public class TeleportCooldownView : MonoBehaviour
    {
        [Header("UI Refs")]
        [SerializeField] private Image _radialImage;
        [SerializeField] private Text  _labelText;

        [Header("Model Refs")]
        [SerializeField] private PlayerTeleport  _teleport;
        [SerializeField] private PlayerEventBus  _eventBus;

        private static readonly Color ColorReady    = new Color(1.00f, 0.88f, 0.00f, 1f);
        private static readonly Color ColorCharging = new Color(0.10f, 0.55f, 1.00f, 1f);
        private static readonly Color ColorUsed     = new Color(0.20f, 1.00f, 0.45f, 1f);

        private Coroutine _useAnimCoroutine;
        private Coroutine _scaleAnimCoroutine;
        private Transform _playerTransform;
        private Vector3   _playerOriginalScale;

        private const float USE_ANIM_DURATION   = 0.45f;
        private const float SCALE_SHRINK_TIME    = 0.20f;
        private const float SCALE_GROW_TIME      = 0.25f;

        private void OnEnable()
        {
            if (_eventBus != null)
                _eventBus.OnTeleport += HandleTeleportUsed;
        }

        private void OnDisable()
        {
            if (_eventBus != null)
                _eventBus.OnTeleport -= HandleTeleportUsed;
        }

        private void Update()
        {
            if (Redes.Photon.TouchSticks.Active)   // en tactil solo hay dos sticks: sin icono de teletransporte
            {
                // Este componente vive en el HUD: se apagan solo sus graficos, no el objeto entero.
                if (_radialImage != null)
                {
                    var icon = _radialImage.transform.parent != null && _radialImage.transform.parent != transform
                        ? _radialImage.transform.parent : _radialImage.transform;
                    icon.gameObject.SetActive(false);
                }
                if (_labelText != null) _labelText.gameObject.SetActive(false);
                enabled = false;
                return;
            }
            if (_teleport == null || _radialImage == null) return;

            float progress = _teleport.CooldownProgress;

            // Do not overwrite the green use animation.
            if (_useAnimCoroutine != null) return;

            _radialImage.fillAmount = progress;

            bool isReady = progress >= 0.999f;
            _radialImage.color = isReady ? ColorReady : ColorCharging;

            if (_labelText != null)
            {
                if (isReady)
                {
                    _labelText.text = "TELETRANSP.\n[ESPACIO]";
                    _labelText.color = Color.white;
                }
                else
                {
                    float remaining = (1f - progress) * Core.GameConstants.TELEPORT_COOLDOWN;
                    _labelText.text = $"TELETRANSP.\n{Mathf.CeilToInt(remaining)}s";
                    _labelText.color = new Color(0.7f, 0.85f, 1f);
                }
            }
        }

        /// <summary>Called by the player controller when this view is bound to the local player.</summary>
        public void Bind(PlayerTeleport teleport, PlayerEventBus eventBus, Transform playerRoot)
        {
            if (_eventBus != null)
                _eventBus.OnTeleport -= HandleTeleportUsed;

            _teleport        = teleport;
            _eventBus        = eventBus;
            _playerTransform = playerRoot;

            if (_playerTransform != null)
                _playerOriginalScale = _playerTransform.localScale;

            if (_eventBus != null)
                _eventBus.OnTeleport += HandleTeleportUsed;
        }

        private void HandleTeleportUsed(Vector3 origin, Vector3 destination)
        {
            if (!isActiveAndEnabled) return;

            if (_useAnimCoroutine != null)
                StopCoroutine(_useAnimCoroutine);
            _useAnimCoroutine = StartCoroutine(UseAnimCoroutine());

            if (_playerTransform != null)
            {
                if (_scaleAnimCoroutine != null)
                    StopCoroutine(_scaleAnimCoroutine);
                _scaleAnimCoroutine = StartCoroutine(PlayerScaleCoroutine());
            }
        }

        /// <summary>Green radial pulse: scales 1 to 1.3 and back over USE_ANIM_DURATION.</summary>
        private IEnumerator UseAnimCoroutine()
        {
            if (_radialImage == null) { _useAnimCoroutine = null; yield break; }

            _radialImage.color      = ColorUsed;
            _radialImage.fillAmount = 1f;

            float half    = USE_ANIM_DURATION * 0.5f;
            float elapsed = 0f;

            Vector3 baseScale = _radialImage.rectTransform.localScale;
            while (elapsed < half)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / half;
                float s = Mathf.Lerp(1f, 1.3f, t);
                _radialImage.rectTransform.localScale = baseScale * s;
                yield return null;
            }

            elapsed = 0f;

            while (elapsed < half)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / half;
                float s = Mathf.Lerp(1.3f, 1f, t);
                _radialImage.rectTransform.localScale = baseScale * s;
                yield return null;
            }

            _radialImage.rectTransform.localScale = baseScale;
            _useAnimCoroutine = null;
        }

        /// <summary>Shrinks the player to 0.3x then grows back to the original scale.</summary>
        private IEnumerator PlayerScaleCoroutine()
        {
            if (_playerTransform == null) { _scaleAnimCoroutine = null; yield break; }

            Vector3 originalScale = _playerOriginalScale;
            Vector3 shrunkScale   = originalScale * 0.3f;

            float elapsed = 0f;

            Vector3 startScale = _playerTransform.localScale;
            while (elapsed < SCALE_SHRINK_TIME)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / SCALE_SHRINK_TIME;
                _playerTransform.localScale = Vector3.Lerp(startScale, shrunkScale, t);
                yield return null;
            }
            _playerTransform.localScale = shrunkScale;

            elapsed = 0f;

            while (elapsed < SCALE_GROW_TIME)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / SCALE_GROW_TIME;
                _playerTransform.localScale = Vector3.Lerp(shrunkScale, originalScale, t);
                yield return null;
            }
            _playerTransform.localScale = originalScale;
            _scaleAnimCoroutine = null;
        }
    }
}
