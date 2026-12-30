using System;

namespace Redes.Balance
{
    /// <summary>
    /// Modelo de dificultad (MVC: modelo puro, sin Unity; las graficas de Docs salen de este mismo archivo).
    /// Dos capas: un progreso que sube despacio con el tiempo y un ajuste segun como esta el equipo.
    /// Referencias y curvas en Docs/DIFICULTAD.md.
    /// </summary>
    public class DifficultyModel
    {
        public const float ProgressSeconds = 240f;      // en 4 minutos se recorre el 63 % del camino
        public const float Comfort = 0.6f;              // con el equipo al 60 % de vida no se ajusta nada
        public const float Gain = 0.75f, Lowest = 0.65f, Highest = 1.3f;
        public const float EasePerSecond = 0.08f, HardenPerSecond = 0.02f;   // aflojar rapido, apretar despacio
        public const float DownPenalty = 0.08f, DownForget = 20f;
        public const float WaveSeconds = 90f;

        private float _downs;

        /// <summary>Multiplicador del ajuste dinamico (1 = sin ajuste).</summary>
        public float Adjust { get; private set; } = 1f;
        public float Time { get; private set; }

        public void Reset() { Adjust = 1f; Time = 0f; _downs = 0f; }

        /// <param name="teamHealth">Vida media del equipo de 0 a 1; un caido cuenta como 0.</param>
        public void Step(float delta, float elapsed, float teamHealth, int newDowns)
        {
            Time = elapsed;
            _downs = _downs * (float)Math.Exp(-delta / DownForget) + newDowns;
            float target = Clamp(1f + (teamHealth - Comfort) * Gain - _downs * DownPenalty, Lowest, Highest);
            Adjust = target > Adjust ? Math.Min(target, Adjust + HardenPerSecond * delta) : Math.Max(target, Adjust - EasePerSecond * delta);
        }

        public static float Progress(float seconds) => 1f - (float)Math.Exp(-Math.Max(0f, seconds) / ProgressSeconds);

        /// <summary>Ritmo de la horda: sube, hace pico y deja respirar, una y otra vez.</summary>
        public static float Pace(float seconds)
        {
            float into = seconds % WaveSeconds / WaveSeconds;
            if (into < 0.57f) return 0.85f + into / 0.57f * 0.35f;   // acumular (~51 s)
            if (into < 0.63f) return 1.2f;                           // pico (~5 s)
            return 0.6f;                                             // respiro (~33 s)
        }

        // Con el tiempo: mas vida, mas rapidos, pegan menos y son mas.
        public float EnemyHealth => (1f + 0.9f * Progress(Time)) * Adjust;
        public float EnemySpeed => (1f + 0.3f * Progress(Time)) * (float)Math.Sqrt(Adjust);
        public float EnemyDamage => (1f - 0.35f * Progress(Time)) * Adjust;
        public float EnemyCount => (1f + Progress(Time)) * Adjust;
        /// <summary>Punteria y reflejos de los bots rivales.</summary>
        public float BotSkill => Clamp((0.85f + 0.3f * Progress(Time)) * Adjust, 0.5f, 1.45f);

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
