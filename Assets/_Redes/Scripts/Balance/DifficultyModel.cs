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
        public const float DefaultHalf = 240f;                 // a este tiempo se lleva la mitad del camino
        public const float ComfortLow = 0.6f, ComfortHigh = 0.8f;   // entre 60 % y 80 % de vida no se toca nada
        public const float GainUp = 0.75f, GainDown = 0.6f;
        public const float Lowest = 0.7f, Highest = 1.15f;
        public const float EasePerSecond = 0.03f, HardenPerSecond = 0.005f;   // aflojar 6 veces mas rapido que apretar
        public const float DownPenalty = 0.05f, DownForget = 20f;
        public const float SmoothSeconds = 4f, GraceSeconds = 30f;
        public const float WaveSeconds = 40f, BuildSeconds = 24f, PeakSeconds = 4f;
        public const float PaceStart = 0.9f, PaceTop = 1.3f, PacePeak = 1.6f, PaceRest = 0.6f;
        public const float MinSpawnRate = 0.4f, MaxSpawnRate = 3f;

        private float _downs, _half = DefaultHalf;

        public float Adjust { get; private set; } = 1f;
        public float Time { get; private set; }
        /// <summary>Vida media del equipo suavizada (-1 = todavia sin muestras).</summary>
        public float TeamHealth { get; private set; } = -1f;

        public void Reset(float half = DefaultHalf) { Adjust = 1f; Time = 0f; _downs = 0f; TeamHealth = -1f; _half = Math.Max(1f, half); }

        public void Step(float delta, float elapsed, float teamHealth, int newDowns)
        {
            Time = elapsed;
            TeamHealth = TeamHealth < 0f ? teamHealth : TeamHealth + (teamHealth - TeamHealth) * (1f - (float)Math.Exp(-delta / SmoothSeconds));
            _downs = _downs * (float)Math.Exp(-delta / DownForget) + newDowns;
            float target = Target(TeamHealth, _downs);
            if (elapsed < GraceSeconds) target = Math.Min(target, 1f);   // al empezar no se aprieta
            Adjust = target > Adjust ? Math.Min(target, Adjust + HardenPerSecond * delta) : Math.Max(target, Adjust - EasePerSecond * delta);
        }

        public static float Target(float health, float downs) =>
            Clamp(1f + GainUp * Math.Max(0f, health - ComfortHigh) - GainDown * Math.Max(0f, ComfortLow - health) - DownPenalty * downs, Lowest, Highest);

        /// <summary>Arranca despacio, acelera a mitad de camino y nunca deja de subir (pero no pasa de 1).</summary>
        public static float Progress(float seconds, float half)
        {
            float x = Math.Max(0f, seconds) / half;
            return x * x / (1f + x * x);
        }

        /// <summary>Ritmo dentro de la oleada: sube, pico corto, respiro. La media del ciclo es exactamente 1.</summary>
        public static float Pace(float sinceWave)
        {
            float into = Math.Max(0f, sinceWave) % WaveSeconds;
            if (into < BuildSeconds) return PaceStart + (PaceTop - PaceStart) * into / BuildSeconds;
            if (into < BuildSeconds + PeakSeconds) return PacePeak;
            return PaceRest;
        }

        private float P => Progress(Time, _half);

        public float EnemyHealth => (1f + 0.6f * P) * (1f + 0.5f * (Adjust - 1f));
        public float EnemySpeed => 1f + 0.2f * P;                         // el ajuste no toca la velocidad
        public float EnemyDamage => (1f - 0.3f * P) * Math.Min(1f, Adjust);   // nunca pegan mas que al empezar
        public float EnemyCount => (1f + 0.8f * P) * Adjust;
        public float WaveSize => (float)Math.Sqrt(EnemyCount);
        public float SpawnRate(float sinceWave) => Clamp(EnemyCount * Pace(sinceWave), MinSpawnRate, MaxSpawnRate);
        public float BotSkill => Clamp((0.85f + 0.3f * P) * Adjust, 0.6f, 1.35f);

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
