using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// Alinea el ciclo de correr con el desplazamiento. A velocidad 1 el pie apoyado retrocede a ~7.7 u/s (WalkProbe),
    /// asi que el clip se reproduce a velocidad/7.7. Una sola cifra para todo el ciclo: cambiarla en cada pie lo hacia renguear.
    /// </summary>
    public static class RunStride
    {
        private const float NaturalSpeed = 7.7f;
        private const float FirstContact = 0.15f, SecondContact = 0.63f;   // fase del ciclo en que apoya cada pie

        public static float Multiplier(float speed) => speed / NaturalSpeed;

        /// <summary>Que pie esta apoyado (0 o 1) en ese momento del ciclo.</summary>
        public static int Foot(float normalizedTime)
        {
            float phase = Mathf.Repeat(normalizedTime, 1f);
            return phase >= FirstContact && phase < SecondContact ? 0 : 1;
        }
    }
}
