using System.Runtime.InteropServices;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Silencio total del juego. En la web lo maneja la pagina (su salida de audio) y lo recuerda.</summary>
    public static class Sound
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TabletMute(int mute);
        [DllImport("__Internal")] private static extern int TabletMuted();
#else
        private static void TabletMute(int mute) => AudioListener.volume = mute != 0 ? 0f : 1f;
        private static int TabletMuted() => AudioListener.volume <= 0f ? 1 : 0;
#endif

        public static bool Muted => TabletMuted() != 0;
        public static string Label => Muted ? "SONIDO: NO" : "SONIDO: SÍ";
        public static void Toggle() => TabletMute(Muted ? 0 : 1);
    }
}
