using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;
using Redes.Controllers;
using Redes.Core;
using Redes.Views;

namespace Redes.Photon
{
    /// <summary>
    /// Host-Client topology over Photon Fusion 2.
    /// Two runners are used because a Fusion runner that was shut down can never be reused:
    ///  - the lobby runner only watches the session list and is recreated if it drops while in the menu;
    ///  - the game runner is created fresh each time a room is created or joined.
    /// </summary>
    public class HostNetworkService : MonoBehaviour, INetworkService, INetworkRunnerCallbacks
    {
        private const string LobbyRunnerName = "[R] Lobby Network Runner";
        private const string GameRunnerName = "[R] Game Network Runner";
        private const float LobbyRetryDelay = 1f;
        private const float FailureRetryDelay = 0.5f;

        [SerializeField] private PlayerSpawner _playerSpawner;
        [SerializeField] private NetworkObject _playerPrefab;

        private NetworkRunner _lobbyRunner;
        private NetworkRunner _gameRunner;
        private bool _isInSession;
        private bool _lobbyShutdownIntentional;

        public static HostNetworkService Instance { get; private set; }

        public bool IsRunning { get; private set; }
        public int ConnectedPlayers { get; private set; }
        public NetworkRunner Runner => _gameRunner;
        public NetworkObject PlayerPrefab => _playerPrefab;

        public event Action OnHostStarted;
        public event Action<int> OnPlayerCountChanged;
        public event Action OnEnoughPlayersToStart;
        public event Action<string> OnConnectionFailed;
        public event Action<List<SessionInfo>> OnRoomListUpdated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            StartLobbyWatch();
        }

        public async void StartLobbyWatch()
        {
            if (_isInSession || _lobbyRunner != null) return;

            _lobbyShutdownIntentional = false;
            _lobbyRunner = CreateRunner(LobbyRunnerName, provideInput: false);
            RedesLog.Info(RedesLog.LOBBY, "Watching the session list");

            try
            {
                StartGameResult result = await _lobbyRunner.JoinSessionLobby(SessionLobby.ClientServer);
                if (this == null) return;

                if (!result.Ok)
                    RedesLog.Warn(RedesLog.LOBBY, $"Lobby join failed ({result.ShutdownReason}). Check the Photon App Id.");
            }
            catch (Exception ex)
            {
                RedesLog.Error(RedesLog.LOBBY, $"Lobby join threw: {ex.Message}");
            }
        }

        public void StartAsHost(string sessionName) => StartSession(GameMode.Host, sessionName);

        public void StartAsClient(string sessionName) => StartSession(GameMode.Client, sessionName);

        private async void StartSession(GameMode mode, string sessionName)
        {
            if (_isInSession)
            {
                RedesLog.Warn(RedesLog.NET, $"StartSession({mode}) ignored: a session is already active");
                return;
            }

            _isInSession = true;
            await ShutdownLobbyRunnerAsync();

            _gameRunner = CreateRunner(GameRunnerName, provideInput: true);
            var sceneManager = _gameRunner.gameObject.AddComponent<NetworkSceneManagerDefault>();
            var args = new StartGameArgs
            {
                GameMode = mode,
                SessionName = sessionName,
                SceneManager = sceneManager
            };

            if (mode == GameMode.Host)
            {
                args.PlayerCount = GameConstants.MAX_PLAYERS;
                args.Scene = SceneRef.FromIndex(Mathf.Max(0, SceneManager.GetActiveScene().buildIndex));
            }

            try
            {
                StartGameResult result = await _gameRunner.StartGame(args);
                if (this == null || _gameRunner == null) return;

                if (result.Ok) OnSessionStarted(mode, sessionName);
                else HandleStartFailure(mode, result.ShutdownReason);
            }
            catch (Exception ex)
            {
                RedesLog.Error(RedesLog.NET, $"StartSession({mode}) threw: {ex.Message}");
                FailAndReturnToLobby($"Connection error: {ex.Message}");
            }
        }

        private void OnSessionStarted(GameMode mode, string sessionName)
        {
            IsRunning = true;

            if (mode == GameMode.Host)
            {
                GameMessages.RoomCreated(sessionName);
                GameMessages.WaitingForOpponent();
                OnHostStarted?.Invoke();
            }
            else
            {
                SessionInfo info = _gameRunner.SessionInfo;
                GameMessages.RoomJoined(sessionName, $"{info.PlayerCount}/{info.MaxPlayers}");
            }
        }

        private void HandleStartFailure(GameMode mode, ShutdownReason reason)
        {
            if (reason == ShutdownReason.IncompatibleConfiguration)
            {
                RedesLog.Error(RedesLog.NET,
                    "IncompatibleConfiguration: the Photon App Id only allows Shared mode. " +
                    "Create a Fusion app with Client/Server topology and paste its id into PhotonAppSettings.");
            }

            RedesLog.Error(RedesLog.NET, $"StartSession({mode}) failed: {reason}");
            FailAndReturnToLobby($"{(mode == GameMode.Host ? "Create room" : "Join room")} failed: {reason}");
        }

        public void Shutdown()
        {
            _lobbyShutdownIntentional = true;
            DestroyRunner(ref _gameRunner);
            DestroyRunner(ref _lobbyRunner);
            IsRunning = false;
            _isInSession = false;
            ConnectedPlayers = 0;
            _playerSpawner?.ClearSpawned();
        }

        private NetworkRunner CreateRunner(string objectName, bool provideInput)
        {
            var go = new GameObject(objectName);
            var runner = go.AddComponent<NetworkRunner>();
            runner.ProvideInput = provideInput;
            runner.AddCallbacks(this);
            return runner;
        }

        private static void DestroyRunner(ref NetworkRunner runner)
        {
            if (runner == null) return;

            NetworkRunner target = runner;
            runner = null;
            target.Shutdown();
            Destroy(target.gameObject);
        }

        private async Task ShutdownLobbyRunnerAsync()
        {
            if (_lobbyRunner == null) return;

            _lobbyShutdownIntentional = true;
            NetworkRunner runner = _lobbyRunner;
            _lobbyRunner = null;
            await runner.Shutdown();
            Destroy(runner.gameObject);
            await Task.Yield();
        }

        private void FailAndReturnToLobby(string reason)
        {
            IsRunning = false;
            _isInSession = false;
            DestroyRunner(ref _gameRunner);
            OnConnectionFailed?.Invoke(reason);
            Invoke(nameof(StartLobbyWatch), FailureRetryDelay);
        }

        private void RefreshPlayerCount()
        {
            ConnectedPlayers = _gameRunner != null ? _gameRunner.ActivePlayers.Count() : 0;
            RedesLog.Info(RedesLog.SYNC, $"players connected {ConnectedPlayers}/{GameConstants.MIN_PLAYERS_TO_START}");
            OnPlayerCountChanged?.Invoke(ConnectedPlayers);

            if (ConnectedPlayers >= GameConstants.MIN_PLAYERS_TO_START)
            {
                GameMessages.MatchStartedWithTwoPlayers();
                OnEnoughPlayersToStart?.Invoke();
            }
        }

        private static bool IsShared(NetworkRunner runner) => runner.Topology == Topologies.Shared;

        private static bool ShouldManageSpawnFor(NetworkRunner runner, PlayerRef player)
        {
            return IsShared(runner) ? player == runner.LocalPlayer : runner.IsServer;
        }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
            if (runner != _lobbyRunner) return;

            GameMessages.RoomsFound(sessionList?.Count ?? 0);
            OnRoomListUpdated?.Invoke(sessionList);
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _gameRunner) return;

            RedesLog.Info(RedesLog.NET, $"Player {player} joined (server={runner.IsServer}, topology={runner.Topology})");

            if (ShouldManageSpawnFor(runner, player) && !_playerSpawner.IsPlayerSpawned(player))
                _playerSpawner.SpawnPlayer(runner, player, _playerPrefab);

            RefreshPlayerCount();
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _gameRunner) return;

            RedesLog.Info(RedesLog.NET, $"Player {player} left");

            if (ShouldManageSpawnFor(runner, player))
                _playerSpawner.DespawnPlayer(runner, player);

            RefreshPlayerCount();
            MarkOpponentLeft();
        }

        private void MarkOpponentLeft()
        {
            FindFirstObjectByType<ResultView>()?.MarkOpponentLeft();
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
            if (runner != _gameRunner) return;
            RedesLog.Info(RedesLog.NET, "Connected to the host");
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            if (runner != _gameRunner) return;

            RedesLog.Warn(RedesLog.NET, $"Disconnected from the host: {reason}");
            FailAndReturnToLobby($"Disconnected: {reason}");
        }

        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
            if (runner != _gameRunner) return;

            RedesLog.Error(RedesLog.NET, $"Connect failed: {reason}");
            FailAndReturnToLobby($"Connection failed: {reason}");
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            RedesLog.Warn(RedesLog.NET, $"Runner '{runner?.gameObject.name}' shut down: {shutdownReason}");

            if (runner == _lobbyRunner)
            {
                _lobbyRunner = null;
                if (!_lobbyShutdownIntentional && !_isInSession)
                    Invoke(nameof(StartLobbyWatch), LobbyRetryDelay);
                _lobbyShutdownIntentional = false;
                return;
            }

            if (runner != _gameRunner) return;

            IsRunning = false;
            _isInSession = false;
            _gameRunner = null;
            FindFirstObjectByType<GameFlowController>()?.TriggerReturnToLobby();

            if (shutdownReason != ShutdownReason.Ok && shutdownReason != ShutdownReason.GameClosed)
                OnConnectionFailed?.Invoke($"Session ended: {shutdownReason}");
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            if (runner != _gameRunner) return;
            input.Set(LocalInputReader.Read());
        }

        public void OnSceneLoadDone(NetworkRunner runner)
        {
            if (runner != _gameRunner) return;

            int activeCount = runner.ActivePlayers.Count();
            RedesLog.Info(RedesLog.SYNC, $"scene loaded: server={runner.IsServer} players={activeCount}");

            RespawnPlayersAfterSceneLoad(runner);

            OnPlayerCountChanged?.Invoke(activeCount);
            if (activeCount >= GameConstants.MIN_PLAYERS_TO_START)
                OnEnoughPlayersToStart?.Invoke();
        }

        private void RespawnPlayersAfterSceneLoad(NetworkRunner runner)
        {
            if (IsShared(runner))
            {
                if (!_playerSpawner.IsPlayerSpawned(runner.LocalPlayer))
                    _playerSpawner.SpawnPlayer(runner, runner.LocalPlayer, _playerPrefab);
                return;
            }

            if (!runner.IsServer) return;

            _playerSpawner.DespawnAllActivePlayers(runner);
            foreach (PlayerRef player in runner.ActivePlayers)
                _playerSpawner.SpawnPlayer(runner, player, _playerPrefab);
        }

        public void OnSceneLoadStart(NetworkRunner runner) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken token) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    }
}
