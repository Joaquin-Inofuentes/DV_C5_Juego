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
        public float HealthProgress => _health != null && Object != null && Object.IsValid ? (float)_health.CurrentHealth / GameConstants.DEFAULT_MAX_HEALTH : 1f;
        public bool IsActive => Object != null && Object.IsValid && _health != null && _health.IsAlive;
        public float ReloadProgress => _ammo != null ? _ammo.ReloadProgress : 1f;
        public bool IsReloading => _ammo != null && _ammo.IsReloading;

        [Networked, OnChangedRender(nameof(OnNicknameChangedRender))] private NetworkString<_16> NetNickname { get; set; }
        public string Nickname => string.IsNullOrEmpty(NetNickname.ToString()) ? $"Player {Object.InputAuthority.PlayerId}" : NetNickname.ToString();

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
        private void RpcSetNickname(string nickname)
        {
            // Host resolves duplicates so every player ends up with a unique nickname.
            nickname = MatchSetup.CleanName(nickname);
            if (nickname.Length == 0) nickname = $"Player {Object.InputAuthority.PlayerId}";
            string finalNickname = nickname;
            int attempts = 1;
            while (IsNicknameTaken(finalNickname))
            {
                attempts++;
                finalNickname = $"{nickname} {attempts}";
            }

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

        public override void Despawned(NetworkRunner runner, bool hasState) => PlayerRegistry.Remove(this);

        public override void Spawned()
        {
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

            if (Object.HasStateAuthority && (IsBot || SplitScreen.Enabled)) NetNickname = IsBot ? $"BOT {Seat + 1}" : $"PLAYER {Seat + 1}";
            else if (SplitScreen.Enabled) { }
            else if (Object.HasInputAuthority)
            {
                RedesLog.Info(RedesLog.PLAYER, $"Sending nickname '{GameFlowController.LocalUsername}' for player {Object.InputAuthority} to the host");
                RpcSetNickname(GameFlowController.LocalUsername);
            }

            if (Object.HasStateAuthority) Team = MatchSetup.TeamOf(Seat);
            ReportTeam();

            if (Object.HasInputAuthority)
            {
                var pc = FindAnyObjectByType<Redes.Controllers.HudController>();
                pc?.Bind(this);
                UpdateCamera();
            }
        }

        private void UpdateCamera()
        {
            if (Camera.main == null) return;
            Vector3 at = transform.position;
            if (MatchSetup.War && Maps.MapDirector.Instance != null)
            {
                // En MOBA y RTS la camara casi no se sale del mapa: sin media pantalla negra junto a la base.
                Vector3 c = Maps.MapDefs.Center(Maps.MapDirector.Instance.Id);
                float x = Mathf.Max(0f, 23.4f - Camera.main.orthographicSize * Camera.main.aspect) + 6f;
                at.x = Mathf.Clamp(at.x, c.x - x, c.x + x);
                at.z = Mathf.Clamp(at.z, c.z - 6f, c.z + 8f);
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
                // Caido se sigue mandando tropas, pero no se dispara ni se recarga.
                if (!_health.IsAlive) return;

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
