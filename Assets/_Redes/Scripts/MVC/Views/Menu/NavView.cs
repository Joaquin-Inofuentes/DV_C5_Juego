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
#else
        private static void TabletNavReady() { }
        private static void TabletOpenMenu() { }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var nav = new GameObject("[Nav]", typeof(NavView));
            DontDestroyOnLoad(nav);
            TabletNavReady();
        }

        public void Back()
        {
            if (MapSelectView.CloseOpen()) return;
            var flow = FindAnyObjectByType<GameFlowController>();
            if (flow != null && (flow.Phase == GamePhase.Lobby || flow.Phase == GamePhase.SearchingSession)) flow.BackToMainMenu();
            else TabletOpenMenu();
        }

        public void ToMenu()
        {
            MapSelectView.CloseOpen();
            var flow = FindAnyObjectByType<GameFlowController>();
            if (flow == null) return;
            if (flow.Phase == GamePhase.Lobby) flow.BackToMainMenu();
            else if (flow.Phase != GamePhase.MainMenu) flow.TriggerReturnToLobby();
        }
    }
}
