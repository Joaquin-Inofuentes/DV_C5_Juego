using Fusion;
using UnityEngine;
using Redes.Core;
using Redes.Photon;
using Redes.Controllers;
using Redes.Views;

namespace Redes.Player
{
    /// <summary>
    /// Root NetworkBehaviour of the player prefab. It only wires the sibling systems together,
    /// routes input to them and binds the local controls; each mechanic lives in its own component.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkPlayer : NetworkBehaviour, Models.IEntityDisplayModel
    {
        public Vector3 WorldPosition => transform.position;
        public float HealthProgress => _health != null && Object != null && Object.IsValid ? (float)_health.CurrentHealth / Mathf.Max(GameConstants.DEFAULT_MAX_HEALTH, _health.MaxHealth) : 1f;
        public bool IsActive => Object != null && Object.IsValid && _health != null && _health.IsAlive;
        public float ReloadProgress => _ammo != null ? _ammo.ReloadProgress : 1f;
        public bool IsReloading => _ammo != null && _ammo.IsReloading;

        [Networked, OnChangedRender(nameof(OnNicknameChangedRender))] private NetworkString<_32> NetNickname { get; set; }
        public string Nickname => string.IsNullOrEmpty(NetNickname.ToString()) ? $"Jugador {Object.InputAuthority.PlayerId}" : Hue > 0 && (Hues.IsName(NetNickname.ToString()) || (!IsBot && NetNickname.ToString().StartsWith("JUGADOR "))) ? Hues.Names[Hue - 1] : NetNickname.ToString();

        /// <summary>Color propio + 1 (0 = todavia sin repartir). No hay dos soldados con el mismo.</summary>
        [Networked] public int Hue { get; set; }

        /// <summary>Bajas seguidas: se pierde la racha si pasa StreakWindow sin matar a nadie.</summary>
        [Networked] public int Streak { get; set; }
        [Networked] public int BestStreak { get; set; }
        [Networked] private TickTimer StreakTimer { get; set; }
        [Networked] private TickTimer FrenzyTimer { get; set; }
        /// <summary>Bajas sin morir: cada cinco suben la velocidad y la cadencia por un rato (Balance/StreakRules).</summary>
        [Networked] public int Spree { get; set; }
        [Networked] private TickTimer SpreeTimer { get; set; }
        [Networked] public int Deaths { get; set; }
        public int SpreeTier => Runner != null && !SpreeTimer.ExpiredOrNotRunning(Runner) ? Balance.StreakRules.Tier(Spree) : 0;
        public const float StreakWindow = 1f, FrenzySeconds = 3f;
        public const int FrenzyAt = Balance.StreakRules.ComboCap;
        public bool InFrenzy => Runner != null && !FrenzyTimer.ExpiredOrNotRunning(Runner);
        public float SpreeBonus => Runner == null ? 0f : Balance.StreakRules.Bonus(Spree, SpreeTimer.RemainingTime(Runner) ?? 0f);
        /// <summary>Cuanto mas rapido y cuanto mas fuerte se esta por la racha.</summary>
        /// <summary>Modo bestia: cinco bajas en cinco segundos; el doble de velocidad y de dano.</summary>
        [Networked] private TickTimer BeastTimer { get; set; }
        private readonly Balance.KillBurst _burst = new Balance.KillBurst();
        public bool Beast => Runner != null && !BeastTimer.ExpiredOrNotRunning(Runner);
        public float Haste => Balance.StreakRules.Haste(Streak, InFrenzy, SpreeBonus);
        public float Power => (1f + Mathf.Min(Streak, FrenzyAt) * 0.02f + (InFrenzy ? 0.6f : 0f)) * (Beast ? Balance.CombatRules.BeastFactor : 1f);

        /// <summary>Host: una baja de este soldado.</summary>
        public void ScoreKill()
        {
            Kills++;
            if (StreakTimer.ExpiredOrNotRunning(Runner)) Streak = 0;
            Streak++;
            if (_burst.Add((float)Runner.SimulationTime)) BeastTimer = TickTimer.CreateFromSeconds(Runner, Balance.CombatRules.BeastSeconds);
            BestStreak = Mathf.Max(BestStreak, Streak);
            Spree = Balance.StreakRules.AfterKill(Spree, SpreeTimer.ExpiredOrNotRunning(Runner));
            SpreeTimer = TickTimer.CreateFromSeconds(Runner, Balance.StreakRules.Seconds);
            if (Spree % Balance.StreakRules.Every == 0) RedesLog.Info(RedesLog.MATCH, $"Racha de {Spree}: nivel {Balance.StreakRules.Tier(Spree)} para el puesto {Seat}");
            StreakTimer = TickTimer.CreateFromSeconds(Runner, StreakWindow);
            if (Streak % FrenzyAt == 0) FrenzyTimer = TickTimer.CreateFromSeconds(Runner, FrenzySeconds);
        }

        /// <summary>Host: cayo. Se anota y se corta la racha.</summary>
        public void ScoreDeath() { Deaths++; Spree = 0; Streak = 0; _burst.Reset(); BeastTimer = TickTimer.None; }

        private bool HueTaken(int hue)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i] != this && all[i].Object != null && all[i].Object.IsValid && all[i].Hue == hue + 1) return true;
            return false;
        }

        /// <summary>Host: le da el color pedido, o el primero libre. Una persona le puede sacar el color a la IA.</summary>
        private void TakeHue(int wanted)
        {
            var all = PlayerRegistry.All;
            NetworkPlayer bot = null;
            for (int i = 0; i < all.Count; i++)
                if (!IsBot && all[i] != null && all[i] != this && all[i].IsBot && all[i].Hue == wanted + 1) bot = all[i];
            int hue = wanted;
            if (bot == null)
                for (int i = 0; i < Hues.Count && HueTaken(hue); i++) hue = (wanted + i + 1) % Hues.Count;
            Hue = hue + 1;
            if (bot != null) bot.TakeHue((wanted + 1) % Hues.Count);
        }

        private void OnNicknameChangedRender()
        {
            RedesLog.Info(RedesLog.PLAYER, $"Player {Object.InputAuthority} nickname synchronized: {NetNickname}");

            // In Host-Client mode PlayerId 1 is the host that created the room.
            if (Runner != null && Runner.SessionInfo.IsValid && Object.InputAuthority.PlayerId != 1)
            {
                RedesLog.Info(RedesLog.PLAYER, $"Player {NetNickname} joined room {Runner.SessionInfo.Name}");
            }
        }

        [Header("Player systems (auto-assigned by the Prefab tool on the same prefab)")]
        [SerializeField] private PlayerMovement  _movement;
        [SerializeField] private PlayerShooting  _shooting;
        [SerializeField] private PlayerHealth    _health;
        [SerializeField] private AmmoSystem      _ammo;
        [SerializeField] private PlayerEventBus  _eventBus;
        [SerializeField] private PlayerCrouch    _crouch;
        [SerializeField] private PlayerTeleport  _teleport;

        public PlayerMovement Movement  => _movement;
        public PlayerShooting Shooting  => _shooting;
        public PlayerHealth   Health    => _health;
        public AmmoSystem     Ammo      => _ammo;
        public PlayerEventBus EventBus  => _eventBus;
        public PlayerCrouch   Crouch    => _crouch;
        public PlayerTeleport Teleport  => _teleport;

        [Networked, OnChangedRender(nameof(OnTeamChangedRender))] public PlayerTeam Team { get; set; }

        /// <summary>Puesto 0..7, distinto para cada soldado (personas y bots).</summary>
        [Networked] public int Seat { get; set; }
        [Networked] public NetworkBool IsBot { get; set; }
        [Networked] public int Kills { get; set; }
        /// <summary>0..1 mientras un companero lo esta levantando (modos de zombies).</summary>
        [Networked] public float Reviving { get; set; }
        /// <summary>Host: cuando vuelve a la pelea.</summary>
        [Networked] public TickTimer RespawnTimer { get; set; }

        // ---- supervivientes (modos de zombies) ----
        /// <summary>Hueco del zombie que lo tiene agarrado + 1; 0 = libre.</summary>
        [Networked] public int HeldBy { get; set; }
        /// <summary>Cuanto lleva forcejeado contra el perro que lo muerde (0 a Zombies.MashNeeded).</summary>
        [Networked] public int Escape { get; set; }
        /// <summary>Hacia donde lo arrastra mientras lo tiene.</summary>
        [Networked] public Vector3 Pull { get; set; }
        [Networked] public TickTimer SlowTimer { get; set; }
        [Networked] public TickTimer BlindTimer { get; set; }
        [Networked] private TickTimer MeleeTimer { get; set; }
        /// <summary>Arma cuerpo a cuerpo (indice en MeleeWeapons) y cuantos golpes dio, para animarlos.</summary>
        [Networked] public int Melee { get; set; }
        [Networked] public int MeleeCount { get; set; }
        [Networked] public int Coins { get; set; }
        /// <summary>Accesorios del arma (bits de Mod) y cartas que puso en su mazo (0 = todas).</summary>
        [Networked] public int ModBits { get; set; }
        [Networked] public int Deck { get; set; }
        [Networked] public int ShopPage { get; set; }
        [Networked] public NetworkBool Ready { get; set; }
        /// <summary>Versus: que infectado maneja (0 = sobreviviente).</summary>
        [Networked] private int NetInfected { get; set; }
        /// <summary>Qué infectado es (0: soldado). Leer a quien ya se fue devuelve 0 en vez de lanzar un error.</summary>
        public int Infected { get => IsSpawned ? NetInfected : 0; set => NetInfected = value; }
        [Networked] public TickTimer AbilityTimer { get; set; }
        [Networked] public TickTimer DashTimer { get; set; }
        [Networked] public Vector3 Dash { get; set; }
        [Networked] public int Carried { get; set; }
        [Networked] public int Thrown { get; set; }
        [Networked] public int CardBits { get; set; }
        [Networked] public int PickedRound { get; set; }
        [Networked] public int Downs { get; set; }
        [Networked] public NetworkBool Carrying { get; set; }

        public bool Slowed => Runner != null && !SlowTimer.ExpiredOrNotRunning(Runner);
        public bool Blinded => Runner != null && !BlindTimer.ExpiredOrNotRunning(Runner);
        public void Slow(float seconds) => SlowTimer = TickTimer.CreateFromSeconds(Runner, seconds);
        public void Blind(float seconds) => BlindTimer = TickTimer.CreateFromSeconds(Runner, seconds);

        public void ResetSurvivor()
        {
            HeldBy = CardBits = PickedRound = Downs = Infected = ShopPage = 0;
            Coins = Modes.Shop.StartCoins;
            ModBits = 0;
            Melee = Modes.MeleeWeapons.Start;
            Ready = false;
            Carried = (int)Modes.Item.Pills;
            Thrown = 0;
            Carrying = false;
            SlowTimer = BlindTimer = default;
        }

        /// <summary>Companeros: no se hacen dano y la flecha no los marca.</summary>
        public static bool Allied(NetworkPlayer a, NetworkPlayer b) => a == b || (a.Team != PlayerTeam.None && a.Team == b.Team);

        [Networked] private NetworkButtons _previousButtons { get; set; }

        private void OnTeamChangedRender()
        {
            ReportTeam();
        }

        private void ReportTeam()
        {
            GetComponent<TeamVisual>()?.Apply(Team, Seat);
            RedesLog.Info(RedesLog.SYNC, $"team of player#{Object.InputAuthority.PlayerId} = {Team} (seen on {RedesLog.Peer})");
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RpcSetHue(int hue) => TakeHue(Mathf.Clamp(hue, 0, Hues.Count - 1));

        /// <summary>Apreto SIGUIENTE en la tabla del final.</summary>
        [Networked] public NetworkBool ReadyNext { get; set; }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RpcSetDeck(int deck) => Deck = deck;

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RpcSetNickname(string nickname)
        {
            // Host resolves duplicates so every player ends up with a unique nickname.
            nickname = MatchSetup.CleanName(nickname);
            if (nickname.Length == 0) nickname = $"Jugador {Object.InputAuthority.PlayerId}";
            // Nombres unicos en la sala: si ya esta, le toca otro de la lista.
            string finalNickname = IsNicknameTaken(nickname) ? PlayerName.Other(nickname, IsNicknameTaken) : nickname;

            NetNickname = finalNickname;
            RedesLog.Info(RedesLog.PLAYER, $"Player {Object.InputAuthority} nickname set to '{finalNickname}'");
        }

        private bool IsNicknameTaken(string nickname)
        {
            foreach (var otherPlayer in Runner.ActivePlayers)
            {
                if (otherPlayer == Object.InputAuthority) continue;

                var otherNetworkPlayer = PlayerLookup.Find(Runner, otherPlayer)?.GetComponent<NetworkPlayer>();
                if (otherNetworkPlayer != null && otherNetworkPlayer != this && otherNetworkPlayer.Nickname == nickname)
                    return true;
            }
            return false;
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        public void RpcNotifyHitMarker()
        {
            var cursor = FindAnyObjectByType<Redes.Views.CustomCursorView>();
            if (cursor != null)
            {
                cursor.TriggerHit();
            }
        }

        /// <summary>Falso mientras Fusion no termino de crearlo (o ya lo quito): sus datos de red no se pueden leer.</summary>
        public bool IsSpawned { get; private set; }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            IsSpawned = false;
            PlayerRegistry.Remove(this);
        }

        public override void Spawned()
        {
            IsSpawned = true;
            PlayerRegistry.Add(this);

            // Equipos lentos (tactil): el cliente no predice ni resimula, solo interpola lo que manda el host.
            // Cambia algo de latencia propia por no perder cientos de milisegundos en cada frame.
            if (!Object.HasStateAuthority && TouchSticks.Active) Runner.SetIsSimulated(Object, false);
            Redes.Gameplay.ClientPhysics.SetIdle(!Runner.IsServer && TouchSticks.Active);
            GameMessages.PlayerStarted(Object.InputAuthority);

            if (_eventBus != null)
            {
                _eventBus.TriggerSpawned();
            }

            if (Object.HasStateAuthority && (IsBot || SplitScreen.Enabled)) NetNickname = IsBot ? $"BOT {Seat + 1}" : SplitScreen.Split && Seat == 1 ? PlayerName.Other(PlayerName.Current) : PlayerName.Current;
            else if (SplitScreen.Enabled) { }
            else if (Object.HasInputAuthority)
            {
                RedesLog.Info(RedesLog.PLAYER, $"Sending nickname '{GameFlowController.LocalUsername}' for player {Object.InputAuthority} to the host");
                RpcSetNickname(PlayerName.Current);
                RpcSetDeck(Modes.Survivor.SavedDeck);
                RpcSetHue(Hues.Saved);
            }

            if (Object.HasStateAuthority)
            {
                Team = MatchSetup.TeamOf(Seat);
                if (IsBot) TakeHue((Seat + Hues.Saved) % Hues.Count);
                else if (SplitScreen.Enabled) TakeHue(SplitScreen.Split && Seat == 1 ? (Hues.Saved + 1) % Hues.Count : Hues.Saved);
                if (Melee == 0) Melee = Modes.MeleeWeapons.Start;
                if (!IsBot && SplitScreen.Enabled) Deck = Modes.Survivor.SavedDeck;
            }
            ReportTeam();

            if (Object.HasInputAuthority)
            {
                var pc = FindAnyObjectByType<Redes.Controllers.HudController>();
                pc?.Bind(this);
                UpdateCamera();
            }
        }

        /// <summary>Host: botones de superviviente. Devuelve false si en este momento no puede disparar.</summary>
        private bool Survive(NetworkInputData data, NetworkButtons pressed)
        {
            var match = MatchNetworkController.Instance;
            if (!Object.HasStateAuthority || match == null) return HeldBy == 0 && !Carrying;

            if (PickedRound < match.CardRound)
            {
                if (pressed.IsSet(InputButton.BuySoldier)) Modes.Survivor.Pick(match, this, 0);
                else if (pressed.IsSet(InputButton.BuyTank)) Modes.Survivor.Pick(match, this, 1);
                else if (pressed.IsSet(InputButton.Order)) Modes.Survivor.Pick(match, this, 2);
            }
            else if (Modes.Zombies.InStore(match.Refuge, match.RefugeSpot, transform.position))
            {
                if (pressed.IsSet(InputButton.BuySoldier)) Modes.Shop.Buy(this, Modes.Shop.At(ShopPage, 0));
                else if (pressed.IsSet(InputButton.BuyTank)) Modes.Shop.Buy(this, Modes.Shop.At(ShopPage, 1));
                else if (pressed.IsSet(InputButton.Order)) Modes.Shop.Buy(this, Modes.Shop.At(ShopPage, 2));
                if (pressed.IsSet(InputButton.More)) ShopPage = (ShopPage + 1) % Modes.Shop.Pages;
            }
            if (match.Refuge && pressed.IsSet(InputButton.Ready)) Ready = !Ready;
            if (pressed.IsSet(InputButton.Ping)) Modes.Survivor.Ping(match, new Vector3(data.AimDirection.x, 0f, data.AimDirection.y));
            if (HeldBy != 0) return false;
            if (pressed.IsSet(InputButton.Use)) Modes.Survivor.Use(this);
            if (Carrying) return false;
            if (pressed.IsSet(InputButton.Throw)) Modes.Survivor.Throw(match.Horde, this, new Vector3(data.AimDirection.x, 0f, data.AimDirection.y));
            return true;
        }

        private static float _baseView;

        private void UpdateCamera()
        {
            if (Camera.main == null) return;
            // En vertical (o casi cuadrada) entra muy poco a lo ancho: se aleja la camara, hasta el doble.
            if (_baseView <= 0f) _baseView = Camera.main.orthographicSize;
            Camera.main.orthographicSize = _baseView * Mathf.Clamp(1.33f / Camera.main.aspect, 1f, 2f);
            Vector3 at = transform.position;
            if (MatchSetup.War && Maps.MapDirector.Instance != null)
            {
                // En MOBA y RTS la camara casi no se sale del mapa: sin media pantalla negra junto a la base.
                Vector3 c = Maps.MapDefs.Center(Maps.MapDirector.Instance.Id);
                float x = Mathf.Max(0f, Maps.MapDefs.HalfX + 1.4f - Camera.main.orthographicSize * Camera.main.aspect) + 6f;
                at.x = Mathf.Clamp(at.x, c.x - x, c.x + x);
                at.z = Mathf.Clamp(at.z, c.z - 6f * Maps.MapDefs.ScaleZ * 2f, c.z + 8f * Maps.MapDefs.ScaleZ * 1.5f);
            }
            Camera.main.transform.position = at + new Vector3(0, 15f, -10f) + Views.CameraShake.Offset;
            Camera.main.transform.rotation = Quaternion.Euler(60f, 0, 0);
        }

        public override void Render()
        {
            if (Object.HasInputAuthority && !SplitScreen.Split)   // en partida la camara la maneja SplitScreenView
            {
                UpdateCamera();
            }
        }

        public override void FixedUpdateNetwork()
        {
            // La racha vuelve a 0 en cuanto pasa la ventana sin matar.
            if (Object.HasStateAuthority && Streak > 0 && StreakTimer.ExpiredOrNotRunning(Runner)) Streak = 0;
            // Block movement and shooting until both players are connected.
            if (Runner == null || !Runner.IsRunning || !MatchRules.IsPlaying)
            {
                return;
            }

            // Crouch and teleport read their buttons themselves in their own FixedUpdateNetwork.
            if (PlayerInputSource.TryGet(this, out NetworkInputData data))
            {
                var pressed = data.Buttons.GetPressed(_previousButtons);
                _previousButtons = data.Buttons;

                if (pressed.IsSet(InputButton.BuySoldier)) Modes.War.Command(this, InputButton.BuySoldier);
                if (pressed.IsSet(InputButton.BuyTank)) Modes.War.Command(this, InputButton.BuyTank);
                if (pressed.IsSet(InputButton.Order)) Modes.War.Command(this, InputButton.Order);
                if (MatchSetup.War && pressed.IsSet(InputButton.More)) Modes.War.Command(this, InputButton.More);
                if (MatchSetup.War && pressed.IsSet(InputButton.Ready)) Modes.War.Command(this, InputButton.Ready);
                // Caido se sigue mandando tropas, pero no se dispara ni se recarga.
                if (!_health.IsAlive) return;
                if (Maps.Weather.Carries(HeldBy))   // en el aire no se dispara: solo se forcejea
                {
                    if (HeldBy == Maps.Weather.Whirled && Object.HasStateAuthority && (pressed.IsSet(InputButton.Shove) || pressed.IsSet(InputButton.Fire))) Escape++;
                    return;
                }

                var aim = new Vector3(data.AimDirection.x, 0f, data.AimDirection.y);
                if (Infected > 0)
                {
                    if (Object.HasStateAuthority && (pressed.IsSet(InputButton.Fire) || data.Buttons.IsSet(InputButton.Trigger)))
                        Modes.Versus.Use(this, MatchNetworkController.Instance?.Horde, aim);
                    return;
                }
                // El golpe cuerpo a cuerpo vale en todos los modos.
                // Agarrado: cada toque o disparo cuenta para soltarse.
                if (HeldBy > 0 && pressed.IsSet(InputButton.Fire) && Object.HasStateAuthority) MatchNetworkController.Instance?.Horde?.Mash(this);
                if (pressed.IsSet(InputButton.Shove) && Object.HasStateAuthority && MatchNetworkController.Instance != null)
                {
                    if (HeldBy != 0) MatchNetworkController.Instance.Horde?.Struggle(this);
                    else if (MeleeTimer.ExpiredOrNotRunning(Runner))
                    {
                        MeleeTimer = TickTimer.CreateFromSeconds(Runner, Modes.MeleeWeapons.Of(this).Cooldown);
                        Modes.MeleeWeapons.Swing(this, MatchNetworkController.Instance.Horde);
                    }
                }
                if (MatchSetup.Zombies && !Survive(data, pressed)) return;

                // La ametralladora dispara mientras se mantiene; las demas, por pulsacion.
                if (pressed.IsSet(InputButton.Fire) || (_shooting.Weapon.Automatic && data.Buttons.IsSet(InputButton.Trigger)))
                {
                    _shooting.Fire();
                }

                if (pressed.IsSet(InputButton.Reload))
                {
                    _ammo.StartReload();
                }
            }
        }
    }
}
