using System;

namespace Redes.Balance
{
    /// <summary>Reglas de mezcla: que hacer cuando suenan muchos sonidos a la vez.</summary>
    public static class AudioRules
    {
        public const float SameClipGap = 0.09f;      // el mismo sonido ajeno, como mucho uno cada 90 ms
        public const float QuietestVary = 0.84f;     // hasta -1,5 dB de variacion de volumen
        public const float Crowd = 0.25f;
        /// <summary>Volumen con el que entra un sonido ajeno si ya hay otros sonando.</summary>
        public static float EntryGain(int playing) => 1f / (float)Math.Sqrt(1f + Crowd * Math.Max(0, playing));
    }
}
