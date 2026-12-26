using UnityEngine;

namespace Redes.Views
{
    /// <summary>Entrada de una pantalla o cartel: aparece con fundido y un leve rebote cada vez que se activa.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class PanelFx : MonoBehaviour
    {
        public float Duration = 0.26f;
        public float FromScale = 0.92f;

        private CanvasGroup _group;
        private Vector3 _base;

        private void Awake() { _group = GetComponent<CanvasGroup>(); _base = transform.localScale; }

        private void OnEnable()
        {
            if (_group == null) Awake();
            StartCoroutine(UiMotion.Run(Duration, t =>
            {
                _group.alpha = UiMotion.OutCubic(t);
                transform.localScale = _base * Mathf.LerpUnclamped(FromScale, 1f, UiMotion.OutBack(t));
            }));
        }

        private void OnDisable() { _group.alpha = 1f; transform.localScale = _base; }
    }
}
