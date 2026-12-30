using UnityEngine;

namespace Redes.Views
{
    /// <summary>Sonidos de interfaz hechos por codigo: cortos y suaves para no molestar al repetirse.</summary>
    public static class UiSounds
    {
        private static AudioClip _fail;

        /// <summary>El "uh-oh" de algo que no se puede: dos notas bajas que descienden.</summary>
        public static void Fail()
        {
            if (_fail == null)
            {
                const int rate = 22050;
                var samples = new float[(int)(rate * 0.34f)];
                float phase = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = i / (float)rate;
                    bool second = t > 0.16f;
                    float local = second ? t - 0.16f : t;
                    phase += (second ? 165f : 233f) / rate;
                    float wave = Mathf.Sin(phase * Mathf.PI * 2f) + 0.25f * Mathf.Sin(phase * Mathf.PI * 4f);
                    samples[i] = wave * 0.3f * Mathf.Clamp01(local * 60f) * Mathf.Clamp01((0.16f - local) * 14f);
                }
                _fail = AudioClip.Create("Fail", samples.Length, 1, rate, false);
                _fail.SetData(samples, 0);
            }
            Sfx.Play(_fail, 0.7f, null, 0f, true);
        }
    }
}
