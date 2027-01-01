using System.Collections.Generic;
using Redes.Core;
using Redes.Maps;
using Redes.Models;
using Redes.Photon;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>
    /// MVC controller del menu por pasos: color, jugar, como (en linea, solo o dividida), modo y mapa. Decide que
    /// pantalla toca y le pide al flujo del juego que cree, entre o arranque; la vista solo dibuja y avisa los toques.
    /// </summary>
    public class MenuController : MonoBehaviour
    {
        private enum Style { Solo, Split, Room }

        private static MenuController _instance;

        private readonly MenuModel _model = new MenuModel();
        private MenuView _view;
        private GameFlowController _flow;
        private Style _style;
        private bool _colorChosen;
        private RoomInfo? _pendingRoom, _joined, _teamRoom;
        private bool _changing;               // el dueno esta cambiando de modo o mapa con la partida en curso
        private int _oldLevel, _oldRtsLevel;
        private string _invite;               // llego por el QR o el link: a que sala entrar
        private float _inviteUntil;

        public string Status { get; private set; } = "";
        public IReadOnlyList<RoomInfo> Rooms => Demo ? Samples : _flow != null ? _flow.Rooms : new List<RoomInfo>();

        // ?demo=1 muestra salas de ejemplo: sirve para ver (y capturar) las pantallas en linea sin servidor.
        private static bool Demo => RedesLog.ReadArgument("-demo") != null;
        private static readonly RoomInfo[] Samples =
        {
            new RoomInfo { Session = "Samsung SM-T505#1", Players = 2, Max = 8, Color = 2, TakenColors = 1 | 4, Created = System.DateTime.Now.AddMinutes(-6) },
            new RoomInfo { Session = "PC Windows#2", Players = 1, Max = 8, Color = 3, TakenColors = 8, Configuring = true, Created = System.DateTime.Now.AddMinutes(-1) },
            new RoomInfo { Session = "Samsung SM-T505 2#3", Players = 8, Max = 8, Color = 4, TakenColors = 255, Created = System.DateTime.Now.AddMinutes(-20) }
        };
        /// <summary>Colores que no se pueden elegir: los de la sala a la que se quiere entrar.</summary>
        public int TakenColors => _pendingRoom?.TakenColors ?? 0;
        public bool JoinedWhileConfiguring => _joined?.Configuring ?? false;
        public MenuStep Step => _model.Step;
        public bool CanGoBack => _changing || _model.CanGoBack || _model.Step == MenuStep.Waiting || Hosting;
        private bool Hosting => _style == Style.Room && _model.Step == (Social != null ? MenuStep.Room : MenuStep.Mode);
        private static SocialController Social => SocialController.Instance;
        // ?sinfoton=1: la sala se simula (para probar y filmar las invitaciones donde Photon no conecta).
        private static bool NoPhoton => RedesLog.ReadArgument("-sinfoton") != null;

        public static MenuController Attach(GameFlowController flow)
        {
            if (_instance == null)
            {
                var go = new GameObject("[Menu]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<MenuController>();
                _instance._view = MenuView.Create(go.transform, _instance);
                _instance._model.Changed += _instance.Render;
                // Las pruebas automaticas y el que ya eligio color por la direccion van directo al inicio.
                _instance._colorChosen = RedesLog.HasArgument("-verbose") || RedesLog.ReadArgument("-color") != null;
                _instance._invite = RedesLog.ReadArgument("-unirse");
            }
            SocialController.Attach(flow);
            _instance.Bind(flow);
            return _instance;
        }

        public static bool Waiting => _instance != null && _instance._view.Visible && _instance._model.Step == MenuStep.Waiting;

        /// <summary>Soy el dueno de una partida en curso (o recien terminada).</summary>
        public static bool CanChangeMatch
        {
            get
            {
                var host = HostNetworkService.Instance;
                if (_instance == null || _instance._flow == null || host == null || !host.IsRunning || !host.IsHost || !host.Configured) return false;
                return _instance._flow.Phase == GamePhase.Playing || _instance._flow.Phase == GamePhase.Finished;
            }
        }

        /// <summary>El dueno elige otro modo o mapa sin cerrar la sala.</summary>
        public static void ChangeMatch()
        {
            if (!CanChangeMatch || _instance._changing) return;
            var menu = _instance;
            menu._changing = true;
            MatchNetworkController.OwnerChoosing = true;
            menu._oldLevel = MatchSetup.Level;
            menu._oldRtsLevel = MatchSetup.RtsLevel;
            menu._style = HostNetworkService.Instance.Runner.GameMode != Fusion.GameMode.Single ? Style.Room : SplitScreen.Bot ? Style.Solo : Style.Split;
            TouchSticks.SetVisible(false);
            TouchSticks.ShowCommands(false);
            menu._view.Front(true);
            menu._model.Reset(MenuStep.Mode);
            menu.Show(true);
        }

        private void EndChange(bool resume)
        {
            _changing = false;
            MatchNetworkController.OwnerChoosing = false;
            _view.Front(false);
            _model.Reset(MenuStep.None);
            Show(false);
            if (!resume) return;
            MatchSetup.Level = _oldLevel;
            MatchSetup.RtsLevel = _oldRtsLevel;
            if (_flow.Phase != GamePhase.Playing) return;
            TouchSticks.SetVisible(true);
            TouchSticks.ShowCommands(MatchSetup.Active == Mode.Rts);
        }

        /// <summary>Llego con un link: se busca la sala en la lista y se entra con un color libre, sin preguntar nada.</summary>
        private void Update()
        {
            if (_invite == null || _flow == null) return;
            if (_flow.Phase == GamePhase.MainMenu && _inviteUntil == 0f)
            {
                _colorChosen = true;
                Status = "Entrando a la partida...";
                _flow.OpenLobby();
                _inviteUntil = Time.unscaledTime + 20f;
                return;
            }
            if (_inviteUntil == 0f) return;
            if (_flow.Phase != GamePhase.Lobby) { _invite = null; return; }
            foreach (RoomInfo room in Rooms)
            {
                if (room.Session != _invite) continue;
                _invite = null;
                for (int i = 0; i < Hues.Count && (room.TakenColors & (1 << Hues.Saved)) != 0; i++) Hues.Saved = (Hues.Saved + 1) % Hues.Count;
                Enter(room);
                return;
            }
            if (Time.unscaledTime < _inviteUntil) return;
            _invite = null;
            _view.Flash("Esa partida ya no está abierta");
        }

        /// <summary>Atras (boton de la pantalla o del navegador). false si no habia a donde volver.</summary>
        public static void Refresh() { if (_instance != null) _instance.Render(); }

        public void EditName() => NameEditor.Open(PlayerName.Current);
        public void RandomName()
        {
            PlayerName.Set(PlayerName.Other(PlayerName.Current));
            GameBus.Emit(new OptionChanged("nombre", "al azar"));
            Render();
        }

        public static bool TryBack()
        {
            if (_instance == null || !_instance._view.Visible || !_instance.CanGoBack) return false;
            _instance.Back();
            return true;
        }

        private void Bind(GameFlowController flow)
        {
            _flow = flow;
            flow.PhaseChanged += OnPhase;
            flow.RoomsChanged += () => { if (_model.Step == MenuStep.Rooms) Render(); };
            flow.StatusChanged += text => { Status = text; if (_model.Step == MenuStep.Rooms) Render(); };
        }

        private void OnPhase(GamePhase phase)
        {
            var service = HostNetworkService.Instance;
            if (_changing)
            {
                // La partida puede terminar mientras se elige; solo salir al menu lo cancela.
                if (phase != GamePhase.MainMenu && phase != GamePhase.Lobby) return;
                EndChange(false);
            }
            switch (phase)
            {
                case GamePhase.MainMenu:
                    if (_model.Step == MenuStep.None || _model.Step == MenuStep.Waiting || _model.Step == MenuStep.Room) Social?.LeaveRoom();
                    if (_model.Step == MenuStep.None || _model.Step == MenuStep.Waiting || _model.Step == MenuStep.Room || _model.Step == MenuStep.Rooms) _model.Reset(_colorChosen ? MenuStep.Home : MenuStep.Color);
                    Show(true);
                    break;
                case GamePhase.Lobby:
                    if (_model.Step == MenuStep.Room || _model.Step == MenuStep.Waiting) Social?.LeaveRoom();
                    if (_model.Step != MenuStep.Rooms) _model.Reset(MenuStep.Rooms, MenuStep.Home, MenuStep.Play, MenuStep.Online);
                    Show(true);
                    break;
                case GamePhase.WaitingForPlayers:
                    if (service != null && service.IsHost && !service.Configured)
                    {
                        _style = Style.Room;
                        if (Social != null) Social.OpenRoom(service.Runner.SessionInfo.Name);
                        _model.Reset(Social != null ? MenuStep.Room : MenuStep.Mode);
                        Show(true);
                    }
                    else if (service != null && !service.IsHost)
                    {
                        _model.Reset(MenuStep.Waiting);
                        Show(true);
                    }
                    else Show(false);
                    break;
                default:
                    if (phase != GamePhase.SearchingSession) _model.Reset(MenuStep.None);
                    Show(false);
                    break;
            }
        }

        private void Show(bool visible)
        {
            _view.SetVisible(visible);
            if (visible) Render();
        }

        public void Render()
        {
            if (!_view.Visible) return;
            _view.Render(_model.Step);
            GameBus.Emit(new ScreenShown(_model.Step.ToString()));
        }

        // ---- lo que se toca ----
        public void PickColor(int hue)
        {
            if ((TakenColors & (1 << hue)) != 0) { Refuse(); return; }
            Hues.Saved = hue;
            GameBus.Emit(new OptionChanged("color", hue.ToString()));
            _colorChosen = true;
            if (_pendingRoom is { } room) { _pendingRoom = null; Enter(room); }
            else _model.Reset(MenuStep.Home);
        }

        /// <summary>Color ocupado: suena el "no" y aparece el aviso chico en rojo; no tapa la pantalla.</summary>
        private void Refuse() { _view.Flash("¡Color ocupado! Elige otro"); UiSounds.Fail(); }

        public void ChangeColor() => _model.Go(MenuStep.Color);
        public void Credits()
        {
            GameBus.Emit(new ScreenShown("creditos"));
            TouchSticks.Credits();
        }
        public void Play() => _model.Go(MenuStep.Play);
        public void Online() => _model.Go(MenuStep.Online);
        public void Solo() { _style = Style.Solo; _model.Go(MenuStep.Mode); }
        public void Split() { _style = Style.Split; _model.Go(MenuStep.Mode); }

        public void CreateRoom()
        {
            _style = Style.Room;
            if (NoPhoton && Social != null)
            {
                Social.OpenRoom(PlayerName.Current + "#" + Random.Range(1000, 10000));
                _model.Reset(MenuStep.Room);
                return;
            }
            _flow.CreateRoom();
        }

        /// <summary>Invitacion aceptada y confirmada por el dueno: entrar a su sala.</summary>
        public static void JoinInvite(RoomInfo room)
        {
            if (_instance == null) return;
            _instance._view.SetVisible(true);
            // Si el color ya lo usa alguien de la sala, se pide otro antes de entrar (igual que entrando a mano).
            if ((room.TakenColors & (1 << Hues.Saved)) != 0)
            {
                _instance._pendingRoom = room;
                _instance._model.Reset(MenuStep.Color, MenuStep.Home);
                _instance.Refuse();
                return;
            }
            _instance.Enter(room);
        }
        public void BrowseRooms() { Status = "Buscando salas..."; _flow.OpenLobby(); }

        public void Join(RoomInfo room)
        {
            if ((room.TakenColors & (1 << Hues.Saved)) != 0)
            {
                _pendingRoom = room;
                _model.Go(MenuStep.Color);
                Refuse();
                return;
            }
            if (MatchSetup.HasSides(room.Mode)) { _teamRoom = room; _model.Go(MenuStep.Team); return; }
            Enter(room);
        }

        /// <summary>Equipo elegido: sigue a la sala a la que se iba a entrar, o a elegir mapa.</summary>
        public void PickTeam(PlayerTeam team)
        {
            MatchSetup.PreferredTeam = team;
            if (_teamRoom is { } room) { _teamRoom = null; Enter(room); }
            else _model.Go(MenuStep.Setup);
        }

        private void Enter(RoomInfo room)
        {
            _joined = room;
            if (Demo) { _model.Go(MenuStep.Waiting); return; }
            Social?.Joined(room.Session);
            if (NoPhoton) { _view.SetVisible(true); _model.Reset(MenuStep.Waiting); return; }
            _flow.JoinRoom(room);
        }

        public void ChooseMode(Mode mode) { MatchSetup.Selected = mode; Render(); }
        public void Next() { _teamRoom = null; if (_model.Step == MenuStep.Room) { _model.Go(MenuStep.Mode); return; } _model.Go(_style != Style.Split && MatchSetup.HasSides(MatchSetup.Selected) ? MenuStep.Team : MenuStep.Setup); }

        public void StartMatch()
        {
            GameBus.Emit(new ModeChosen(MatchSetup.Selected, _style == Style.Room ? "online" : _style == Style.Split ? "dividida" : "solo"));
            // Mapa al azar: se sortea recien al empezar, asi "otra partida" desde el menu vuelve a sortear.
            if (MapDefs.UsesPicker(MatchSetup.Selected))
            {
                var maps = MapDefs.AllChoices;
                if (MapDefs.Random) MapDefs.Selected = MapHistory.Pick(maps);
                MapHistory.Played(MapDefs.Selected, maps);
            }
            if (_changing)
            {
                EndChange(false);
                LoadingScreenView.Instance?.ShowLoading("CAMBIANDO LA PARTIDA...");
                HostNetworkService.Instance.Relaunch();
                return;
            }
            if (_style == Style.Room) { Social?.CloseRoom(); _view.SetVisible(false); _model.Reset(MenuStep.None); _flow.LaunchRoom(); }
            else if (_style == Style.Split) _flow.StartSplit();
            else _flow.StartBot();
        }

        public void Back()
        {
            if (_changing && _model.Step == MenuStep.Mode) { EndChange(true); return; }
            var phase = _flow.Phase;
            // Salir de la sala de espera, o dejar la sala que se estaba armando.
            if ((_model.Step == MenuStep.Waiting && !Demo) || Hosting) { Social?.LeaveRoom(); _model.Reset(MenuStep.Home); if (!NoPhoton) _flow.TriggerReturnToLobby(); return; }
            if (_model.Step == MenuStep.Color) _pendingRoom = null;
            _model.Back();
            if (phase == GamePhase.Lobby && _model.Step != MenuStep.Rooms && _model.Step != MenuStep.Color && _model.Step != MenuStep.Team) _flow.BackToMainMenu();
        }
    }
}
