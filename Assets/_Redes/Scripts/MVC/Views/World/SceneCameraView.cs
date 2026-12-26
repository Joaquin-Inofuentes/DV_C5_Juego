using UnityEngine;

namespace Redes.Views
{
    /// <summary>En los menus la ciudad queda tapada: la camara solo limpia la pantalla y no dibuja nada.</summary>
    public static class SceneCameraView
    {
        private static readonly Color MenuColor = new Color(0.06f, 0.08f, 0.12f);
        private static Camera _camera;
        private static int _mask;
        private static CameraClearFlags _flags;
        private static Color _color;
        private static bool _hidden;

        public static void SetWorldVisible(bool visible)
        {
            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null) return;
                _mask = _camera.cullingMask; _flags = _camera.clearFlags; _color = _camera.backgroundColor; _hidden = false;
            }
            if (visible != _hidden) return;
            _hidden = !visible;
            _camera.cullingMask = visible ? _mask : 0;
            _camera.clearFlags = visible ? _flags : CameraClearFlags.SolidColor;
            _camera.backgroundColor = visible ? _color : MenuColor;
        }
    }
}
