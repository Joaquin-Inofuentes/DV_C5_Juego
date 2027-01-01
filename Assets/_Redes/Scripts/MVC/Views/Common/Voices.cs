using Redes.Modes;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// La voz de cada linea de dialogo. Los audios se generan antes (StreamingAssets/voices/&lt;clave&gt;.mp3) y la pagina
    /// baja cada uno cuando suena, con la clave sacada de quien habla y que dice; sin audio se lee como siempre.
    /// </summary>
    public static class Voices
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletVoice(string name);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int TabletVoiceBusy();
#else
        private static void TabletVoice(string name) { }
        private static int TabletVoiceBusy() => 0;
#endif
        private static float _started;

        public static bool On
        {
            get => PlayerPrefs.GetInt("voices", 1) == 1;
            set { PlayerPrefs.SetInt("voices", value ? 1 : 0); PlayerPrefs.Save(); if (!value) Stop(); }
        }

        // El primer instante se da por hablando: el audio todavia esta bajando.
        public static bool Speaking => _started > 0f && (Time.unscaledTime - _started < 1f || TabletVoiceBusy() != 0);

        /// <summary>FNV-1a sobre los caracteres; la herramienta que genera los audios usa la misma cuenta.</summary>
        public static string Key(string who, string text)
        {
            uint hash = 2166136261;
            foreach (char c in who + "|" + text) hash = (hash ^ c) * 16777619;
            return hash.ToString("x8");
        }

        /// <summary>Devuelve cuanto se calcula que dura, o 0 si no suena.</summary>
        public static float Speak(Line line)
        {
            Stop();
            if (!On || line.Who.Length == 0) return 0f;
            TabletVoice(Key(line.Who, line.Text));
            _started = Time.unscaledTime;
            return line.Text.Length / 14f + 0.5f;
        }

        public static void Stop()
        {
            _started = 0f;
            TabletVoice("");
        }
    }
}
