using System.Collections.Generic;
using UnityEngine;

namespace Redes.Views
{
    public enum Cue { Fail, Punch, Spree }

    /// <summary>
    /// Sonidos hechos por codigo, suaves (ataque sin chasquido, graves y medios, sin la zona aspera de 2 a 5 kHz).
    /// Para cambiar uno sin tocar codigo: poner un clip en Resources/Skins/Sounds/ con el nombre del Cue.
    /// </summary>
    public static class UiSounds
    {
        private static readonly Dictionary<Cue, AudioClip> Clips = new Dictionary<Cue, AudioClip>();
        private const int Rate = 22050;

        public static void Fail() => Play(Cue.Fail);
        public static void Punch() => Play(Cue.Punch);
        public static void Spree() => Play(Cue.Spree);

        public static void Play(Cue cue)
        {
            if (!Clips.TryGetValue(cue, out AudioClip clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>("Skins/Sounds/" + cue);
                if (clip == null) clip = cue == Cue.Punch ? MakePunch() : cue == Cue.Spree ? MakeSpree() : MakeFail();
                Clips[cue] = clip;
            }
            Sfx.Play(clip, cue == Cue.Punch ? 0.85f : 0.7f, null, cue == Cue.Punch ? 0.12f : 0f, true);
        }

        /// <summary>El "uh-oh" de algo que no se puede: dos notas bajas que descienden.</summary>
        private static AudioClip MakeFail() => Make("Fail", 0.34f, (t, phase) =>
        {
            bool second = t > 0.16f;
            float local = second ? t - 0.16f : t;
            phase[0] += (second ? 165f : 233f) / Rate;
            float wave = Mathf.Sin(phase[0] * Mathf.PI * 2f) + 0.25f * Mathf.Sin(phase[0] * Mathf.PI * 4f);
            return wave * 0.3f * Mathf.Clamp01(local * 60f) * Mathf.Clamp01((0.16f - local) * 14f);
        });

        /// <summary>Punetazo: un golpe grave que cae de tono y un chasquido de ruido apagado.</summary>
        private static AudioClip MakePunch() => Make("Punch", 0.18f, (t, phase) =>
        {
            phase[0] += Mathf.Lerp(170f, 60f, t / 0.12f) / Rate;
            phase[1] += 0.28f * (Random.value * 2f - 1f - phase[1]);   // ruido sin agudos
            float body = Mathf.Sin(phase[0] * Mathf.PI * 2f) * Mathf.Exp(-t * 26f);
            float slap = phase[1] * Mathf.Exp(-t * 70f);
            return (body * 0.6f + slap * 0.4f) * Mathf.Clamp01(t * 400f) * Mathf.Clamp01((0.18f - t) * 60f);
        });

        /// <summary>Subida de nivel de racha: tres notas que suben.</summary>
        private static AudioClip MakeSpree() => Make("Spree", 0.42f, (t, phase) =>
        {
            int note = Mathf.Min(2, (int)(t / 0.1f));
            float local = t - note * 0.1f;
            phase[0] += (note == 0 ? 523f : note == 1 ? 659f : 784f) / Rate;
            float wave = Mathf.Sin(phase[0] * Mathf.PI * 2f) + 0.2f * Mathf.Sin(phase[0] * Mathf.PI * 4f);
            return wave * 0.22f * Mathf.Clamp01(local * 120f) * Mathf.Exp(-local * (note == 2 ? 9f : 16f)) * Mathf.Clamp01((0.42f - t) * 30f);
        });

        private static AudioClip Make(string name, float seconds, System.Func<float, float[], float> sample)
        {
            var samples = new float[(int)(Rate * seconds)];
            var state = new float[2];
            for (int i = 0; i < samples.Length; i++) samples[i] = sample(i / (float)Rate, state);
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
