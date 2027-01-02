using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using Redes.Combat;
using Redes.Core;
using Redes.Modes;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Photon
{
    /// <summary>
    /// Networked match referee. The state authority (host) starts the match, keeps the score, revives the fallen,
    /// runs the objective of the mode and announces the result; every client reads that state from here.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class MatchNetworkController : NetworkBehaviour
    {
        private const float AutoReturnDelaySeconds = 1.5f;
        private const float RematchLoadingSeconds = 1.5f;
        private const float RematchStartSeconds = 0.5f;
        private const float SoundVolume = 0.6f;
        private const float SparkFeedbackRadius = 1.5f;
        private const float RespawnSeconds = 3f;
        private const float SettleSeconds = 0.2f;
        private const int ObstacleLayer = 6;

        [SerializeField] private GameEventBus _eventBus;
        [SerializeField] private AudioClip _winSound;
        [SerializeField] private AudioClip _loseSound;


        public static MatchNetworkController Instance { get; private set; }

        private static readonly Collider[] Near = new Collider[16];
        private RescueRules _rescue;

        /// <summary>Devuelve a la pelea a un soldado, desde su punto de aparicion.</summary>
        public void Revive(NetworkPlayer soldier) => _rescue.Revive(soldier);

        [Networked] public int ReadyForRematchCount { get; set; }
        /// <summary>Cuenta para pasar sola a la siguiente partida, y si ya esta pasando.</summary>
        [Networked] private TickTimer NextTimer { get; set; }
        [Networked] public NetworkBool Advancing { get; set; }
        private const float NextSeconds = 15f;
        public float NextRemaining => Runner == null ? 0f : NextTimer.RemainingTime(Runner) ?? 0f;
        [Networked, OnChangedRender(nameof(OnPhaseReplicated))] public MatchPhase Phase { get; set; }
        [Networked] private TickTimer PhaseTimer { get; set; }

        // Objetos para recoger (tipo 0 = hueco libre) y barriles reventados (un bit por barril).
        [Networked, Capacity(Maps.Pickups.Slots)] public NetworkArray<int> PickupKinds => default;
        [Networked, Capacity(Maps.Pickups.Slots)] public NetworkArray<Vector3> PickupSpots => default;
        [Networked] public int BarrelsDown { get; set; }
        [Networked] public long PropsDown { get; set; }
        /// <summary>Descargas de cada torre electrica: al subir, todos dibujan los rayos.</summary>
        [Networked, Capacity(4)] public NetworkArray<int> Zaps => default;

        [Networked] public int ScoreBlue { get; set; }
        [Networked] public int ScoreRed { get; set; }
        [Networked] public int Level { get; set; }
        [Networked] public NetworkBool StartRequested { get; set; }
        // Lo que se juega viaja en el propio arbitro: quien entra lo recibe junto con la partida.
        [Networked] private int NetMode { get; set; }
        [Networked] private NetworkBool NetBots { get; set; }
        [Networked] private int NetMap { get; set; }
        [Networked] private int RoomSize { get; set; }

        /// <summary>Segundos para que la sala arranque sola; 0 si no hay cuenta.</summary>

        // Capturar la bandera: una por equipo (0 azul, 1 roja). Carrier = puesto + 1, 0 = nadie.
        [Networked, Capacity(2)] public NetworkArray<Vector3> FlagSpots => default;
        [Networked, Capacity(2)] public NetworkArray<int> FlagCarriers => default;

        // Escolta: cuanto avanzo la limusina por su camino y cuanta resistencia le queda.
        [Networked] public float LimoTravel { get; set; }
        [Networked] public int LimoHealth { get; set; }

        // Zombies: tipo 0 = hueco libre.
        [Networked, Capacity(Zombies.Slots)] public NetworkArray<int> ZombieKinds => default;
        [Networked, Capacity(Zombies.Slots)] public NetworkArray<int> ZombieHealth => default;
        [Networked, Capacity(Zombies.Slots)] public NetworkArray<Vector3> ZombieSpots => default;
        // MOBA y RTS: tipo 0 = hueco libre; PointHold va de -100 (rojo) a 100 (azul).
        [Networked, Capacity(War.Slots)] public NetworkArray<int> UnitKinds => default;
        [Networked, Capacity(War.Slots)] public NetworkArray<int> UnitHealth => default;
        [Networked, Capacity(War.Slots)] public NetworkArray<Vector3> UnitSpots => default;
        [Networked, Capacity(War.Points)] public NetworkArray<int> PointHold => default;
        [Networked, Capacity(War.Slots)] public NetworkArray<int> UnitFace => default;
        [Networked, Capacity(War.FxSlots)] public NetworkArray<int> FxCode => default;
        [Networked, Capacity(War.FxSlots)] public NetworkArray<Vector3> FxFrom => default;
        [Networked, Capacity(War.FxSlots)] public NetworkArray<Vector3> FxTo => default;
        /// <summary>Segundos que faltan para cumplir el objetivo de un capitulo del RTS.</summary>
        [Networked] public int StoryLeft { get; set; }
        [Networked] public int GoldBlue { get; set; }
        [Networked] public int GoldRed { get; set; }
        [Networked] public int LevelBlue { get; set; }
        [Networked] public int LevelRed { get; set; }

        [Networked] public int Wave { get; set; }
        [Networked] public int ZombiesLeft { get; set; }
        [Networked] public float ObjectiveSeconds { get; set; }
        [Networked] public int MissionDone { get; set; }
        [Networked] public int Beat { get; set; }
        [Networked, Capacity(4)] public NetworkArray<Vector3> MissionSpots => default;
        [Networked, Capacity(Zombies.Pools)] public NetworkArray<int> PoolKinds => default;
        [Networked, Capacity(Zombies.Pools)] public NetworkArray<Vector3> PoolSpots => default;
        [Networked] public int Rule { get; set; }
        [Networked, Capacity(Maps.Entrances.Doors)] public NetworkArray<int> Planks => default;
        [Networked] public int CardRound { get; set; }
        [Networked] public int CallId { get; set; }
        [Networked] public int CallCount { get; set; }
        [Networked] public int PuzzleSeed { get; set; }
        [Networked] public int PuzzleStep { get; set; }
        [Networked] public Vector3 PingSpot { get; set; }
        [Networked] public int PingCount { get; set; }
        [Networked] public int BlastCount { get; set; }
        [Networked] public Vector3 BlastSpot { get; set; }
        [Networked] public NetworkBool Refuge { get; set; }
        [Networked] public Vector3 RefugeSpot { get; set; }
        [Networked] public float RefugeLeft { get; set; }
        [Networked] public int Sides { get; set; }
        private static int _nextSides;
        private int _calls;
        public Zombies Horde => _zombies;
        private int _heard;

        /// <summary>Segundos de pelea transcurridos; los peligros de los mapas se mueven con este reloj.</summary>
        /// <summary>Ultimo resultado anunciado, para la tabla de puntajes.</summary>
        public static (PlayerTeam team, int seat, bool draw, int level) Result { get; private set; }

        public float Elapsed => Phase == MatchPhase.Playing ? Mathf.Max(0f, MatchSeconds - PhaseRemainingSeconds) : 0f;

        // Test hook: -matchseconds N shortens the match so the time-up path can be audited quickly.
        private static readonly float ForcedSeconds =
            float.TryParse(RedesLog.ReadArgument("-matchseconds"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float custom) ? custom : 0f;
        private static float MatchSeconds => ForcedSeconds > 0f ? ForcedSeconds : MatchSetup.Seconds;

        private MatchPhase _appliedPhase = MatchPhase.WaitingForPlayers;
        private float _readySince = -1f;
        private bool _announcedInitial, _cinematicPlayed;
        private Zombies _zombies;
        private War _war;
        private int _downs;

        /// <summary>Raised on every peer when the replicated phase changes.</summary>
        public event System.Action<MatchPhase> PhaseChanged;

        public float PhaseTotalSeconds => Phase switch
        {
            MatchPhase.Countdown => GameConstants.COUNTDOWN_SECONDS,
            MatchPhase.Playing => MatchSeconds,
            _ => 0f
        };

        public float PhaseRemainingSeconds
        {
            get
            {
                if (Runner == null || !PhaseTimer.IsRunning) return 0f;
                return PhaseTimer.RemainingTime(Runner) ?? 0f;
            }
        }

        /// <summary>0 at the start of the phase, 1 when it ends (the donut fills up as time runs out).</summary>
        public float PhaseProgress
        {
            get
            {
                float total = PhaseTotalSeconds;
                return total <= 0f ? (Phase == MatchPhase.Finished ? 1f : 0f) : Mathf.Clamp01(1f - PhaseRemainingSeconds / total);
            }
        }

        private void Awake()
        {
        }

        public override void Spawned()
        {
            Instance = this;
            _appliedPhase = MatchPhase.WaitingForPlayers;
            // Tras una revancha se sigue jugando: la sala no vuelve a esperar a llenarse.
            if (Object.HasStateAuthority && _restartAfterReload)
            {
                _restartAfterReload = false;
                StartRequested = MatchSetup.Bots || MatchSetup.Coop || Humans >= 2;
            }
            if (Object.HasStateAuthority)
            {
                NetMode = (int)MatchSetup.Active;
                NetBots = MatchSetup.Bots;
                RoomSize = MatchSetup.Size;
                if (!SplitScreen.Enabled) StartRequested = true;   // el dueno ya eligio todo: arranca sin esperar
            }
            else MatchSetup.Apply((Mode)NetMode, RoomSize, NetBots);
            if (MatchSetup.Active == Mode.Rts)
            {
                if (Object.HasStateAuthority) Level = MatchSetup.RtsLevel;
                else MatchSetup.RtsLevel = Level;
            }
            else if (Object.HasStateAuthority) Level = MatchSetup.Level;
            else MatchSetup.Level = Level;
            // En las pruebas, los errores salen con la linea donde ocurrieron.
            if (RedesLog.HasArgument("-verbose")) Application.SetStackTraceLogType(UnityEngine.LogType.Exception, StackTraceLogType.ScriptOnly);
            if (Object.HasStateAuthority) Sides = _nextSides;
            MatchSetup.Sides = Sides;

            int map = Object.HasStateAuthority ? Maps.MapDefs.Selected : NetMap;
            if (MatchSetup.Active == Mode.Escort || MatchSetup.War) map = (int)Maps.MapId.Fields;
            if (MatchSetup.Active == Mode.Rts && Story.At(Level) != null) map = Story.At(Level).Map;
            if (MatchSetup.Active == Mode.Campaign) map = (int)Campaign.Map(Level);
            Maps.MapDefs.Active = (Maps.MapId)map;
            if (Object.HasStateAuthority) NetMap = map;
            Maps.MapDirector.Create(this, Maps.MapDefs.Active);
            Maps.Pickups.Reset();
            _zombies = new Zombies(this);
            _war = new War(this);
            _rescue = new RescueRules(this);
            ApplyPhase();


            if (MatchSetup.Active == Mode.Rts && Story.At(Level) != null)
            {
                _cinematicPlayed = true;
                EnterMatchView();
                GameBus.Emit(new CinematicRequested(Story.At(Level).Intro, Maps.MapDefs.Center(Maps.MapDefs.Active)));
            }
            else if (MatchSetup.Active == Mode.Campaign)
            {
                _cinematicPlayed = true;
                EnterMatchView();
                // El final del capitulo anterior se cuenta antes de la entrada del siguiente.
                var scene = new System.Collections.Generic.List<Modes.Line>();
                if (Level > 0) scene.AddRange(Campaign.Outro(Level - 1));
                scene.AddRange(Campaign.Intro(Level));
                GameBus.Emit(new CinematicRequested(scene.ToArray(), Maps.MapDefs.Center(Maps.MapDefs.Active)));
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (Instance == this) Instance = null;
            MatchRules.Publish(MatchPhase.WaitingForPlayers);
        }

        private int Humans => Runner.ActivePlayers.Count();

        public override void FixedUpdateNetwork()
        {
            MatchRules.Publish(Phase);
            if (!Object.HasStateAuthority) return;
            RoomSize = MatchSetup.Size;

            // Si quien faltaba se desconecta, la revancha no queda esperando para siempre.
            if (Phase == MatchPhase.Finished && !OwnerChoosing && !CheckRematch() && NextTimer.Expired(Runner)) Advance();

            var spawner = Spawner;
            switch (Phase)
            {
                case MatchPhase.WaitingForPlayers:
                    bool ready = SplitScreen.Enabled ? Redes.Player.PlayerRegistry.All.Count > 0 : StartRequested || Humans >= MatchSetup.MaxSize(MatchSetup.Active);
                    if (!ready || StoryScene.Busy()) { _readySince = -1f; break; }
                    if (_readySince < 0f)
                    {
                        _readySince = Time.time;
                        if (MatchSetup.Bots && spawner != null) spawner.FillBots(Runner, HostNetworkService.Instance.PlayerPrefab);
                    }
                    else if (Time.time - _readySince >= SettleSeconds)
                    {
                        Objectives.Start(this);
                        EnterPhase(MatchPhase.Playing, MatchSeconds);   // sin cuenta atras
                    }
                    break;

                case MatchPhase.Countdown:
                    if (PhaseTimer.Expired(Runner)) EnterPhase(MatchPhase.Playing, MatchSeconds);
                    break;

                case MatchPhase.Playing:
                    if (SideGone()) FinishByForfeit();
                    else if (PhaseTimer.Expired(Runner)) FinishByTimeUp();
                    else
                    {
                        Modes.DifficultyDirector.Tick(Elapsed);
                        Maps.MapDirector.Instance?.HostTick(Runner.DeltaTime);
                        Maps.Pickups.HostTick(this);
                        _rescue.TakeOverAllies();
                        if (MatchSetup.Zombies)
                        {
                            _rescue.ReviveDowned();
                            _zombies.HostTick();
                            if (MatchSetup.Active == Mode.Versus) Versus.HostTick(this, _zombies);
                        }
                        else
                        {
                            _rescue.ReviveFallen();
                            if (MatchSetup.War) _war.HostTick();
                            else Objectives.HostTick(this);
                        }
                    }
                    break;
            }
        }

        private PlayerSpawner _spawner;
        internal PlayerSpawner Spawner => _spawner != null ? _spawner : _spawner = FindAnyObjectByType<PlayerSpawner>();

        /// <summary>Sin IA y en linea: si de un lado no queda nadie, no hay partida.</summary>
        private bool SideGone()
        {
            if (SplitScreen.Enabled || MatchSetup.Bots || MatchSetup.Coop) return false;
            var all = Redes.Player.PlayerRegistry.All;
            if (MatchSetup.Active == Mode.Solo) return all.Count < 2;
            bool blue = false, red = false;
            for (int i = 0; i < all.Count; i++) { blue |= all[i].Team == PlayerTeam.Blue; red |= all[i].Team == PlayerTeam.Red; }
            return !blue || !red;
        }

        /// <summary>Host: cayo un soldado (attackerSeat -1 = trampa del mapa, limusina o zombie).</summary>
        public void SoldierDied(NetworkPlayer victim, int attackerSeat)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority || Phase != MatchPhase.Playing) return;

            NetworkPlayer attacker = Redes.Player.PlayerRegistry.BySeat(attackerSeat);
            bool enemy = attacker != null && !NetworkPlayer.Allied(attacker, victim);
            if (enemy) attacker.ScoreKill();
            if (enemy) WarEconomy.Xp(attacker.Team, 8);

            if (MatchSetup.Zombies)
            {
                if (victim.Infected > 0)
                {
                    victim.RespawnTimer = TickTimer.CreateFromSeconds(Runner, Versus.Respawn);
                    if (attacker != null) attacker.Coins += 10;
                    return;
                }
                _downs++;
                victim.Downs = Mathf.Min(victim.Downs + 1, Survivor.MaxDowns);
                victim.HeldBy = 0;
                bool anyone = false;
                var all = Redes.Player.PlayerRegistry.All;
                for (int i = 0; i < all.Count; i++) anyone |= all[i] != null && all[i].Infected == 0 && all[i].Health.IsAlive;
                if (!anyone) Finish(PlayerTeam.Red, -1, false);
                return;
            }

            Objectives.Dropped(this, victim);
            victim.RespawnTimer = TickTimer.CreateFromSeconds(Runner, RespawnFor(victim));

            if (MatchSetup.Active == Mode.Teams)
            {
                if (victim.Team == PlayerTeam.Red) ScoreBlue++;
                else ScoreRed++;
                if (ScoreBlue >= MatchSetup.ScoreToWin) Finish(PlayerTeam.Blue, -1, false);
                else if (ScoreRed >= MatchSetup.ScoreToWin) Finish(PlayerTeam.Red, -1, false);
            }
            else if (MatchSetup.Active == Mode.Solo && enemy && attacker.Kills >= MatchSetup.ScoreToWin) Finish(PlayerTeam.None, attacker.Seat, false);
        }

        internal static float RespawnFor(Redes.Player.NetworkPlayer soldier) =>
            MatchSetup.Active == Mode.Rts && MatchSetup.RtsLevel > 0 && soldier.Seat >= Story.Allies ? Story.RivalRespawn : RespawnSeconds;

        private void FinishByTimeUp()
        {
            switch (MatchSetup.Active)
            {
                case Mode.Escort: Finish(PlayerTeam.Red, -1, false); break;   // no llego a destino
                case Mode.Survival:
                case Mode.Versus: Finish(PlayerTeam.Blue, -1, false); break;
                case Mode.Campaign: Finish(PlayerTeam.Red, -1, false); break;   // se acabo el tiempo
                case Mode.Moba:
                case Mode.Rts:
                    // En la historia, quedarse sin tiempo es perder.
                    if (MatchSetup.Active == Mode.Rts && Story.At(Level) != null) { Finish(PlayerTeam.Red, -1, false); break; }
                    int blue = War.CoreHealth(this, PlayerTeam.Blue), red = War.CoreHealth(this, PlayerTeam.Red);
                    // Con las bases parejas desempatan las torres en pie y despues el nivel.
                    int left = blue * 1000 + War.Towers(this, PlayerTeam.Blue) * 10 + LevelBlue, right = red * 1000 + War.Towers(this, PlayerTeam.Red) * 10 + LevelRed;
                    Finish(left > right ? PlayerTeam.Blue : PlayerTeam.Red, -1, left == right);
                    break;
                case Mode.Solo:
                    var order = Redes.Player.PlayerRegistry.All.OrderByDescending(p => p.Kills).ToArray();
                    bool tie = order.Length > 1 && order[0].Kills == order[1].Kills;
                    Finish(PlayerTeam.None, order.Length > 0 ? order[0].Seat : -1, tie);
                    break;
                default:
                    Finish(ScoreBlue > ScoreRed ? PlayerTeam.Blue : PlayerTeam.Red, -1, ScoreBlue == ScoreRed);
                    break;
            }
        }

        private void FinishByForfeit()
        {
            var survivor = Redes.Player.PlayerRegistry.All.FirstOrDefault(p => p != null);
            Finish(survivor != null ? survivor.Team : PlayerTeam.None, survivor != null ? survivor.Seat : -1, false);
        }

        public void Finish(PlayerTeam winnerTeam, int winnerSeat, bool draw)
        {
            if (Phase != MatchPhase.Playing) return;
            float played = Elapsed;
            string report = MatchSetup.Active == Mode.Campaign ? CampaignReport(winnerTeam == PlayerTeam.Blue) : "";
            EnterPhase(MatchPhase.Finished, 0f);

            bool won = winnerTeam == PlayerTeam.Blue;
            NextTimer = TickTimer.CreateFromSeconds(Runner, NextSeconds);
            if (MatchSetup.Active == Mode.Versus)
            {
                _nextSides = 1 - Sides;
                RedesLog.Warn(RedesLog.MATCH, $"[BAL] versus winner={(won ? "SURVIVORS" : "INFECTED")} t={played:0} size={MatchSetup.Size} survivors={Versus.Living}");
            }
            if (MatchSetup.Active == Mode.Campaign) RedesLog.Warn(RedesLog.MATCH, $"[BAL] campaign level={Level + 1} {(won ? "WON" : "LOST")} t={played:0}");
            if (MatchSetup.Active == Mode.Campaign && won) {
                MatchSetup.Level = (Level + 1) % MatchSetup.CampaignLevels;
                PlayerPrefs.SetInt("campaign", MatchSetup.Level);
                PlayerPrefs.Save();
            }
            StoryChapter story = MatchSetup.Active == Mode.Rts ? Story.At(Level) : null;
            if (story != null) RedesLog.Warn(RedesLog.MATCH, $"[BAL] rts chapter={Level} {(won ? "WON" : "LOST")} t={played:0}");
            if (story != null && won)
            {
                MatchSetup.RtsLevel = Mathf.Min(Level + 1, Story.Chapters);
                PlayerPrefs.SetInt("rts", MatchSetup.RtsLevel);
                PlayerPrefs.Save();
            }
            string detail = story != null ? $"CAPÍTULO {Level} · {story.Name}" + (won && Level == Story.Chapters ? " · TERMINÓ LA GUERRA" : "") : MatchSetup.Active == Mode.Versus ? (won ? "LOS SOBREVIVIENTES AGUANTARON" : "LOS INFECTADOS GANARON") : MatchSetup.Active == Mode.Survival ? $"OLEADA {Wave}" : MatchSetup.Active == Mode.Campaign ? report : MatchSetup.War ? $"BASES  AZUL {War.CoreHealth(this, PlayerTeam.Blue)}%  -  {War.CoreHealth(this, PlayerTeam.Red)}% ROJO" : MatchSetup.Active == Mode.Solo ? $"META: {MatchSetup.ScoreToWin} BAJAS" :
                MatchSetup.Active == Mode.Escort ? (won ? "LLEGÓ LA LIMUSINA" : "FRENARON LA LIMUSINA") : $"AZUL {ScoreBlue}  -  {ScoreRed} ROJO";
            RedesLog.Warn(RedesLog.MATCH, $"Announcing result: team={winnerTeam} seat={winnerSeat} draw={draw} {detail}");
            RpcAnnounceResult(winnerTeam, winnerSeat, draw, Level, detail, played);
        }

        /// <summary>Nombre del capitulo, tiempo y estrellas segun cuantas veces cayo alguien del equipo.</summary>
        private string CampaignReport(bool won)
        {
            string name = Modes.Campaign.At(Level).Name;
            if (!won) return name;
            int seconds = Mathf.RoundToInt(Elapsed), stars = _downs == 0 ? 3 : _downs <= 3 ? 2 : 1;
            return $"{name} · {seconds} s · {new string('★', stars)}";
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcAnnounceResult(PlayerTeam team, int seat, NetworkBool draw, int level, string detail, float played)
        {
            Result = (team, seat, draw, level);
            bool Wins(int who) => team != PlayerTeam.None ? MatchSetup.TeamOf(who) == team : who == seat;
            var local = Redes.Player.PlayerRegistry.Local;
            bool good = local != null && Wins(local.Seat);
            GameBus.Emit(new MatchResultAnnounced(!draw && good, draw, played));
            PlayResultSound(draw || good || SplitScreen.Split ? _winSound : _loseSound);

            string Title(bool mine)
            {
                if (draw) return "EMPATE";
                if (MatchSetup.Coop)
                    return !mine ? "ARRASADOS" : MatchSetup.Active == Mode.Survival ? "¡SOBREVIVISTE!" :
                        level + 1 >= MatchSetup.CampaignLevels ? "¡CAMPAÑA COMPLETA!" : $"¡NIVEL {level + 1} COMPLETO!";
                return mine ? "¡GANASTE!" : "PERDISTE";
            }

            GameBus.Emit(new ResultReady(Title(Wins(0)), Title(Wins(1)), Title(good), detail,
                draw ? MatchResult.Draw : good ? MatchResult.Win : MatchResult.Lose, draw || good || SplitScreen.Split));
        }

        private static readonly bool Audit = RedesLog.HasArgument("-verbose");
        private float _nextSnapshot;

        /// <summary>Lo que cada jugador ve; la prueba en linea compara el del invitado con el del anfitrion.</summary>
        private void Snapshot()
        {
            if (!Audit || Time.unscaledTime < _nextSnapshot) return;
            _nextSnapshot = Time.unscaledTime + 3f;
            string roster = string.Join(",", Redes.Player.PlayerRegistry.All.Where(p => p != null).OrderBy(p => p.Seat)
                .Select(p => $"{p.Seat}:{p.Nickname}:{p.Team}"));
            RedesLog.Info(RedesLog.SYNC, $"SNAP mode={MatchSetup.Active} size={MatchSetup.Size} map={Maps.MapDefs.Active} phase={Phase} score={ScoreBlue}-{ScoreRed} roster={roster}");
        }

        public override void Render()
        {
            if (!Object.HasStateAuthority && RoomSize > 0) MatchSetup.Size = RoomSize;
            Snapshot();
            if (Beat != _heard)
            {
                _heard = Beat;
                if (MatchSetup.Active == Mode.Campaign && Beat > 0 && Beat <= Campaign.At(Level).Beats.Length)
                    GameBus.Emit(new RadioRequested(Campaign.At(Level).Beats[Beat - 1].Line));
                if (CallCount != _calls)
                {
                    bool fresh = CallCount > _calls;
                    _calls = CallCount;
                    if (fresh && MatchSetup.Zombies && CallId > 0 && CallId < Zombies.Calls.Length) GameBus.Emit(new RadioRequested(Zombies.Calls[CallId]));
                }
            }
            if (Phase != _appliedPhase) ApplyPhase();
        }

        private void OnPhaseReplicated() => ApplyPhase();

        private void ApplyPhase()
        {
            if (_announcedInitial && _appliedPhase == Phase) return;
            _announcedInitial = true;

            _appliedPhase = Phase;
            MatchRules.Publish(Phase);
            // Con la partida terminada no entra nadie: quedaria esperando y trabaria la revancha.
            if (Object.HasStateAuthority && !SplitScreen.Enabled && Runner.SessionInfo.IsValid) Runner.SessionInfo.IsOpen = Phase != MatchPhase.Finished;
            GameMessages.PhaseChanged(Phase);
            PhaseChanged?.Invoke(Phase);
            if (Phase == MatchPhase.Countdown || Phase == MatchPhase.Playing)
            {
                if (_cinematicPlayed) GameBus.Emit(new CinematicStopRequested());
                EnterMatchView();
            }
        }

        private static void EnterMatchView() => GameBus.Emit(new MatchEntered());

        private void EnterPhase(MatchPhase next, float seconds)
        {
            Phase = next;
            PhaseTimer = seconds > 0f ? TickTimer.CreateFromSeconds(Runner, seconds) : default;
            MatchRules.Publish(next);
            RedesLog.Info(RedesLog.MATCH, $"Host moved the match to {next}");
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RpcPropDestroyed(int propId) => DestructibleRegistry.Find(propId)?.Break();

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RpcExplosion(Vector3 position, float radius) => Maps.MapDirector.Explode(position, radius);

        [Rpc(RpcSources.All, RpcTargets.All)]
        public void RpcPlaySparkVfx(Vector3 position, Vector3 normal)
        {
            GameBus.Emit(new FxRequested(FxKind.Spark, position, way: normal));
            Redes.Art.Wobble.HitAround(position, 1.5f);   // lo que recibe el tiro rebota

            int near = Physics.OverlapSphereNonAlloc(position, SparkFeedbackRadius, Near);
            for (int n = 0; n < near; n++)
            {
                Collider hit = Near[n];
                if (hit.gameObject.layer != ObstacleLayer && !hit.CompareTag("Obstacle") && hit.GetComponentInParent<IDamageable>() == null) continue;

                hit.GetComponentInParent<ObstacleHitFeedback>()?.DoBounce();
            }
        }

        public void SetLocalPlayerReady() => RpcSetReadyForRematch();

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RpcSetReadyForRematch(RpcInfo info = default)
        {
            if (Phase != MatchPhase.Finished) return;
            _rematch.Add(info.Source);   // el anfitrion llega como PlayerRef.None
            RedesLog.Info(RedesLog.MATCH, $"Rematch ready from {info.Source}");
            if (!CheckRematch() && _rematch.Count == 1) RpcBroadcastOpponentReady(info.Source);
        }

        private readonly HashSet<PlayerRef> _rematch = new HashSet<PlayerRef>();
        private bool _rematching;
        private static bool _restartAfterReload;   // sobrevive a la recarga de la escena

        /// <summary>El dueno esta eligiendo otra partida: la siguiente no arranca sola.</summary>
        public static bool OwnerChoosing;
        public static void RestartAfterReload() => _restartAfterReload = true;

        /// <summary>Arranca la revancha cuando todos los que siguen conectados la pidieron.</summary>
        private bool CheckRematch()
        {
            if (_rematching || _rematch.Count == 0 || OwnerChoosing) return _rematching;
            _rematch.RemoveWhere(p => !p.IsNone && !Runner.ActivePlayers.Contains(p));
            ReadyForRematchCount = _rematch.Count;
            if (_rematch.Count < (SplitScreen.Enabled ? 1 : Humans)) return false;
            Advance();
            return true;
        }

        private void Advance()
        {
            _rematching = true;
            Advancing = true;
            StartCoroutine(RematchSequence());
        }

        /// <summary>La siguiente partida va en otro mapa (la historia ya avanzo de nivel al ganar).</summary>
        private static void NextMap()
        {
            if (!Maps.MapDefs.UsesPicker(MatchSetup.Active)) return;
            var maps = Maps.MapDefs.AllChoices;
            Maps.MapDefs.Selected = MapHistory.Pick(maps);
            MapHistory.Played(Maps.MapDefs.Selected, maps);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcBroadcastOpponentReady(PlayerRef readyPlayer)
        {
            if (Runner.LocalPlayer == readyPlayer || (readyPlayer.IsNone && Object.HasStateAuthority)) return;
            GameBus.Emit(new RematchStatusChanged("¿Revancha? Pulsa Reintentar"));
        }

        public void NotifyReturnToLobby()
        {
            if (Object == null || !Object.IsValid) return;
            RpcNotifyLobbyClicked();
        }

        [Rpc(RpcSources.All, RpcTargets.All)]
        private void RpcNotifyLobbyClicked(RpcInfo info = default)
        {
            // Solo si se va el anfitrion se acaba la sala para todos.
            if (Object.HasStateAuthority || Runner.LocalPlayer == info.Source || (!info.Source.IsNone && info.Source != HostRef)) return;

            GameBus.Emit(new RematchStatusChanged("El anfitrión se fue"));
            StartCoroutine(ReturnToLobbyAfterDelay());
        }

        private PlayerRef HostRef => Runner.ActivePlayers.FirstOrDefault(p => p.PlayerId == 1);

        private IEnumerator ReturnToLobbyAfterDelay()
        {
            yield return new WaitForSeconds(AutoReturnDelaySeconds);
            GameBus.Emit(new ReturnToLobbyRequested());
        }

        private IEnumerator RematchSequence()
        {
            RpcBroadcastRematchStatus("Espera, cargando...");
            yield return new WaitForSeconds(RematchLoadingSeconds);

            RpcBroadcastRematchStatus("Partida reiniciada");
            yield return new WaitForSeconds(RematchStartSeconds);

            ReadyForRematchCount = 0;
            NextMap();
            int sceneIndex = SceneManager.GetActiveScene().buildIndex;
            RedesLog.Info(RedesLog.MATCH, $"Reloading scene {sceneIndex} for the rematch");
            _restartAfterReload = true;
            Runner.LoadScene(SceneRef.FromIndex(sceneIndex));
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcBroadcastRematchStatus(string text) => GameBus.Emit(new RematchStatusChanged(text));

        private void PlayResultSound(AudioClip clip)
        {
            if (clip == null || Camera.main == null) return;
            Redes.Core.GameBus.Emit(new Redes.Core.SoundRequested(clip, SoundVolume, 0f, true));
            GameBus.Emit(new MusicDuckRequested(4f));
        }
    }
}
