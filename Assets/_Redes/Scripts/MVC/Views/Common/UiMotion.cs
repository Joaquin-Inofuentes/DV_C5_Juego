using System;
using System.Collections;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Curvas y animaciones de UI. Usa tiempo sin escala y nunca bloquea la entrada.</summary>
    public static class UiMotion
    {
        public static float OutBack(float t) { const float s = 1.7f; t -= 1f; return t * t * ((s + 1f) * t + s) + 1f; }
        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }

        public static IEnumerator Run(float seconds, Action<float> apply)
        {
            float t = 0f;
            while (t < seconds)
            {
                apply(t / seconds);
                yield return null;
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // tras un tiron la animacion sigue, no salta al final
            }
            apply(1f);
        }
    }
}
