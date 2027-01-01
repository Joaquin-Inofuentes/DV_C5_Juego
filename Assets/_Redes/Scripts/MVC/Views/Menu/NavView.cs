using System.Runtime.InteropServices;
using Redes.Controllers;
using Fusion;
using Redes.Core;
using Redes.Photon;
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
        [DllImport("__Internal")] private static extern void TabletSession(string name, int owner, int playing);
        [DllImport("__Internal")] private static extern void TabletLoading(int on, string message);
#else
        private static void TabletNavReady() { }
        private static void TabletOpenMenu() { }
        private static void TabletSession(string name, int owner, int playing) { }
        private static void TabletLoading(int on, string message) { }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var nav = new GameObject("[Nav]", typeof(NavView));
            DontDestroyOnLoad(nav);
            TabletNavReady();
        }

        private float _next;
        private string _session = "";
        private bool _owner, _loading, _solo;

        /// <summary>La pagina muestra el ring en las cargas y, en partidas en linea, el boton del QR.</summary>
        private void Update()
        {
            var screen = LoadingScreenView.Instance;
            bool waiting = MenuController.Waiting, loading = waiting || (screen != null && screen.Showing);
            if (loading != _loading)
            {
                _loading = loading;
                TabletLoading(loading ? 1 : 0, waiting ? "ESPERANDO AL DUEÑO DE LA SALA..." : screen != null ? screen.Message : "");
            }
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.3f;
            var host = HostNetworkService.Instance;
            bool live = host != null && host.IsRunning && host.Runner != null && host.Runner.IsRunning;
            string session = live && host.Runner.GameMode != GameMode.Single ? host.Runner.SessionInfo.Name : "";
            bool owner = MenuController.CanChangeMatch;
            bool solo = live && host.Runner.GameMode == GameMode.Single;
            if (session == _session && owner == _owner && solo == _solo) return;
            _solo = solo;
            _session = session;
            _owner = owner;
            TabletSession(session, owner ? 1 : 0, solo ? 1 : 0);
        }

        /// <summary>Partida de un solo equipo: se vuelve a abrir como sala para que otros entren con el QR.</summary>
        public void OpenRoom() => FindAnyObjectByType<GameFlowController>()?.OpenRoom();

        public void ChangeMatch() => MenuController.ChangeMatch();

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
