using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Pantalla en vertical: las vistas preguntan aca como acomodarse.</summary>
    public static class Tall
    {
        public static bool Now => Screen.height > Screen.width;
        public static Vector2 At(Vector2 wide, Vector2 tall) => Now ? tall : wide;
    }

    /// <summary>Cambia la medida de referencia del lienzo al girar el equipo: en vertical manda el ancho.</summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class OrientedScaler : MonoBehaviour
    {
        private CanvasScaler _scaler;
        private Vector2 _wide, _tall;
        private float _match;
        private CanvasScaler.ScreenMatchMode _mode;
        private bool _applied, _was;

        public static void Add(CanvasScaler scaler, Vector2 tall)
        {
            var oriented = scaler.gameObject.AddComponent<OrientedScaler>();
            oriented._scaler = scaler;
            oriented._wide = scaler.referenceResolution;
            oriented._match = scaler.matchWidthOrHeight;
            oriented._mode = scaler.screenMatchMode;
            oriented._tall = tall;
            oriented.Apply();
        }

        private void Update() => Apply();

        private void Apply()
        {
            bool tall = Tall.Now;
            if (_applied && tall == _was) return;
            _applied = true;
            _was = tall;
            _scaler.referenceResolution = tall ? _tall : _wide;
            _scaler.screenMatchMode = tall ? CanvasScaler.ScreenMatchMode.Expand : _mode;
            _scaler.matchWidthOrHeight = _match;
        }
    }
}
