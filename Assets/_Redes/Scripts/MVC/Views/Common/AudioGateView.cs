using Redes.Core;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// El unico lugar que decide si el juego puede sonar: nada suena con la pantalla de carga puesta, el menu abierto,
    /// la pestana oculta o la ventana minimizada. La pagina informa lo suyo; el resto se entera por el bus.
    /// </summary>
    public class AudioGateView : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int TabletAudioBlocked();
#else
        private static int TabletAudioBlocked() => Application.isFocused ? 0 : 1;
#endif

        public static bool Blocked { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("[AudioGate]", typeof(AudioGateView)));

        private void Update()
        {
            bool blocked = (!Application.isBatchMode && TabletAudioBlocked() != 0) || (LoadingScreenView.Instance != null && LoadingScreenView.Instance.Showing);
            if (blocked == Blocked) return;
            Blocked = blocked;
            AudioListener.pause = blocked;   // la musica sigue despues desde donde iba
            GameBus.Emit(new AudioGateChanged(blocked));
        }
    }
}
