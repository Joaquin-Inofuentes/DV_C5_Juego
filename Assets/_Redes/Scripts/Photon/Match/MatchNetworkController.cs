using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using Redes.Combat;
using Redes.Controllers;
using Redes.Core;
using Redes.Modes;
using Redes.Views;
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
        private const float MusicVolume = 0.55f;
        private const float SparkFeedbackRadius = 1.5f;
        private const float RespawnSeconds = 3f;
        private const float SettleSeconds = 1f;
        private const int ObstacleLayer = 6;

        [SerializeField] private MatchController _matchController;
        [SerializeField] private GameEventBus _eventBus;
        [SerializeField] private AudioClip _winSound;
        [SerializeField] private AudioClip _loseSound;
        [SerializeField] private AudioClip _bgmSound;

        private AudioSource _audioSource;

        public static MatchNetworkController Instance { get; private set; }

        [Networked] public int ReadyForRematchCount { get; set; }
        [Networked, OnChangedRender(nameof(OnPhaseReplicated))] public MatchPhase Phase { get; set; }
        [Networked] private TickTimer PhaseTimer { get; set; }

        // Objetos para recoger (tipo 0 = hueco libre) y barriles reventados (un bit por barril).
        [Networked, Capacity(Maps.Pickups.Slots)] public NetworkArray<int> PickupKinds => default;
        [Networked, Capacity(Maps.Pickups.Slots)] public NetworkArray<Vector3> PickupSpots => default;
        [Networked] public int BarrelsDown { get; set; }
        [Networked] public long PropsDown { get; set; }

        [Networked] public int ScoreBlue { get; set; }
        [Networked] public int ScoreRed { get; set; }
        [Networked] public int Level { get; set; }
        [Networked] public NetworkBool StartRequested { get; set; }
        [Networked] private TickTimer AutoStart { get; set; }
        [Networked] private int RoomSize { get; set; }
        private int _humansSeen;
        private const float AutoStartSeconds = 10f;

        /// <summary>Segundos para que la sala arranque sola; 0 si no hay cuenta.</summary>
        public int StartsIn => Phase == MatchPhase.WaitingForPlayers && AutoStart.IsRunning ? Mathf.CeilToInt(AutoStart.RemainingTime(Runner) ?? 0f) : 0;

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
        [Networked] public int OrderBlue { get; set; }
        [Networked] public int OrderRed { get; set; }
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
        [Networked] public int CardRound { get; set; }
        [Networked] public int CallId { get; set; }
        [Networked] public int CallCount { get; set; }
        [Networked] public int PuzzleSeed { get; set; }
        [Networked] public int PuzzleStep { get; set; }
        [Networked] public Vector3 PingSpot { get; set; }
        [Networked] public int PingCount { get; set; }
        [Networked] public int BlastCount { get; set; }
        [Networked] public NetworkBool Refuge { get; set; }
        [Networked] public Vector3 RefugeSpot { get; set; }
        [Networked] public float RefugeLeft { get; set; }
        [Networked] public int Sides { get; set; }
        private static int _nextSides;
        private int _calls;
        public Zombies Horde => _zombies;
        private int _heard;

        /// <summary>Segundos de pelea transcurridos; los peligros de los mapas se mueven con este reloj.</summary>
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
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.loop = true;
            _audioSource.volume = MusicVolume;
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
            if (!Object.HasStateAuthority && !SplitScreen.Enabled) MatchSetup.Apply(ReadMode(), ReadSize(), ReadBots());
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

            int map = Object.HasStateAuthority ? Maps.MapDefs.Selected : Maps.MapDefs.Of(Runner.SessionInfo);
            if (MatchSetup.Active == Mode.Escort || MatchSetup.War) map = (int)Maps.MapId.Fields;
            if (MatchSetup.Active == Mode.Rts && Story.At(Level) != null) map = Story.At(Level).Map;
            if (MatchSetup.Active == Mode.Campaign) map = (int)Campaign.Map(Level);
            Maps.MapDefs.Active = (Maps.MapId)map;
            Maps.MapDirector.Create(this, Maps.MapDefs.Active);
            Maps.Pickups.Reset();
            _zombies = new Zombies(this);
            _war = new War(this);
            ApplyPhase();

            if (_bgmSound != null)
            {
                _audioSource.clip = _bgmSound;   // empieza al salir de la sala de espera (DriveMusic)
            }

            if (MatchSetup.Active == Mode.Rts && Story.At(Level) != null)
            {
                _cinematicPlayed = true;
                EnterMatchView();
                CinematicView.Play(Story.At(Level).Intro, Maps.MapDefs.Center(Maps.MapDefs.Active));
            }
            else if (MatchSetup.Active == Mode.Campaign)
            {
                _cinematicPlayed = true;
                EnterMatchView();
                CinematicView.Play(Campaign.Intro(Level), Maps.MapDefs.Center(Maps.MapDefs.Active));
            }
        }

        private Mode ReadMode() => Runner.SessionInfo.Properties != null && Runner.SessionInfo.Properties.TryGetValue(MatchSetup.ModeKey, out SessionProperty p) ? (Mode)(int)p : Mode.Teams;
        private int ReadSize() => Runner.SessionInfo.Properties != null && Runner.SessionInfo.Properties.TryGetValue(MatchSetup.SizeKey, out SessionProperty p) ? (int)p : 2;
        private bool ReadBots() => Runner.SessionInfo.Properties != null && Runner.SessionInfo.Properties.TryGetValue(MatchSetup.BotsKey, out SessionProperty p) && (int)p != 0;

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (Instance == this) Instance = null;
            MatchRules.Publish(MatchPhase.WaitingForPlayers);
        }

        private int Humans => Runner.ActivePlayers.Count();

        /// <summary>El anfitrion puede arrancar sin llenar la sala: la IA completa, o ya hay gente en ambos lados.</summary>
        public bool CanStartNow => Object.HasStateAuthority && Phase == MatchPhase.WaitingForPlayers && (MatchSetup.Bots || MatchSetup.Coop || Humans >= 2);

        public override void FixedUpdateNetwork()
        {
            MatchRules.Publish(Phase);
            if (!Object.HasStateAuthority) return;
            RoomSize = MatchSetup.Size;

            // Si quien faltaba se desconecta, la revancha no queda esperando para siempre.
            if (Phase == MatchPhase.Finished) CheckRematch();

            var spawner = Spawner;
            switch (Phase)
            {
                case MatchPhase.WaitingForPlayers:
                    // Con dos personas en la sala no hace falta que nadie pulse nada: arranca sola.
                    if (!SplitScreen.Enabled && !StartRequested)
                    {
                        if (Humans < 2) AutoStart = default;
                        else if (!AutoStart.IsRunning || Humans != _humansSeen) /* cada llegada reinicia la cuenta */ AutoStart = TickTimer.CreateFromSeconds(Runner, AutoStartSeconds);
                        else if (AutoStart.Expired(Runner)) StartRequested = true;
                        _humansSeen = Humans;
                    }
                    bool ready = SplitScreen.Enabled ? Redes.Player.PlayerRegistry.All.Count > 0 : StartRequested || Humans >= MatchSetup.MaxSize(MatchSetup.Active);
                    if (!ready || CinematicView.Busy) { _readySince = -1f; break; }
                    if (_readySince < 0f)
                    {
                        _readySince = Time.time;
                        if (MatchSetup.Bots && spawner != null) spawner.FillBots(Runner, HostNetworkService.Instance.PlayerPrefab);
                    }
                    else if (Time.time - _readySince >= SettleSeconds)
                    {
                        Objectives.Start(this);
                        EnterPhase(MatchPhase.Countdown, GameConstants.COUNTDOWN_SECONDS);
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
                        Maps.MapDirector.Instance?.HostTick(Runner.DeltaTime);
                        Maps.Pickups.HostTick(this);
                        TakeOverAllies();
                        if (MatchSetup.Zombies)
                        {
                            ReviveDowned();
                            _zombies.HostTick();
                            if (MatchSetup.Active == Mode.Versus) Versus.HostTick(this, _zombies);
                        }
                        else
                        {
                            ReviveFallen();
                            if (MatchSetup.War) _war.HostTick();
                            else Objectives.HostTick(this);
                        }
                    }
                    break;
            }
        }

        private PlayerSpawner _spawner;
        private PlayerSpawner Spawner => _spawner != null ? _spawner : _spawner = FindAnyObjectByType<PlayerSpawner>();

        private void ReviveFallen()
        {
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].Health.IsAlive && all[i].RespawnTimer.Expired(Runner)) Revive(all[i]);
        }

        private const float TakeOverSeconds = 1.2f;
        private readonly float[] _fallenFor = new float[MatchSetup.MaxSoldiers];

        /// <summary>
        /// Una persona caida sigue jugando en el companero manejado por la IA mas cercano: ocupa su lugar y su vida,
        /// y el que queda tirado es el de la IA.
        /// </summary>
        private void TakeOverAllies()
        {
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer down = all[i];
                if (down == null || down.IsBot || down.Infected > 0) continue;
                if (down.Health.IsAlive) { _fallenFor[down.Seat] = 0f; continue; }
                _fallenFor[down.Seat] += Runner.DeltaTime;
                if (_fallenFor[down.Seat] < TakeOverSeconds) continue;

                NetworkPlayer bot = null;
                float best = float.MaxValue;
                for (int k = 0; k < all.Count; k++)
                {
                    if (all[k] == null || !all[k].IsBot || all[k].Infected > 0 || !all[k].Health.IsAlive || !NetworkPlayer.Allied(all[k], down)) continue;
                    float d = (all[k].transform.position - down.transform.position).sqrMagnitude;
                    if (d < best) { best = d; bot = all[k]; }
                }
                if (bot == null) continue;   // sin IA viva: sigue la regla normal del modo

                Vector3 fallen = down.transform.position, there = bot.transform.position;
                int health = bot.Health.CurrentHealth;
                Objectives.Dropped(this, bot);
                bot.Movement.Place(fallen);
                bot.Health.Vanish();
                if (!MatchSetup.Zombies) bot.RespawnTimer = TickTimer.CreateFromSeconds(Runner, RespawnFor(bot));
                down.RespawnTimer = default;
                down.Reviving = 0f;
                down.Movement.Place(there);
                down.Health.ReviveWith(health);
                RedesLog.Warn(RedesLog.MATCH, $"Soldier {down.Seat} took over AI soldier {bot.Seat} with {health} health");
                _fallenFor[down.Seat] = 0f;
            }
        }

        private const float ReviveRadius = 2.8f, ReviveSeconds = 2.5f;

        /// <summary>Cooperativo: un caido se levanta donde quedo si un companero se le queda al lado.</summary>
        private void ReviveDowned()
        {
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer down = all[i];
                if (down == null || down.Infected > 0) continue;
                if (down.Health.IsAlive) { down.Reviving = 0f; continue; }
                bool helped = false, lifeline = false;
                for (int k = 0; k < all.Count; k++)
                {
                    if (all[k] == null || all[k].Infected > 0 || !all[k].Health.IsAlive) continue;
                    Vector3 to = all[k].transform.position - down.transform.position;
                    to.y = 0f;
                    if (to.magnitude >= ReviveRadius) continue;
                    helped = true;
                    lifeline |= Survivor.Has(all[k], Card.Lifeline);
                }
                down.Reviving = Mathf.Clamp01(down.Reviving + Runner.DeltaTime / ReviveSeconds * (helped ? (lifeline ? 2f : 1f) : -0.5f));
                if (down.Reviving < 1f) continue;
                down.Reviving = 0f;
                down.Health.Revive(0.5f);
            }
        }

        public void Revive(NetworkPlayer soldier)
        {
            if (Spawner == null) return;
            soldier.RespawnTimer = default;
            soldier.Movement.Place(Spawner.SpawnPoint(soldier.Seat));
            soldier.Health.Revive();
        }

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
            if (enemy) War.Xp(attacker.Team, 8);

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

        private static float RespawnFor(Redes.Player.NetworkPlayer soldier) =>
            MatchSetup.Active == Mode.Rts && MatchSetup.RtsLevel > 0 && soldier.Seat >= Story.Allies ? Story.RivalRespawn : RespawnSeconds;

        private void FinishByTimeUp()
        {
            switch (MatchSetup.Active)
            {
                case Mode.Escort: Finish(PlayerTeam.Red, -1, false); break;   // no llego a destino
                case Mode.Survival:
                case Mode.Versus:
                case Mode.Campaign: Finish(PlayerTeam.Blue, -1, false); break;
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
            string detail = story != null ? $"CHAPTER {Level} · {story.Name}" + (won && Level == Story.Chapters ? " · THE WAR IS OVER" : "") : MatchSetup.Active == Mode.Versus ? (won ? "THE SURVIVORS HELD OUT" : "THE INFECTED TOOK THEM ALL") : MatchSetup.Active == Mode.Survival ? $"WAVE {Wave}" : MatchSetup.Active == Mode.Campaign ? report : MatchSetup.War ? $"BASES  BLUE {War.CoreHealth(this, PlayerTeam.Blue)}%  -  {War.CoreHealth(this, PlayerTeam.Red)}% RED" : MatchSetup.Active == Mode.Solo ? $"FIRST TO {MatchSetup.ScoreToWin} KILLS" :
                MatchSetup.Active == Mode.Escort ? (won ? "THE LIMO ARRIVED" : "THE LIMO WAS STOPPED") : $"BLUE {ScoreBlue}  -  {ScoreRed} RED";
            RedesLog.Warn(RedesLog.MATCH, $"Announcing result: team={winnerTeam} seat={winnerSeat} draw={draw} {detail}");
            RpcAnnounceResult(winnerTeam, winnerSeat, draw, Level, detail, played);
        }

        /// <summary>Nombre del capitulo, tiempo y estrellas segun cuantas veces cayo alguien del equipo.</summary>
        private string CampaignReport(bool won)
        {
            string name = Modes.Campaign.At(Level).Name;
            if (!won) return name;
            int seconds = Mathf.RoundToInt(Elapsed), stars = _downs == 0 ? 3 : _downs <= 3 ? 2 : 1;
            return $"{name} · {seconds / 60}:{seconds % 60:00} · {stars}/3 STARS";
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcAnnounceResult(PlayerTeam team, int seat, NetworkBool draw, int level, string detail, float played)
        {
            bool Wins(int who) => team != PlayerTeam.None ? MatchSetup.TeamOf(who) == team : who == seat;
            var local = Redes.Player.PlayerRegistry.Local;
            bool good = local != null && Wins(local.Seat);
            // Cada equipo anota en el ranking a la persona que juega en el.
            if (local != null) StartCoroutine(Ranking.Send(local.Nickname, MatchSetup.Active, local.Kills, local.BestStreak, !draw && good, played));
            PlayResultSound(draw || good || SplitScreen.Split ? _winSound : _loseSound);

            string Title(bool mine)
            {
                if (draw) return "DRAW";
                if (MatchSetup.Coop)
                    return !mine ? "OVERRUN" : MatchSetup.Active == Mode.Survival ? "YOU SURVIVED!" :
                        level + 1 >= MatchSetup.CampaignLevels ? "CAMPAIGN COMPLETE!" : $"LEVEL {level + 1} COMPLETE!";
                return mine ? "YOU WIN!" : "YOU LOSE";
            }

            var view = ResolveMatchController();
            string first = Title(Wins(0)), second = Title(Wins(1)), single = Title(good);
            MatchResult result = draw ? MatchResult.Draw : good ? MatchResult.Win : MatchResult.Lose;
            void Show()
            {
                if (SplitScreen.Split) view?.NotifySplitResult(first, second, detail);
                else view?.NotifyResult(result, single, detail);
            }

            // Primero la escena final; el resultado aparece cuando termina.
            if (MatchSetup.Active == Mode.Campaign && good)
            {
                CinematicView.Play(Campaign.Outro(level), Maps.MapDefs.Center(Maps.MapDefs.Active));
                StartCoroutine(AfterCinematic(Show));
            }
            else Show();
        }

        private static System.Collections.IEnumerator AfterCinematic(System.Action then)
        {
            while (CinematicView.Busy) yield return null;
            then();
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
                    RadioView.Say(Campaign.At(Level).Beats[Beat - 1].Line);
                if (CallCount != _calls)
                {
                    bool fresh = CallCount > _calls;
                    _calls = CallCount;
                    if (fresh && MatchSetup.Zombies && CallId > 0 && CallId < Zombies.Calls.Length) RadioView.Say(Zombies.Calls[CallId]);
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
                if (_cinematicPlayed) CinematicView.Stop();
                EnterMatchView();
            }
        }

        private void EnterMatchView() => FindAnyObjectByType<GameFlowController>()?.EnterMatch();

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
            if (VFXManager.Instance != null)
            {
                Quaternion rotation = normal != Vector3.zero ? Quaternion.LookRotation(normal) : Quaternion.identity;
                VFXManager.Instance.PlaySpark(position, rotation);
            }
            Redes.Art.Wobble.HitAround(position, 1.5f);   // lo que recibe el tiro rebota

            foreach (Collider hit in Physics.OverlapSphere(position, SparkFeedbackRadius))
            {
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

        /// <summary>Arranca la revancha cuando todos los que siguen conectados la pidieron.</summary>
        private bool CheckRematch()
        {
            if (_rematching || _rematch.Count == 0) return _rematching;
            _rematch.RemoveWhere(p => !p.IsNone && !Runner.ActivePlayers.Contains(p));
            ReadyForRematchCount = _rematch.Count;
            if (_rematch.Count < (SplitScreen.Enabled ? 1 : Humans)) return false;
            _rematching = true;
            StartCoroutine(RematchSequence());
            return true;
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcBroadcastOpponentReady(PlayerRef readyPlayer)
        {
            if (Runner.LocalPlayer == readyPlayer || (readyPlayer.IsNone && Object.HasStateAuthority)) return;
            ResolveMatchController()?.UpdateRematchStatus("Rematch? Press Retry");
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

            ResolveMatchController()?.UpdateRematchStatus("The host left");
            StartCoroutine(ReturnToLobbyAfterDelay());
        }

        private PlayerRef HostRef => Runner.ActivePlayers.FirstOrDefault(p => p.PlayerId == 1);

        private IEnumerator ReturnToLobbyAfterDelay()
        {
            yield return new WaitForSeconds(AutoReturnDelaySeconds);
            FindAnyObjectByType<GameFlowController>()?.TriggerReturnToLobby();
        }

        private IEnumerator RematchSequence()
        {
            RpcBroadcastRematchStatus("Please wait, loading...");
            yield return new WaitForSeconds(RematchLoadingSeconds);

            RpcBroadcastRematchStatus("Match restarted");
            yield return new WaitForSeconds(RematchStartSeconds);

            ReadyForRematchCount = 0;
            int sceneIndex = SceneManager.GetActiveScene().buildIndex;
            RedesLog.Info(RedesLog.MATCH, $"Reloading scene {sceneIndex} for the rematch");
            _restartAfterReload = true;
            Runner.LoadScene(SceneRef.FromIndex(sceneIndex));
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcBroadcastRematchStatus(string text) => ResolveMatchController()?.UpdateRematchStatus(text);

        private MatchController ResolveMatchController()
        {
            if (_matchController == null) _matchController = FindAnyObjectByType<MatchController>();
            return _matchController;
        }

        private void PlayResultSound(AudioClip clip)
        {
            if (clip == null || Camera.main == null) return;
            Redes.Views.Sfx.Play(clip, SoundVolume, null, 0f, true);
            StartCoroutine(DuckMusic());
        }

        /// <summary>Arranca el tema cuando deja de ser sala de espera. Devuelve si ya manda la musica de la partida.</summary>
        public bool DriveMusic(bool mute)
        {
            if (Phase == MatchPhase.WaitingForPlayers) return false;
            if (_audioSource == null || _audioSource.clip == null) return true;
            _audioSource.mute = mute;
            if (!_musicStarted) { _musicStarted = true; _audioSource.Play(); }
            return true;
        }

        private bool _musicStarted;

        /// <summary>La musica baja mientras suenan las campanas del resultado (estan en otro tono) y despues vuelve.</summary>
        private System.Collections.IEnumerator DuckMusic()
        {
            for (float t = 0f; t < 4f; t += Time.unscaledDeltaTime)
            {
                float down = Mathf.Min(Mathf.Clamp01(t / 0.3f), Mathf.Clamp01((4f - t) / 2f));
                _audioSource.volume = MusicVolume * Mathf.Lerp(1f, 0.2f, down);
                yield return null;
            }
            _audioSource.volume = MusicVolume;
        }
    }
}
