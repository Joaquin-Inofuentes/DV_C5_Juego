using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// Keeps the UI readable on any aspect ratio: tall or narrow windows match the canvas to the width so nothing
    /// is cut at the sides, wide windows blend width and height.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class ResponsiveCanvasScaler : MonoBehaviour
    {
        private const float NarrowAspect = 1.25f;
        private const float WideBlend = 0.5f;

        private CanvasScaler _scaler;
        private Vector2Int _lastSize;
        private Vector2 _authored;

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
        }

        private void Update()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == _lastSize) return;

            _lastSize = size;
            Refresh(size.x, size.y);
        }

        public void Refresh(float width, float height)
        {
            if (_scaler == null) _scaler = GetComponent<CanvasScaler>();

            if (_authored == Vector2.zero) _authored = _scaler.referenceResolution;
            float aspect = height > 0f ? width / height : 1.78f;
            // En vertical la referencia se acuesta: con la apaisada todo quedaba diminuto.
            _scaler.referenceResolution = aspect < 1f ? new Vector2(_authored.y, _authored.x) : _authored;
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = aspect < NarrowAspect ? 0f : WideBlend;
        }
    }
}
