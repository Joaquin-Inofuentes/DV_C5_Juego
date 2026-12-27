using UnityEngine;
using UnityEngine.SceneManagement;
using Redes.Core;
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
        private const string InvalidUsername = "Username";

        public static string LocalUsername = "Player";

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

            if (_mainMenuView != null)
            {
                _mainMenuView.OnPlayClicked += OpenLobby;
                _mainMenuView.OnQuitClicked += QuitGame;
                _mainMenuView.OnSplitClicked += StartSplit;
                _mainMenuView.OnBotClicked += StartBot;
            }

            if (_lobbyView != null) _lobbyView.OnBackClicked += BackToMainMenu;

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

            if (_mainMenuView != null)
            {
                _mainMenuView.OnPlayClicked -= OpenLobby;
                _mainMenuView.OnQuitClicked -= QuitGame;
                _mainMenuView.OnSplitClicked -= StartSplit;
                _mainMenuView.OnBotClicked -= StartBot;
            }

            if (_lobbyView != null) _lobbyView.OnBackClicked -= BackToMainMenu;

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
                OpenLobby();   // el aviso se ve en el lobby, no detras del menu
                _lobbyView?.ShowStatus(message);
            }
        }

        public void OpenLobby()
        {
            RedesLog.Info(RedesLog.LOBBY, "Opening the lobby");
            _hostService?.StartLobbyWatch();
            _model.SetPhase(GamePhase.Lobby);
            if (_lastRooms != null) HandleRoomListUpdated(_lastRooms);   // la lista pudo llegar estando en el menu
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
            SplitScreen.Enabled = true;
            SplitScreen.Bot = bot;
            LoadingScreenView.Instance?.ShowLoading(bot ? "STARTING MATCH..." : "STARTING SPLIT SCREEN...");
            _model.SetPhase(GamePhase.SearchingSession);
            _lobbyView?.SetVisible(false);
            NetworkService.StartSplit();
        }

        public void CreateRoom()
        {
            if (!TryReadUsername(showButtonsOnError: true)) return;

            SplitScreen.Enabled = SplitScreen.Bot = false;
            RedesLog.Info(RedesLog.LOBBY, $"{LocalUsername} creates a room");
            _lobbyView.HideButtons();
            _lobbyView.ShowStatus("Creating room...");
            LoadingScreenView.Instance?.ShowLoading("CREATING ROOM...");

            // El numero (no se muestra) evita chocar con otra sala del mismo nombre: Photon rechazaba la segunda.
            NetworkService.StartAsHost($"{LocalUsername}'s Room#{Random.Range(1000, 10000)}");
            _model.SetPhase(GamePhase.SearchingSession);
        }

        public void JoinRoom(string sessionName)
        {
            if (!TryReadUsername(showButtonsOnError: false)) return;

            SplitScreen.Enabled = SplitScreen.Bot = false;
            RedesLog.Info(RedesLog.LOBBY, $"{LocalUsername} joins '{sessionName}'");
            _lobbyView.HideButtons();
            _lobbyView.ShowStatus($"Joining {LobbyView.RoomTitle(sessionName)}...");
            LoadingScreenView.Instance?.ShowLoading("JOINING ROOM...");

            NetworkService.StartAsClient(sessionName);
            _model.SetPhase(GamePhase.SearchingSession);
        }

        public void TriggerReturnToLobby()
        {
            _hostService?.Shutdown();
            SplitScreen.Enabled = SplitScreen.Bot = false;
            FindAnyObjectByType<ResultView>()?.HideResult();

            _model.SetPhase(GamePhase.MainMenu);
            LoadingScreenView.Instance?.ShowLoading("RETURNING TO MENU...");
            GameMessages.ReturnedToMenu();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private bool TryReadUsername(bool showButtonsOnError)
        {
            if (NetworkService == null || _lobbyView == null)
            {
                RedesLog.Error(RedesLog.LOBBY, "Network service or lobby view is missing");
                return false;
            }

            string username = _lobbyView.Username?.Trim();
            if (string.IsNullOrEmpty(username) || username == InvalidUsername)
            {
                _lobbyView.ShowStatus("Enter a name first");
                if (showButtonsOnError) _lobbyView.ShowButtons();
                return false;
            }

            LocalUsername = username;
            return true;
        }

        private void QuitGame()
        {
            RedesLog.Info(RedesLog.BOOT, "Quit requested");
            Application.Quit();
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            RedesLog.Info(RedesLog.BOOT, $"Phase -> {phase}");
            bool inMenu = phase == GamePhase.MainMenu;
            bool inLobby = phase == GamePhase.Lobby || phase == GamePhase.SearchingSession || phase == GamePhase.WaitingForPlayers;

            _mainMenuView?.SetVisible(inMenu);
            _lobbyView?.SetVisible(inLobby);
            _gameHudView?.SetVisible(phase == GamePhase.Playing);
            TouchSticks.SetVisible(phase == GamePhase.Playing);
            TouchSticks.ShowCommands(phase == GamePhase.Playing && MatchSetup.Active == Mode.Rts);
            SceneCameraView.SetWorldVisible(phase == GamePhase.Playing || phase == GamePhase.Finished);
            if (SplitScreen.Split) SplitScreenView.SetPhase(phase);

            switch (phase)
            {
                case GamePhase.Lobby:
                    _lobbyView?.ShowButtons();
                    break;
                case GamePhase.SearchingSession:
                    _lobbyView?.HideButtons();
                    _lobbyView?.ShowStatus("Connecting...");
                    break;
                case GamePhase.WaitingForPlayers:
                    _lobbyView?.HideButtons();
                    _lobbyView?.ShowStatus("Waiting for players...");
                    break;
                case GamePhase.Playing:
                    GameMessages.GameStarted();
                    break;
            }
        }

        private void HandleHostStarted()
        {
            // La campana puede haber empezado antes de que la sesion termine de arrancar.
            if (_model.Phase == GamePhase.Playing || _model.Phase == GamePhase.Finished) return;
            LoadingScreenView.Instance?.HideLoading();
            _model.SetPhase(GamePhase.WaitingForPlayers);
        }

        private void HandlePlayerCountChanged(int count)
        {
            _model.SetPlayers(count);
            _lobbyView?.ShowPlayerCount(count);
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

        private System.Collections.Generic.List<Fusion.SessionInfo> _lastRooms;

        private void HandleRoomListUpdated(System.Collections.Generic.List<Fusion.SessionInfo> sessions)
        {
            _lastRooms = sessions;
            if (_lobbyView == null || _model.Phase != GamePhase.Lobby) return;

            _lobbyView.PopulateRooms(sessions, JoinRoom);
            if (Time.unscaledTime >= _errorUntil)
                _lobbyView.ShowStatus(sessions != null && sessions.Count > 0
                    ? "Join or create a room"
                    : "Looking for rooms...");
        }

        private static float _errorUntil;   // un error queda a la vista unos segundos (tambien tras recargar la escena)

        /// <summary>La lista de salas no responde: se avisa en el lobby mientras se reintenta.</summary>
        public void ShowServersUnreachable()
        {
            if (_model.Phase == GamePhase.Lobby && Time.unscaledTime >= _errorUntil)
                _lobbyView?.ShowStatus("Can't reach the servers. Retrying...");
        }

        private static string Explain(string reason)
        {
            if (reason.Contains("DisconnectedByPluginLogic") || reason.Contains("ShutdownReason.Ok")) return "Match ended. Back in the lobby.";
            if (reason.Contains("GameIsFull")) return "That room is full.";
            if (reason.Contains("GameNotFound") || reason.Contains("GameClosed")) return "That room is no longer open.";
            if (reason.StartsWith("Disconnected")) return "Connection lost. Back in the lobby.";
            return "Couldn't connect. Check your internet and try again.";
        }

        private void HandleConnectionFailed(string reason)
        {
            LoadingScreenView.Instance?.HideLoading();
            RedesLog.Error(RedesLog.NET, $"Connection failed: {reason}");

            // Si ya se estaba dentro de la sala o jugando, la escena quedo sin arbitro ni soldados: se recarga.
            bool inside = _model.Phase == GamePhase.WaitingForPlayers || _model.Phase == GamePhase.Playing || _model.Phase == GamePhase.Finished;
            _model.SetPhase(GamePhase.Lobby);
            _pendingStatusMessage = Explain(reason);
            _errorUntil = Time.unscaledTime + 8f;
            _lobbyView?.ShowStatus(_pendingStatusMessage);
            _lobbyView?.ShowButtons();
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
            if (_lobbyView == null) RedesLog.Error(RedesLog.BOOT, "GameFlowController: _lobbyView is not assigned");
            if (_gameHudView == null) RedesLog.Error(RedesLog.BOOT, "GameFlowController: _gameHudView is not assigned");
            if (_matchController == null) RedesLog.Error(RedesLog.BOOT, "GameFlowController: _matchController is not assigned");
        }
    }
}
