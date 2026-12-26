using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Un "golpe" de escala cada vez que cambia un texto del HUD (vida, balas, cuenta regresiva).</summary>
    [RequireComponent(typeof(Text))]
    public class TextPunchFx : MonoBehaviour
    {
        private const float Duration = 0.22f;
        private Text _text;
        private string _last;
        private Vector3 _base;
        private float _left;

        private void Awake() { _text = GetComponent<Text>(); _base = transform.localScale; _last = _text.text; }
        private void OnDisable() { transform.localScale = _base; _left = 0f; }

        private void LateUpdate()
        {
            if (!ReferenceEquals(_text.text, _last))
            {
                if (_text.text != _last) _left = Duration;
                _last = _text.text;
            }
            if (_left <= 0f) return;
            _left -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01(_left / Duration);
            transform.localScale = _base * (1f + 0.22f * t * t);
        }
    }
}
