using Redes.Modes;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// La voz de cada linea de dialogo. Los audios se generan antes (Resources/Voices/&lt;clave&gt;), con la clave
    /// sacada de quien habla y que dice; si una linea no tiene audio se lee como siempre.
    /// </summary>
    public static class Voices
    {
        private static AudioSource _source;

        public static bool On
        {
            get => PlayerPrefs.GetInt("voices", 1) == 1;
            set { PlayerPrefs.SetInt("voices", value ? 1 : 0); PlayerPrefs.Save(); if (!value) Stop(); }
        }

        public static bool Speaking => _source != null && _source.isPlaying;

        /// <summary>FNV-1a sobre los caracteres; la herramienta que genera los audios usa la misma cuenta.</summary>
        public static string Key(string who, string text)
        {
            uint hash = 2166136261;
            foreach (char c in who + "|" + text) hash = (hash ^ c) * 16777619;
            return hash.ToString("x8");
        }

        /// <summary>Devuelve cuanto dura, o 0 si no suena.</summary>
        public static float Speak(Line line)
        {
            Stop();
            if (!On || line.Who.Length == 0) return 0f;
            var clip = Resources.Load<AudioClip>("Voices/" + Key(line.Who, line.Text));
            if (clip == null) return 0f;
            if (_source == null)
            {
                var go = new GameObject("[Voice]");
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.spatialBlend = 0f;
                _source.ignoreListenerVolume = false;
            }
            _source.clip = clip;
            _source.volume = 1f;
            _source.Play();
            return clip.length;
        }

        public static void Stop()
        {
            if (_source != null) _source.Stop();
        }
    }
}
