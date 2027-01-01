using Redes.Core;
using Redes.Maps;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>La camara que sigue al soldado propio.</summary>
    public static class FollowCamera
    {
        private static float _baseView;

        public static void Follow(Vector3 at)
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            // En vertical (o casi cuadrada) entra muy poco a lo ancho: se aleja la camara, hasta el doble.
            if (_baseView <= 0f) _baseView = camera.orthographicSize;
            camera.orthographicSize = _baseView * Mathf.Clamp(1.33f / camera.aspect, 1f, 2f);
            if (MatchSetup.War && MapDirector.Instance != null)
            {
                // En MOBA y RTS la camara casi no se sale del mapa: sin media pantalla negra junto a la base.
                Vector3 c = MapDefs.Center(MapDirector.Instance.Id);
                float x = Mathf.Max(0f, MapDefs.HalfX + 1.4f - camera.orthographicSize * camera.aspect) + 6f;
                at.x = Mathf.Clamp(at.x, c.x - x, c.x + x);
                at.z = Mathf.Clamp(at.z, c.z - 6f * MapDefs.ScaleZ * 2f, c.z + 8f * MapDefs.ScaleZ * 1.5f);
            }
            camera.transform.position = at + new Vector3(0, 15f, -10f) + CameraShake.Offset;
            camera.transform.rotation = Quaternion.Euler(60f, 0, 0);
        }
    }
}
