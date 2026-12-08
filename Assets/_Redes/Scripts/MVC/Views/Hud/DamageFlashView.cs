using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Full-screen red flash shown to the local player when it takes damage.</summary>
    [RequireComponent(typeof(Image))]
    public class DamageFlashView : MonoBehaviour
    {
        private const float PeakAlpha = 0.45f;
        private const float FadeSeconds = 0.4f;

        private Image _image;
        private float _remaining;

        public static DamageFlashView Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _image = GetComponent<Image>();
            _image.raycastTarget = false;
            SetAlpha(0f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Flash()
        {
            _remaining = FadeSeconds;
            SetAlpha(PeakAlpha);
        }

        private void Update()
        {
            if (_remaining <= 0f) return;

            _remaining -= Time.unscaledDeltaTime;
            SetAlpha(PeakAlpha * Mathf.Clamp01(_remaining / FadeSeconds));
        }

        private void SetAlpha(float alpha)
        {
            Color color = _image.color;
            color.a = alpha;
            _image.color = color;
        }
    }
}
