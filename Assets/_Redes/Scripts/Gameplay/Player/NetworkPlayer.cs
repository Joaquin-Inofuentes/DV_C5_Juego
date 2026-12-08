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
        public float HealthProgress => _health != null ? (float)_health.CurrentHealth / GameConstants.DEFAULT_MAX_HEALTH : 1f;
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

        [Networked] private NetworkButtons _previousButtons { get; set; }

        private void OnTeamChangedRender()
        {
            ReportTeam();
        }

        private void ReportTeam()
        {
            GetComponent<TeamVisual>()?.Apply(Team);
            RedesLog.Info(RedesLog.SYNC, $"team of player#{Object.InputAuthority.PlayerId} = {Team} (seen on {RedesLog.Peer})");
        }

        /// <summary>Host only: the first player draws a random team, the second gets the opposite one.</summary>
        private void AssignTeam()
        {
            PlayerTeam taken = PlayerTeam.None;
            foreach (PlayerRef other in Runner.ActivePlayers)
            {
                if (other == Object.InputAuthority) continue;

                var otherPlayer = PlayerLookup.Find(Runner, other)?.GetComponent<NetworkPlayer>();
                if (otherPlayer != null && otherPlayer.Team != PlayerTeam.None) taken = otherPlayer.Team;
            }

            Team = taken == PlayerTeam.None
                ? (Random.value < 0.5f ? PlayerTeam.Red : PlayerTeam.Blue)
                : (taken == PlayerTeam.Red ? PlayerTeam.Blue : PlayerTeam.Red);
            RedesLog.Info(RedesLog.MATCH, $"Host assigned team {Team} to player {Object.InputAuthority}");
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RpcSetNickname(string nickname)
        {
            // Host resolves duplicates so every player ends up with a unique nickname.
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
            var cursor = FindFirstObjectByType<Redes.Views.CustomCursorView>();
            if (cursor != null)
            {
                cursor.TriggerHit();
            }
        }

        public override void Spawned()
        {
            GameMessages.PlayerStarted(Object.InputAuthority);

            if (_eventBus != null)
            {
                _eventBus.TriggerSpawned();
            }

            if (Object.HasInputAuthority)
            {
                RedesLog.Info(RedesLog.PLAYER, $"Sending nickname '{GameFlowController.LocalUsername}' for player {Object.InputAuthority} to the host");
                RpcSetNickname(GameFlowController.LocalUsername);
            }

            if (Object.HasStateAuthority) AssignTeam();
            if (Team != PlayerTeam.None) ReportTeam();

            if (Object.HasInputAuthority)
            {
                var pc = FindFirstObjectByType<Redes.Controllers.HudController>();
                pc?.Bind(this);
                UpdateCamera();
            }
        }

        private void UpdateCamera()
        {
            if (Camera.main == null) return;
            Camera.main.transform.position = transform.position + new Vector3(0, 15f, -10f) + Views.CameraShake.Offset;
            Camera.main.transform.rotation = Quaternion.Euler(60f, 0, 0);
        }

        public override void Render()
        {
            if (Object.HasInputAuthority)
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
            if (GetInput(out NetworkInputData data))
            {
                var pressed = data.Buttons.GetPressed(_previousButtons);
                _previousButtons = data.Buttons;

                if (pressed.IsSet(InputButton.Fire))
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
