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

        // Las pruebas automaticas usan ?sala=xxx: ven una lista de salas aparte y no entran en partidas de personas.
        // Se lee al usarlo: Unity no deja pedir la direccion mientras carga la escena.
        private static string TestLobby => _testLobbyRead ? _testLobby : ReadTestLobby();
        private static string _testLobby;
        private static bool _testLobbyRead;
        private static string ReadTestLobby()
        {
            _testLobbyRead = true;
            return _testLobby = LobbyFromUrl();
        }

        private static string LobbyFromUrl()
        {
            var match = System.Text.RegularExpressions.Regex.Match(Application.absoluteURL ?? string.Empty, "[?&]sala=([A-Za-z0-9_-]+)");
            return match.Success ? match.Groups[1].Value : null;
        }

        public bool IsRunning { get; private set; }
        public int ConnectedPlayers { get; private set; }
        public NetworkRunner Runner => _gameRunner;
        public NetworkObject PlayerPrefab => _playerPrefab;

        /// <summary>false mientras quien creo la sala todavia esta eligiendo modo y mapa (no hay partida cargada).</summary>
        public bool Configured { get; private set; }
        public bool IsHost => _gameRunner != null && _gameRunner.IsServer;
        /// <summary>Salas a la vista, para no repetir nombre ni color.</summary>
        public List<RoomInfo> Rooms { get; private set; } = new List<RoomInfo>();

        public event Action OnHostStarted;
        public event Action<int> OnPlayerCountChanged;
        public event Action<string> OnConnectionFailed;
        public event Action<List<RoomInfo>> OnRoomListUpdated;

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

            NetworkRunner lobby = _lobbyRunner;
            try
            {
                StartGameResult result = await lobby.JoinSessionLobby(TestLobby == null ? SessionLobby.ClientServer : SessionLobby.Custom, TestLobby);
                if (this == null || lobby != _lobbyRunner) return;   // ya se lo reemplazo o se entro a una sala

                if (!result.Ok)
                {
                    // En equipos lentos el primer intento puede caer mientras el navegador esta trabado: se reintenta.
                    RedesLog.Warn(RedesLog.LOBBY, $"Lobby join failed ({result.ShutdownReason}), retrying");
                    FindAnyObjectByType<GameFlowController>()?.ShowServersUnreachable();
                    DestroyRunner(ref _lobbyRunner);
                    if (!_isInSession) Invoke(nameof(StartLobbyWatch), LobbyRetryDelay * 2f);
                }
            }
            catch (Exception ex)
            {
                RedesLog.Error(RedesLog.LOBBY, $"Lobby join threw: {ex.Message}");
                if (this == null || lobby != _lobbyRunner) return;
                DestroyRunner(ref _lobbyRunner);   // si queda el runner muerto, la lista de salas no vuelve nunca
                if (!_isInSession) Invoke(nameof(StartLobbyWatch), LobbyRetryDelay * 2f);
            }
        }

        private int _roomColor;

        public void StartAsHost(string sessionName)
        {
            // El primer color que no usa otra sala de la lista, empezando por el del dueno.
            _roomColor = Hues.Saved;
            for (int i = 0; i < Hues.Count && Rooms.Exists(r => r.Color == _roomColor); i++) _roomColor = (_roomColor + 1) % Hues.Count;
            StartSession(GameMode.Host, sessionName);
        }

        /// <summary>El dueno ya eligio: se carga la partida para todos los que estan en la sala.</summary>
        public void Launch()
        {
            if (!IsRunning || !IsHost || Configured) return;
            Configured = true;
            MatchSetup.Apply(MatchSetup.Selected, MatchSetup.SelectedSize, MatchSetup.SelectedBots);
            Maps.MapDefs.Active = (Maps.MapId)Maps.MapDefs.Selected;
            _gameRunner.SessionInfo.UpdateCustomProperties(new Dictionary<string, SessionProperty>
            {
                { Maps.MapDefs.SessionKey, Maps.MapDefs.Selected }, { MatchSetup.ModeKey, (int)MatchSetup.Active }, { RoomInfo.ConfiguringKey, 0 }
            });
            _gameRunner.LoadScene(SceneRef.FromIndex(Mathf.Max(0, SceneManager.GetActiveScene().buildIndex)));
        }

        /// <summary>El dueno cambia de modo, mapa o nivel sin cerrar la sala: se recarga la partida para todos.</summary>
        public void Relaunch()
        {
            if (!IsRunning || !IsHost || !Configured) return;
            bool single = _gameRunner.GameMode == GameMode.Single;
            MatchSetup.Apply(MatchSetup.Selected, MatchSetup.SelectedSize, MatchSetup.SelectedBots || (single && SplitScreen.Bot && !MatchSetup.IsZombies(MatchSetup.Selected)));
            Maps.MapDefs.Active = (Maps.MapId)Maps.MapDefs.Selected;
            if (!single)
                _gameRunner.SessionInfo.UpdateCustomProperties(new Dictionary<string, SessionProperty>
                {
                    { Maps.MapDefs.SessionKey, Maps.MapDefs.Selected }, { MatchSetup.ModeKey, (int)MatchSetup.Active }
                });
            MatchNetworkController.RestartAfterReload();
            _gameRunner.LoadScene(SceneRef.FromIndex(Mathf.Max(0, SceneManager.GetActiveScene().buildIndex)));
        }

        /// <summary>Los colores de las personas que estan adentro: quien entra no puede repetirlos.</summary>
        private void PublishColors(NetworkRunner runner)
        {
            if (!runner.IsServer || !runner.SessionInfo.IsValid || runner.GameMode == GameMode.Single) return;
            int mask = 1 << Hues.Saved;
            foreach (PlayerRef player in runner.ActivePlayers)
            {
                byte[] token = runner.GetPlayerConnectionToken(player);
                if (player != runner.LocalPlayer && token != null && token.Length >= 1) mask |= 1 << (token[0] % Hues.Count);
            }
            runner.SessionInfo.UpdateCustomProperties(new Dictionary<string, SessionProperty> { { RoomInfo.TakenKey, mask } });
        }

        public void StartAsClient(string sessionName) => StartSession(GameMode.Client, sessionName);

        public void StartSplit() => StartSession(GameMode.Single, "Split screen");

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
                CustomLobbyName = TestLobby,
                SceneManager = sceneManager,
                ObjectProvider = _gameRunner.gameObject.AddComponent<PooledObjectProvider>(),
                ConnectionToken = new[] { (byte)Hues.Saved, (byte)(MatchSetup.PreferredTeam == PlayerTeam.Red ? 1 : 0) }
            };
            Configured = mode == GameMode.Single;

            // Ocho soldados a 16 pasos eran casi la mitad del tiempo de la tablet. En linea se deja como esta.
            var config = NetworkProjectConfig.Global;
            var rate = config.Simulation.TickRateSelection;
            rate.Client = mode == GameMode.Single && MatchSetup.SelectedSize > 4 ? 10 : 16;
            config.Simulation.TickRateSelection = rate;

            if (mode == GameMode.Single)
            {
                MatchSetup.Apply(MatchSetup.Selected, MatchSetup.SelectedSize, MatchSetup.SelectedBots || (SplitScreen.Bot && !MatchSetup.IsZombies(MatchSetup.Selected)));
                args.PlayerCount = Mathf.Max(2, MatchSetup.Size);
                args.SessionProperties = new Dictionary<string, SessionProperty> { { Maps.MapDefs.SessionKey, Maps.MapDefs.Selected } };
                Maps.MapDefs.Active = (Maps.MapId)Maps.MapDefs.Selected;
                args.Scene = SceneRef.FromIndex(Mathf.Max(0, SceneManager.GetActiveScene().buildIndex));
            }
            else if (mode == GameMode.Host)
            {
                // La sala se publica antes de elegir modo y mapa: admite el maximo y avisa que se esta configurando.
                args.PlayerCount = MatchSetup.MaxSoldiers;
                args.SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { Maps.MapDefs.SessionKey, 0 }, { MatchSetup.ModeKey, (int)MatchSetup.Selected }, { RoomInfo.ConfiguringKey, 1 },
                    { RoomInfo.CreatedKey, (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds() }, { RoomInfo.ColorKey, _roomColor }, { RoomInfo.TakenKey, 1 << Hues.Saved }
                };
            }

            NetworkRunner game = _gameRunner;
            try
            {
                StartGameResult result = await game.StartGame(args);
                if (this == null || game != _gameRunner) return;

                if (result.Ok) OnSessionStarted(mode, sessionName);
                else HandleStartFailure(mode, result.ShutdownReason);
            }
            catch (Exception ex)
            {
                RedesLog.Error(RedesLog.NET, $"StartSession({mode}) threw: {ex.Message}");
                if (this == null || game != _gameRunner) return;
                FailAndReturnToLobby($"Connection error: {ex.Message}");
            }
        }

        private void OnSessionStarted(GameMode mode, string sessionName)
        {
            IsRunning = true;
            if (mode == GameMode.Single) return;

            if (mode == GameMode.Host)
            {
                OnHostStarted?.Invoke();
                GameMessages.RoomCreated(sessionName);
                GameMessages.WaitingForOpponent();
            }
            else
            {
                OnHostStarted?.Invoke();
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
            Configured = false;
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
            OnPlayerCountChanged?.Invoke(ConnectedPlayers);
        }

        private void SpawnSecondPlayer(NetworkRunner runner)
        {
            if (runner.IsServer && SplitScreen.Split) _playerSpawner.SpawnSecondLocal(runner, _playerPrefab);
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
            Rooms = new List<RoomInfo>();
            if (sessionList != null)
                foreach (SessionInfo s in sessionList)
                    if (s.IsOpen && s.IsVisible) Rooms.Add(Room(s));
            OnRoomListUpdated?.Invoke(Rooms);
        }

        private static RoomInfo Room(SessionInfo s)
        {
            int Read(string key, int fallback) => s.Properties != null && s.Properties.TryGetValue(key, out SessionProperty p) ? (int)p : fallback;
            return new RoomInfo
            {
                Session = s.Name, Players = s.PlayerCount, Max = s.MaxPlayers, Color = Read(RoomInfo.ColorKey, 0), TakenColors = Read(RoomInfo.TakenKey, 0),
                Configuring = Read(RoomInfo.ConfiguringKey, 0) != 0, Mode = (Mode)Read(MatchSetup.ModeKey, 1),
                Created = DateTimeOffset.FromUnixTimeSeconds(Read(RoomInfo.CreatedKey, 0)).LocalDateTime
            };
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _gameRunner) return;

            RedesLog.Info(RedesLog.NET, $"Player {player} joined (server={runner.IsServer}, topology={runner.Topology})");

            PublishColors(runner);
            if (!Configured) { RefreshPlayerCount(); return; }   // los soldados aparecen cuando carga la partida
            // Quien entra a mitad de partida ocupa el lugar de un bot.
            if (ShouldManageSpawnFor(runner, player) && !_playerSpawner.IsPlayerSpawned(player))
                _playerSpawner.SpawnPlayer(runner, player, _playerPrefab);

            SpawnSecondPlayer(runner);
            RefreshPlayerCount();
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (runner != _gameRunner) return;

            RedesLog.Info(RedesLog.NET, $"Player {player} left");
            PublishColors(runner);

            if (ShouldManageSpawnFor(runner, player))
            {
                _playerSpawner.DespawnPlayer(runner, player);
                if ((MatchSetup.Bots || PlayerSpawner.StoryRivals > 0) && (Core.MatchRules.Phase == MatchPhase.Countdown || Core.MatchRules.Phase == MatchPhase.Playing)) _playerSpawner.FillBots(runner, _playerPrefab);
            }

            RefreshPlayerCount();
            if (!MatchSetup.Bots && !MatchSetup.Zombies) MarkOpponentLeft();
        }

        private void MarkOpponentLeft()
        {
            FindAnyObjectByType<ResultView>()?.MarkOpponentLeft();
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
            FindAnyObjectByType<GameFlowController>()?.TriggerReturnToLobby();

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

            if (runner.IsServer && !Configured) return;
            RespawnPlayersAfterSceneLoad(runner);
            RefreshPlayerCount();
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
            SpawnSecondPlayer(runner);
        }

        public void OnSceneLoadStart(NetworkRunner runner)
        {
            if (runner == _gameRunner && !runner.IsServer) LoadingScreenView.Instance?.ShowLoading("CARGANDO PARTIDA...");
        }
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
