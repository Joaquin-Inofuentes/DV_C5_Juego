using System;

namespace Redes.Balance
{
    /// <summary>
    /// Las formas de onda de los sonidos hechos por codigo (C# puro: las usan UiSounds y las graficas).
    /// Suaves: ataque sin chasquido, graves y medios, sin la zona aspera de 2 a 5 kHz.
    /// </summary>
    public static class SoundShapes
    {
        private const float Pi = (float)Math.PI;

        /// <summary>El "uh-oh" de algo que no se puede: dos notas bajas que descienden.</summary>
        public static float[] Fail(int rate) => Render(rate, 0.34f, (t, phase) =>
        {
            bool second = t > 0.16f;
            float local = second ? t - 0.16f : t;
            phase[0] += (second ? 165f : 233f) / rate;
            float wave = Sin(phase[0] * Pi * 2f) + 0.25f * Sin(phase[0] * Pi * 4f);
            return wave * 0.3f * Clamp01(local * 60f) * Clamp01((0.16f - local) * 14f);
        });

        /// <summary>Punetazo: un golpe grave que cae de tono y un chasquido de ruido apagado.</summary>
        public static float[] Punch(int rate)
        {
            var noise = new Random(7);   // semilla fija: siempre suena igual
            return Render(rate, 0.18f, (t, phase) =>
            {
                phase[0] += (170f + (60f - 170f) * Clamp01(t / 0.12f)) / rate;
                phase[1] += 0.28f * ((float)noise.NextDouble() * 2f - 1f - phase[1]);   // ruido sin agudos
                float body = Sin(phase[0] * Pi * 2f) * Exp(-t * 26f);
                float slap = phase[1] * Exp(-t * 70f);
                return (body * 0.6f + slap * 0.4f) * Clamp01(t * 400f) * Clamp01((0.18f - t) * 60f);
            });
        }

        /// <summary>Cuchillada: un silbido corto y apagado que baja y termina en un golpe seco.</summary>
        public static float[] Stab(int rate)
        {
            var noise = new Random(11);
            return Render(rate, 0.2f, (t, phase) =>
            {
                float white = (float)noise.NextDouble() * 2f - 1f;
                phase[1] += (0.55f - 2.2f * Math.Min(t, 0.2f)) * (white - phase[1]);
                phase[0] += 110f / rate;
                float swish = phase[1] * Clamp01(t * 40f) * Exp(-t * 20f);
                float thud = t > 0.07f ? Sin(phase[0] * Pi * 2f) * Exp(-(t - 0.07f) * 40f) : 0f;
                return (swish * 0.5f + thud * 0.45f) * Clamp01((0.2f - t) * 60f);
            });
        }

        /// <summary>El tiro que termina el forcejeo: estampido de ruido y cuerpo grave.</summary>
        public static float[] Shot(int rate)
        {
            var noise = new Random(23);
            return Render(rate, 0.45f, (t, phase) =>
            {
                phase[1] += 0.4f * ((float)noise.NextDouble() * 2f - 1f - phase[1]);
                phase[0] += (150f - 100f * Clamp01(t / 0.2f)) / rate;
                return (phase[1] * Exp(-t * 16f) * 0.6f + Sin(phase[0] * Pi * 2f) * Exp(-t * 11f) * 0.5f) * Clamp01(t * 600f) * Clamp01((0.45f - t) * 30f);
            });
        }

        /// <summary>Subida de nivel de racha: tres notas que suben.</summary>
        public static float[] Spree(int rate) => Render(rate, 0.42f, (t, phase) =>
        {
            int note = Math.Min(2, (int)(t / 0.1f));
            float local = t - note * 0.1f;
            phase[0] += (note == 0 ? 523f : note == 1 ? 659f : 784f) / rate;
            float wave = Sin(phase[0] * Pi * 2f) + 0.2f * Sin(phase[0] * Pi * 4f);
            return wave * 0.22f * Clamp01(local * 120f) * Exp(-local * (note == 2 ? 9f : 16f)) * Clamp01((0.42f - t) * 30f);
        });

        /// <summary>Contador de puntos: un toque corto y blando.</summary>
        public static float[] Tick(int rate) => Notes(rate, 0.06f, 0.06f, 0.14f, 60f, 620f);
        /// <summary>Sube de nivel: cuatro notas alegres.</summary>
        public static float[] LevelUp(int rate) => Notes(rate, 0.62f, 0.11f, 0.2f, 9f, 392f, 523f, 659f, 784f);
        /// <summary>Sube en la tabla: dos notas hacia arriba.</summary>
        public static float[] RankUp(int rate) => Notes(rate, 0.3f, 0.1f, 0.2f, 14f, 440f, 660f);
        /// <summary>Baja en la tabla: dos notas hacia abajo, suaves.</summary>
        public static float[] RankDown(int rate) => Notes(rate, 0.34f, 0.12f, 0.18f, 12f, 330f, 247f);
        /// <summary>A la siguiente: un arpegio corto.</summary>
        public static float[] Go(int rate) => Notes(rate, 0.4f, 0.07f, 0.2f, 14f, 330f, 440f, 554f, 660f);

        private static float[] Notes(int rate, float seconds, float each, float volume, float decay, params float[] notes) => Render(rate, seconds, (t, phase) =>
        {
            int note = Math.Min(notes.Length - 1, (int)(t / each));
            float local = t - note * each;
            phase[0] += notes[note] / rate;
            float wave = Sin(phase[0] * Pi * 2f) + 0.2f * Sin(phase[0] * Pi * 4f);
            return wave * volume * Clamp01(local * 150f) * Exp(-local * (note == notes.Length - 1 ? decay * 0.6f : decay)) * Clamp01((seconds - t) * 40f);
        });

        private static float[] Render(int rate, float seconds, Func<float, float[], float> sample)
        {
            var samples = new float[(int)(rate * seconds)];
            var state = new float[2];
            for (int i = 0; i < samples.Length; i++) samples[i] = sample(i / (float)rate, state);
            return samples;
        }

        private static float Sin(float x) => (float)Math.Sin(x);
        private static float Exp(float x) => (float)Math.Exp(x);
        private static float Clamp01(float x) => Math.Max(0f, Math.Min(1f, x));
    }
}
