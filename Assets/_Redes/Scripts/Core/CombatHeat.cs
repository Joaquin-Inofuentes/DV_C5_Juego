using UnityEngine;

namespace Redes.Core
{
    /// <summary>
    /// Cuanta accion hay cerca de quien juega: la suman los disparos, los golpes y las caidas, y se enfria sola.
    /// La musica la mira para pasar del tema tranquilo al de pelea.
    /// </summary>
    public static class CombatHeat
    {
        private const float Near = 24f, Enter = 1f, Leave = 0.15f, CoolPerSecond = 0.22f, Ceiling = 1.6f;

        private static float _heat, _at;
        private static bool _fighting;

        public static void Report(Vector3 where, Vector3 listener, float amount)
        {
            if ((where - listener).sqrMagnitude > Near * Near) return;
            Cool();
            _heat = Mathf.Min(Ceiling, _heat + amount);
        }

        public static bool Fighting
        {
            get
            {
                Cool();
                // Umbrales distintos para entrar y salir: la musica no salta de una a otra por un disparo suelto.
                if (_heat >= Enter) _fighting = true;
                else if (_heat <= Leave) _fighting = false;
                return _fighting;
            }
        }

        private static void Cool()
        {
            _heat = Mathf.Max(0f, _heat - (Time.unscaledTime - _at) * CoolPerSecond);
            _at = Time.unscaledTime;
        }

        public static void Reset() { _heat = 0f; _fighting = false; }
    }
}
