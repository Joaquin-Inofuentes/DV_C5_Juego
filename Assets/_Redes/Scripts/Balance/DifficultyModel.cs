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
        public const float Lowest = 0.45f, Highest = 1.9f;
        public const float EasePerSecond = 0.06f, HardenPerSecond = 0.025f;   // aflojar sigue siendo mas rapido que apretar
        public const float DownPenalty = 0.15f, DownForget = 30f;
        public const float GoodRate = 8f, SkillGain = 0.04f, SkillTop = 0.5f, KillWindow = 30f;   // bajas por minuto y por persona
        // Dominio: pasar mucho rato sin caidos y con salud tambien aprieta, aunque se mate despacio.
        public const float MasteryAfter = 45f, MasteryRamp = 75f, MasteryTop = 0.3f;
        public const float FlawlessStep = 1.15f, DefeatStep = 0.8f;   // lo que se hereda a la partida siguiente
        public const float SmoothSeconds = 4f, GraceSeconds = 12f;
        public const float WaveSeconds = 40f, BuildSeconds = 24f, PeakSeconds = 4f;
        public const float PaceStart = 0.9f, PaceTop = 1.3f, PacePeak = 1.6f, PaceRest = 0.6f;
        public const float MinSpawnRate = 0.4f, MaxSpawnRate = 3f;

        private float _downs, _kills, _clean, _half = DefaultHalf, _start = 1f;

        public float Adjust { get; private set; } = 1f;
        public float Time { get; private set; }
        /// <summary>Vida media del equipo suavizada (-1 = todavia sin muestras).</summary>
        public float TeamHealth { get; private set; } = -1f;

        /// <param name="start">Donde quedo el ajuste la partida anterior: al que juega muy bien (o muy mal) no se lo hace empezar de cero.</param>
        public void Reset(float half = DefaultHalf, float start = 1f)
        {
            Adjust = _start = Clamp(start, Lowest, Highest);
            Time = 0f; _downs = _kills = _clean = 0f; TeamHealth = -1f; _half = Math.Max(1f, half);
        }

        public void Step(float delta, float elapsed, float teamHealth, int newDowns, int newKills = 0, int people = 1)
        {
            Time = elapsed;
            TeamHealth = TeamHealth < 0f ? teamHealth : TeamHealth + (teamHealth - TeamHealth) * (1f - (float)Math.Exp(-delta / SmoothSeconds));
            _downs = _downs * (float)Math.Exp(-delta / DownForget) + newDowns;
            _kills = _kills * (float)Math.Exp(-delta / KillWindow) + newKills;
            float rate = _kills * (60f / KillWindow) / Math.Max(1, people);
            _clean = newDowns > 0 || TeamHealth < ComfortHigh ? 0f : _clean + delta;
            float target = Clamp(Target(TeamHealth, _downs, rate) + Mastery(_clean), Lowest, Highest);
            if (elapsed < GraceSeconds) target = Math.Min(target, Math.Max(1f, _start));   // al empezar no se aprieta
            Adjust = target > Adjust ? Math.Min(target, Adjust + HardenPerSecond * delta) : Math.Max(target, Adjust - EasePerSecond * delta);
        }

        public static float Mastery(float cleanSeconds) => MasteryTop * Clamp((cleanSeconds - MasteryAfter) / MasteryRamp, 0f, 1f);

        /// <summary>
        /// Con que ajuste conviene empezar la proxima: mas arriba tras ganar sin caer, mas abajo tras perder
        /// (asi el que se traba en un nivel lo encuentra mas facil y al que le sobra, no).
        /// </summary>
        public static float Inherit(float adjust, bool won, int deaths) =>
            Clamp(!won ? Math.Min(adjust, 1f) * DefeatStep : deaths == 0 ? Math.Max(adjust, 1f) * FlawlessStep : adjust, Lowest, 1.6f);

        public static float Target(float health, float downs, float killsPerMinute = 0f) =>
            Clamp(1f + GainUp * Math.Max(0f, health - ComfortHigh) - GainDown * Math.Max(0f, ComfortLow - health) - DownPenalty * downs
                  // matar muy rapido sin caer es jugar muy bien: se aprieta de verdad
                  + Math.Min(SkillTop, SkillGain * Math.Max(0f, killsPerMinute - GoodRate)) * (downs < 0.5f ? 1f : 0.3f), Lowest, Highest);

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

        public float EnemyHealth => (1f + 0.6f * P) * (1f + 0.7f * (Adjust - 1f));
        public float EnemySpeed => (1f + 0.2f * P) * (1f + 0.15f * (Adjust - 1f));
        public float EnemyDamage => (1f - 0.3f * P) * Adjust;
        public float EnemyCount => (1f + 0.8f * P) * Adjust;
        public float WaveSize => (float)Math.Sqrt(EnemyCount);
        public float SpawnRate(float sinceWave) => Clamp(EnemyCount * Pace(sinceWave), MinSpawnRate, MaxSpawnRate);
        public float BotSkill => Clamp((0.85f + 0.3f * P) * Adjust, 0.45f, 1.8f);

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
