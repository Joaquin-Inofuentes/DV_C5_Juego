using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Respuesta tactil de un boton: se hunde al tocar, rebota al soltar y crece al pasar el puntero.</summary>
    public class ButtonFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private Selectable _selectable;
        private Vector3 _base;
        private float _scale = 1f, _velocity, _target = 1f;
        private bool _hover;

        private void Awake() { _selectable = GetComponent<Selectable>(); _base = transform.localScale; }
        private void OnEnable() { _scale = _target = 1f; _velocity = 0f; _hover = false; }
        private void OnDisable() => transform.localScale = _base;

        private bool Usable => _selectable == null || _selectable.IsInteractable();

        public void OnPointerDown(PointerEventData e) { if (Usable) _target = 0.92f; }
        public void OnPointerUp(PointerEventData e) { _target = _hover ? 1.04f : 1f; _velocity = 2.2f; }
        public void OnPointerEnter(PointerEventData e) { _hover = true; if (Usable && !Application.isMobilePlatform) _target = 1.04f; }
        public void OnPointerExit(PointerEventData e) { _hover = false; _target = 1f; }

        private void Update()
        {
            if (Mathf.Abs(_scale - _target) < 0.001f && Mathf.Abs(_velocity) < 0.01f) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            _velocity += ((_target - _scale) * 420f - _velocity * 24f) * dt;   // resorte
            _scale += _velocity * dt;
            transform.localScale = _base * _scale;
        }
    }
}
