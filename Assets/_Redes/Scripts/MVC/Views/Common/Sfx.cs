using UnityEngine;
using UnityEngine.Audio;

namespace Redes.Views
{
    /// <summary>
    /// Efectos de sonido 2D en una sola fuente reutilizada: sin crear un GameObject por disparo
    /// (PlayClipAtPoint) ni recalcular audio 3D en cada frame.
    /// </summary>
    public static class Sfx
    {
        private static AudioSource _source;

        private static readonly System.Collections.Generic.Dictionary<AudioClip, float> Last = new System.Collections.Generic.Dictionary<AudioClip, float>();

        /// <summary>El mismo sonido apilado no se distingue y cada copia cuesta: se deja pasar uno cada tanto.</summary>
        public static bool Allow(AudioClip clip)
        {
            float now = Time.unscaledTime;
            if (Last.TryGetValue(clip, out float at) && now - at < 0.09f) return false;
            Last[clip] = now;
            return true;
        }

        public static void Play(AudioClip clip, float volume = 1f, AudioMixerGroup group = null)
        {
            if (clip == null || !Allow(clip)) return;
            if (_source == null)
            {
                var go = new GameObject("[Sfx]");
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
            }
            if (group != null) _source.outputAudioMixerGroup = group;
            _source.PlayOneShot(clip, volume);
        }
    }
}
