using Redes.Balance;
using UnityEngine;
using UnityEngine.Audio;

namespace Redes.Views
{
    /// <summary>
    /// Efectos de sonido 2D en unas pocas fuentes reutilizadas: sin crear un GameObject por disparo
    /// (PlayClipAtPoint) ni recalcular audio 3D en cada frame. Cada sonido tiene su fuente porque el tono es de la
    /// fuente: en una compartida, el disparo nuevo le cambiaba el tono al que todavia estaba sonando.
    /// </summary>
    public static class Sfx
    {
        private const int Voices = 12, OwnVoices = 4;   // las ultimas quedan para uno mismo
        private static readonly System.Collections.Generic.List<AudioSource> Pool = new System.Collections.Generic.List<AudioSource>();

        private static readonly System.Collections.Generic.Dictionary<AudioClip, float> Last = new System.Collections.Generic.Dictionary<AudioClip, float>();

        /// <summary>El mismo sonido apilado no se distingue y cada copia cuesta: se deja pasar uno cada tanto.</summary>
        private static bool Allow(AudioClip clip, bool own)
        {
            float now = Time.unscaledTime;
            if (!own && Last.TryGetValue(clip, out float at) && now - at < AudioRules.SameClipGap) return false;
            Last[clip] = now;
            return true;
        }

        /// <param name="vary">Cuanto cambia el tono cada vez, para que la repeticion no canse.</param>
        /// <param name="own">Sonido propio: nunca lo tapa el mismo sonido de otro.</param>
        public static void Play(AudioClip clip, float volume = 1f, AudioMixerGroup group = null, float vary = 0f, bool own = false, float tone = 1f, AudioClip same = null)
        {
            if (clip == null || !Allow(same != null ? same : clip, own)) return;
            AudioSource source = Free(own ? Voices + OwnVoices : Voices);
            if (source == null) return;
            source.clip = clip;
            // Tambien el volumen cambia un poco (hasta -1,5 dB): dos golpes seguidos no suenan calcados.
            source.volume = vary > 0f ? volume * Random.Range(AudioRules.QuietestVary, 1f) : volume;
            // Cuantos mas sonidos a la vez, mas bajo entra cada uno: la suma no satura ni lastima.
            if (!own)
            {
                int playing = 0;
                for (int i = 0; i < Pool.Count; i++) if (Pool[i] != source && Pool[i].isPlaying) playing++;
                source.volume *= AudioRules.EntryGain(playing);
            }
            source.pitch = tone * (1f + Random.Range(-vary, vary));
            source.outputAudioMixerGroup = group;
            source.Play();
        }

        private static AudioSource Free(int limit)
        {
            if (Pool.Count > 0 && Pool[0] == null) Pool.Clear();
            for (int i = 0; i < Pool.Count && i < limit; i++)
                if (!Pool[i].isPlaying) return Pool[i];
            if (Pool.Count >= limit) return null;

            GameObject go;
            if (Pool.Count > 0) go = Pool[0].gameObject;
            else Object.DontDestroyOnLoad(go = new GameObject("[Sfx]"));
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            Pool.Add(source);
            return source;
        }
    }
}
