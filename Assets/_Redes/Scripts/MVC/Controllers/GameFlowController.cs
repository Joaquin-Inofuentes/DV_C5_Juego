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
                NetworkService.OnEnoughPlayersToStart += HandleEnoughPlayers;
                NetworkService.OnConnectionFailed += HandleConnectionFailed;
                NetworkService.OnRoomListUpdated += HandleRoomListUpdated;
            }

            if (_mainMenuView != null)
            {
                _mainMenuView.OnPlayClicked += OpenLobby;
                _mainMenuView.OnQuitClicked += QuitGame;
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
                NetworkService.OnEnoughPlayersToStart -= HandleEnoughPlayers;
                NetworkService.OnConnectionFailed -= HandleConnectionFailed;
                NetworkService.OnRoomListUpdated -= HandleRoomListUpdated;
            }

            if (_mainMenuView != null)
            {
                _mainMenuView.OnPlayClicked -= OpenLobby;
                _mainMenuView.OnQuitClicked -= QuitGame;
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
            LogMissingReferences();

            bool matchAlreadyReady = _hostService != null && _hostService.IsRunning
                                     && _hostService.ConnectedPlayers >= GameConstants.MIN_PLAYERS_TO_START;
            if (matchAlreadyReady)
            {
                _model.SetPhase(GamePhase.Playing);
                return;
            }

            HandlePhaseChanged(_model.Phase);

            if (!string.IsNullOrEmpty(_pendingStatusMessage))
            {
                _lobbyView?.ShowStatus(_pendingStatusMessage);
                _pendingStatusMessage = null;
            }
        }

        public void OpenLobby()
        {
            RedesLog.Info(RedesLog.LOBBY, "Opening the lobby");
            _hostService?.StartLobbyWatch();
            _model.SetPhase(GamePhase.Lobby);
        }

        public void BackToMainMenu()
        {
            _model.SetPhase(GamePhase.MainMenu);
        }

        public void CreateRoom()
        {
            if (!TryReadUsername(showButtonsOnError: true)) return;

            RedesLog.Info(RedesLog.LOBBY, $"{LocalUsername} creates a room");
            _lobbyView.HideButtons();
            _lobbyView.ShowStatus("Creating room...");
            LoadingScreenView.Instance?.ShowLoading("CREATING ROOM...");

            NetworkService.StartAsHost($"{LocalUsername}'s Room");
            _model.SetPhase(GamePhase.SearchingSession);
        }

        public void JoinRoom(string sessionName)
        {
            if (!TryReadUsername(showButtonsOnError: false)) return;

            RedesLog.Info(RedesLog.LOBBY, $"{LocalUsername} joins '{sessionName}'");
            _lobbyView.HideButtons();
            _lobbyView.ShowStatus($"Joining {sessionName}...");
            LoadingScreenView.Instance?.ShowLoading("JOINING ROOM...");

            NetworkService.StartAsClient(sessionName);
            _model.SetPhase(GamePhase.SearchingSession);
        }

        public void TriggerReturnToLobby()
        {
            _hostService?.Shutdown();
            FindFirstObjectByType<ResultView>()?.HideResult();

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
                    _lobbyView?.ShowStatus("Waiting for another player...");
                    break;
                case GamePhase.Playing:
                    GameMessages.GameStarted();
                    break;
            }
        }

        private void HandleHostStarted()
        {
            LoadingScreenView.Instance?.HideLoading();
            _model.SetPhase(GamePhase.WaitingForPlayers);
        }

        private void HandlePlayerCountChanged(int count)
        {
            _model.SetPlayers(count);
            _lobbyView?.ShowPlayerCount(count);
        }

        private void HandleEnoughPlayers()
        {
            LoadingScreenView.Instance?.HideLoading();
            _model.SetPhase(GamePhase.Playing);
        }

        private void HandleRoomListUpdated(System.Collections.Generic.List<Fusion.SessionInfo> sessions)
        {
            if (_lobbyView == null || _model.Phase != GamePhase.Lobby) return;

            _lobbyView.PopulateRooms(sessions, JoinRoom);
            _lobbyView.ShowStatus(sessions != null && sessions.Count > 0
                ? "Rooms available. Create one or join."
                : "Looking for rooms...");
        }

        private void HandleConnectionFailed(string reason)
        {
            LoadingScreenView.Instance?.HideLoading();
            RedesLog.Error(RedesLog.NET, $"Connection failed: {reason}");

            _model.SetPhase(GamePhase.Lobby);
            _pendingStatusMessage = reason.Contains("DisconnectedByPluginLogic") || reason.Contains("ShutdownReason.Ok")
                ? "Match ended. Back in the lobby."
                : $"Error: {reason}";
            _lobbyView?.ShowStatus(_pendingStatusMessage);
            _lobbyView?.ShowButtons();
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
