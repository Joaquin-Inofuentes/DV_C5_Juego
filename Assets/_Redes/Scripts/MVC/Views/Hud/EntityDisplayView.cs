using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// MVC - VIEW. One world-anchored overlay element: health bar, nickname and reload fill.
    /// </summary>
    public class EntityDisplayView : MonoBehaviour
    {
        [SerializeField] private Slider _healthSlider;
        [SerializeField] private Text _nicknameText;
        [SerializeField] private Image _reloadFillImage;
        [SerializeField] private GameObject _reloadArea;

        public void SetHealth(float progress)
        {
            if (_healthSlider != null)
            {
                _healthSlider.value = Mathf.Clamp01(progress);
            }
        }

        public void SetNickname(string nickname)
        {
            if (_nicknameText != null)
            {
                _nicknameText.text = nickname;
            }
        }

        [Header("Positioning")]
        public float YOffset = -120f;
        public float XOffset = 0f;

        public void SetPosition(Vector2 screenPos)
        {
            float yOffset = YOffset * Screen.height / 1080f;   // el mismo lugar relativo en cualquier pantalla
            var rect = transform as RectTransform;
            if (rect != null)
            {
                rect.position = new Vector3(screenPos.x + XOffset, screenPos.y + yOffset, 0f);
            }
            else
            {
                transform.position = new Vector3(screenPos.x + XOffset, screenPos.y + yOffset, 0f);
            }
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }

        public void SetReloadProgress(float progress, bool isReloading)
        {
            if (_reloadArea != null && _reloadArea.activeSelf != isReloading)
            {
                _reloadArea.SetActive(isReloading);
            }

            if (isReloading && _reloadFillImage != null)
            {
                _reloadFillImage.fillAmount = Mathf.Clamp01(progress);
            }
        }
    }
}
