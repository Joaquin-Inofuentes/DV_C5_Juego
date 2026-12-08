using UnityEngine;

namespace Redes.Views
{
    /// <summary>Additive camera shake. Whoever positions the camera adds <see cref="Offset"/> each frame.</summary>
    public static class CameraShake
    {
        private static float _endTime;
        private static float _duration = 1f;
        private static float _magnitude;

        public static Vector3 Offset
        {
            get
            {
                float remaining = _endTime - Time.time;
                if (remaining <= 0f) return Vector3.zero;

                return Random.insideUnitSphere * (_magnitude * remaining / _duration);
            }
        }

        public static void Trigger(float magnitude, float duration)
        {
            _magnitude = Mathf.Max(_magnitude * Mathf.Clamp01(_endTime - Time.time), magnitude);
            _duration = duration;
            _endTime = Time.time + duration;
        }
    }
}
