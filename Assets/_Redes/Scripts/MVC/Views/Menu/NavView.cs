using System.Runtime.InteropServices;
using Redes.Controllers;
using Redes.Core;
using Redes.Models;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// "Atras" y "menu principal" desde los botones de la pagina y el atras del navegador. La pagina llama con
    /// SendMessage("[Nav]", ...): primero se retrocede dentro del juego y, si no hay a donde, se abre el menu de opciones.
    /// </summary>
    public class NavView : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TabletNavReady();
        [DllImport("__Internal")] private static extern void TabletOpenMenu();
        [DllImport("__Internal")] private static extern void TabletUsageData(int allowed);
#else
        private static void TabletNavReady() { }
        private static void TabletOpenMenu() { }
        private static void TabletUsageData(int allowed) { }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var nav = new GameObject("[Nav]", typeof(NavView));
            DontDestroyOnLoad(nav);
            TabletNavReady();
            TabletUsageData(ConsentModel.Allowed ? 1 : 0);
            GameBus.On<ConsentChanged>(e => TabletUsageData(e.Allowed ? 1 : 0));
        }

        /// <summary>Boton "datos de uso" del menu de opciones.</summary>
        public void ToggleUsageData() => ConsentModel.Set(!ConsentModel.Allowed);

        /// <summary>Ajuste cambiado en la pagina, como "musica:no".</summary>
        public void Option(string change)
        {
            var parts = change.Split(':');
            if (parts.Length == 2) GameBus.Emit(new OptionChanged(parts[0], parts[1]));
        }

        public void Back()
        {
            if (MenuController.TryBack()) return;
            var flow = FindAnyObjectByType<GameFlowController>();
            if (flow != null && (flow.Phase == GamePhase.Lobby || flow.Phase == GamePhase.SearchingSession)) flow.BackToMainMenu();
            else TabletOpenMenu();
        }

        /// <summary>Lo escrito en el cuadro de nombre de la pagina (vacio = cancelo).</summary>
        public void SetName(string name)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = true;
#endif
            Core.PlayerName.Set(name);
            MenuController.Refresh();
        }

        public void ToMenu()
        {
            var flow = FindAnyObjectByType<GameFlowController>();
            if (flow == null) return;
            if (flow.Phase == GamePhase.Lobby) flow.BackToMainMenu();
            else if (flow.Phase != GamePhase.MainMenu) flow.TriggerReturnToLobby();
        }
    }
}
