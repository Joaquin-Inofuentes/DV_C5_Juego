using UnityEngine;
using UnityEngine.SceneManagement;
using Redes.Core;
using System;
using System.Collections.Generic;
using Redes.Models;
using Redes.Photon;
using Redes.Views;

namespace Redes.Controllers
{
    /// <summary>
    /// MVC controller for the whole flow: Main Menu -> Lobby -> Waiting -> Playing -> Result -> Main Menu.
    /// It listens to the network service and to the views and moves the GameStateModel through its phases;
    /// the views only react to the phase changes.
    /// </summary>
    public class GameFlowController : MonoBehaviour
    {
        public static string LocalUsername = "Player";

        public event Action<GamePhase> PhaseChanged;
        public event Action RoomsChanged;
        public event Action<string> StatusChanged;
        public IReadOnlyList<RoomInfo> Rooms => _hostService != null ? _hostService.Rooms : new List<RoomInfo>();

        [SerializeField] private HostNetworkService _hostService;
        [SerializeField] private MainMenuView _mainMenuView;
        [SerializeField] private LobbyView _lobbyView;
        [SerializeField] private GameHudView _gameHudView;
        [SerializeField] private MatchController _matchController;

        private static string _pendingStatusMessage;

        private GameStateModel _model;
        private INetworkService NetworkService => _hostService;

        public GamePhase Phase => _model.Phase;

        private void Awake()
        {
            _model = new GameStateModel();
            _model.OnPhaseChanged += HandlePhaseChanged;
        }

        private void OnEnable()
        {
            if (HostNetworkService.Instance != null) _hostService = HostNetworkService.Instance;

            if (NetworkService != null)
            {
                NetworkService.OnHostStarted += HandleHostStarted;
                NetworkService.OnPlayerCountChanged += HandlePlayerCountChanged;
                NetworkService.OnConnectionFailed += HandleConnectionFailed;
                NetworkService.OnRoomListUpdated += HandleRoomListUpdated;
            }

            if (_matchController != null)
            {
                _matchController.OnMatchFinished += HandleMatchFinished;
                _matchController.OnLobbyClicked += TriggerReturnToLobby;
            }
        }

        private void OnDisable()
        {
            if (NetworkService != null)
            {
                NetworkService.OnHostStarted -= HandleHostStarted;
                NetworkService.OnPlayerCountChanged -= HandlePlayerCountChanged;
                NetworkService.OnConnectionFailed -= HandleConnectionFailed;
                NetworkService.OnRoomListUpdated -= HandleRoomListUpdated;
            }

            if (_matchController != null)
            {
                _matchController.OnMatchFinished -= HandleMatchFinished;
                _matchController.OnLobbyClicked -= TriggerReturnToLobby;
            }
        }

        private void Start()
        {
            SceneCameraView.SetWorldVisible(false);   // se arranca en el menu
            TouchSticks.SetVisible(false);
            TouchSticks.ShowCommands(false);
            LogMissingReferences();
            _lobbyView?.Hide();
            MenuController.Attach(this);

            // Tras la revancha la escena se recarga con la sesion viva.
            if (_hostService != null && _hostService.IsRunning)
            {
                _model.SetPhase(GamePhase.WaitingForPlayers);
                return;
            }

            HandlePhaseChanged(_model.Phase);

            if (!string.IsNullOrEmpty(_pendingStatusMessage))
            {
                string message = _pendingStatusMessage;
                _pendingStatusMessage = null;
                OpenLobby();   // el aviso se ve en la lista de salas, no detras del menu
                StatusChanged?.Invoke(message);
            }
            else if (_openRoom) CreateRoom();
        }

        private static bool _openRoom;

        /// <summary>De jugar solo a sala en linea: se cierra la partida y se abre igual, con codigo para invitar.</summary>
        public void OpenRoom()
        {
            _openRoom = true;
            TriggerReturnToLobby();
        }

        public void OpenLobby()
        {
            RedesLog.Info(RedesLog.LOBBY, "Opening the lobby");
            _hostService?.StartLobbyWatch();
            _model.SetPhase(GamePhase.Lobby);
        }

        public void BackToMainMenu()
        {
            if (_model.Phase == GamePhase.WaitingForPlayers || _model.Phase == GamePhase.SearchingSession)
            {
                TriggerReturnToLobby();   // hay una sesion abierta: cerrarla
                return;
            }
            _model.SetPhase(GamePhase.MainMenu);
        }

        /// <summary>Dos jugadores en este equipo, sin internet.</summary>
        public void StartSplit() => StartLocal(false);

        /// <summary>Un jugador contra la IA, sin internet.</summary>
        public void StartBot() => StartLocal(true);

        private void StartLocal(bool bot)
        {
            LocalUsername = PlayerName.Current;
            SplitScreen.Enabled = true;
            SplitScreen.Bot = bot;
            LoadingScreenView.Instance?.ShowLoading(bot ? "PREPARANDO LA PARTIDA..." : "PREPARANDO LA PANTALLA DIVIDIDA...");
            _model.SetPhase(GamePhase.SearchingSession);
            NetworkService.StartSplit();
        }

        public void CreateRoom()
        {
            // Los nombres de sala no se repiten: "Samsung SM-T505", "Samsung SM-T505 2"...
            string name = LocalUsername = PlayerName.Current;
            string title = name;
            for (int n = 2; Exists(title); n++) title = name + " " + n;

            SplitScreen.Enabled = SplitScreen.Bot = false;
            RedesLog.Info(RedesLog.LOBBY, $"{LocalUsername} creates a room");
            LoadingScreenView.Instance?.ShowLoading("CREANDO LA SALA...");

            // El numero (no se muestra) evita chocar con otra sala del mismo nombre: Photon rechazaba la segunda.
            NetworkService.StartAsHost($"{title}#{UnityEngine.Random.Range(1000, 10000)}");
            _model.SetPhase(GamePhase.SearchingSession);
        }

        private bool Exists(string title)
        {
            foreach (RoomInfo room in Rooms) if (room.Title == title) return true;
            return false;
        }

        public void JoinRoom(RoomInfo room)
        {
            LocalUsername = PlayerName.Current;
            SplitScreen.Enabled = SplitScreen.Bot = false;
            RedesLog.Info(RedesLog.LOBBY, $"{LocalUsername} joins '{room.Session}'");
            LoadingScreenView.Instance?.ShowLoading("ENTRANDO A LA SALA...");
            NetworkService.StartAsClient(room.Session);
            _model.SetPhase(GamePhase.SearchingSession);
        }

        /// <summary>El dueno de la sala termino de elegir: se carga la partida.</summary>
        public void LaunchRoom()
        {
            LoadingScreenView.Instance?.ShowLoading("PREPARANDO LA PARTIDA...");
            NetworkService.Launch();
        }

        public void TriggerReturnToLobby()
        {
            _hostService?.Shutdown();
            SplitScreen.Enabled = SplitScreen.Bot = false;
            FindAnyObjectByType<ResultView>()?.HideResult();

            _model.SetPhase(GamePhase.MainMenu);
            LoadingScreenView.Instance?.ShowLoading("VOLVIENDO AL MENÚ...");
            GameMessages.ReturnedToMenu();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            RedesLog.Info(RedesLog.BOOT, $"Phase -> {phase}");

            _mainMenuView?.SetVisible(phase == GamePhase.MainMenu);
            _gameHudView?.SetVisible(phase == GamePhase.Playing);
            TouchSticks.SetVisible(phase == GamePhase.Playing);
            TouchSticks.ShowCommands(phase == GamePhase.Playing && MatchSetup.Active == Mode.Rts);
            SceneCameraView.SetWorldVisible(phase == GamePhase.Playing || phase == GamePhase.Finished);
            if (SplitScreen.Split) SplitScreenView.SetPhase(phase);
            PhaseChanged?.Invoke(phase);
            if (phase == GamePhase.Playing) GameMessages.GameStarted();
        }

        private void HandleHostStarted()
        {
            // La campana puede haber empezado antes de que la sesion termine de arrancar.
            if (_model.Phase == GamePhase.Playing || _model.Phase == GamePhase.Finished) return;
            LoadingScreenView.Instance?.HideLoading();
            _model.SetPhase(GamePhase.WaitingForPlayers);
            if (_openRoom)
            {
                _openRoom = false;
                LaunchRoom();
            }
        }

        private void HandlePlayerCountChanged(int count)
        {
            _model.SetPlayers(count);
        }

        /// <summary>Lo llama el arbitro cuando arranca la cuenta atras (o la escena de la campana).</summary>
        public void EnterMatch()
        {
            if (_model.Phase == GamePhase.Playing || _model.Phase == GamePhase.Finished) return;
            StartCoroutine(HideLoadingOnceTheMapExists());
            _model.SetPhase(GamePhase.Playing);
        }

        /// <summary>Quien se une recibe el mapa un instante despues: sin esto se llega a ver la ciudad antes.</summary>
        private System.Collections.IEnumerator HideLoadingOnceTheMapExists()
        {
            for (float limit = Time.unscaledTime + 3f; Maps.MapDirector.Instance == null && Time.unscaledTime < limit;) yield return null;
            yield return null;
            yield return null;
            LoadingScreenView.Instance?.HideLoading();
        }

        private static float _errorUntil;   // un error queda a la vista unos segundos (tambien tras recargar la escena)

        private void HandleRoomListUpdated(List<RoomInfo> rooms)
        {
            if (_model.Phase != GamePhase.Lobby) return;
            if (Time.unscaledTime >= _errorUntil) StatusChanged?.Invoke(rooms.Count > 0 ? "" : "No hay salas todavía.");
            RoomsChanged?.Invoke();
        }

        /// <summary>La lista de salas no responde: se avisa mientras se reintenta.</summary>
        public void ShowServersUnreachable()
        {
            if (_model.Phase == GamePhase.Lobby && Time.unscaledTime >= _errorUntil)
                StatusChanged?.Invoke("No se llega a los servidores. Reintentando...");
        }

        private static string Explain(string reason)
        {
            if (reason.Contains("DisconnectedByPluginLogic") || reason.Contains("ShutdownReason.Ok")) return "La partida terminó.";
            if (reason.Contains("GameIsFull")) return "Esa sala está llena.";
            if (reason.Contains("GameNotFound") || reason.Contains("GameClosed")) return "Esa sala ya no está abierta.";
            if (reason.StartsWith("Disconnected")) return "Se cortó la conexión.";
            return "No se pudo conectar. Prueba de nuevo.";
        }

        private void HandleConnectionFailed(string reason)
        {
            _openRoom = false;
            LoadingScreenView.Instance?.HideLoading();
            RedesLog.Error(RedesLog.NET, $"Connection failed: {reason}");

            // Si ya se estaba dentro de la sala o jugando, la escena quedo sin arbitro ni soldados: se recarga.
            bool inside = _model.Phase == GamePhase.WaitingForPlayers || _model.Phase == GamePhase.Playing || _model.Phase == GamePhase.Finished;
            _model.SetPhase(GamePhase.Lobby);
            _pendingStatusMessage = Explain(reason);
            _errorUntil = Time.unscaledTime + 8f;
            StatusChanged?.Invoke(_pendingStatusMessage);
            if (inside)
            {
                SplitScreen.Enabled = SplitScreen.Bot = false;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        private void HandleMatchFinished(MatchResult result)
        {
            RedesLog.Info(RedesLog.MATCH, $"Match finished: {result}");
            _model.SetPhase(GamePhase.Finished);
        }

        private void LogMissingReferences()
        {
            if (_hostService == null) RedesLog.Error(RedesLog.BOOT, "GameFlowController: _hostService is not assigned");
            if (_mainMenuView == null) RedesLog.Warn(RedesLog.BOOT, "GameFlowController: _mainMenuView is not assigned");
            if (_gameHudView == null) RedesLog.Error(RedesLog.BOOT, "GameFlowController: _gameHudView is not assigned");
            if (_matchController == null) RedesLog.Error(RedesLog.BOOT, "GameFlowController: _matchController is not assigned");
        }
    }
}
