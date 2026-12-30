using Fusion;
using UnityEngine;
using Redes.Core;

namespace Redes.Player
{
    /// <summary>
    /// Extra mechanic: teleport toward the cursor, clamped to a maximum range, with a cooldown.
    /// The cooldown and the last origin/destination are [Networked] so every client can play the VFX.
    /// </summary>
    public class PlayerTeleport : NetworkBehaviour
    {
        [Networked] public TickTimer  TeleportCooldown    { get; set; }
        [Networked, OnChangedRender(nameof(OnTeleportChangedRender))]
        public Vector3 LastTeleportDest { get; set; }
        [Networked] public Vector3 LastTeleportOrigin { get; set; }

        [Header("Tuning")]
        [SerializeField] private float _range    = GameConstants.TELEPORT_RANGE;
        [SerializeField] private float _cooldown = GameConstants.TELEPORT_COOLDOWN;

        [Header("VFX Prefabs (assigned by the Editor Tool)")]
        [SerializeField] private GameObject _teleportOriginVfxPrefab;
        [SerializeField] private GameObject _teleportDestVfxPrefab;

        private PlayerEventBus _eventBus;

        private void Awake()
        {
            _eventBus = GetComponent<PlayerEventBus>();
        }

        /// <summary>Cooldown progress from 0 (recharging) to 1 (ready).</summary>
        public float CooldownProgress
        {
            get
            {
                if (Runner == null) return 1f;
                float remaining = TeleportCooldown.RemainingTime(Runner) ?? 0f;
                return Mathf.Clamp01(1f - (remaining / _cooldown));
            }
        }

        public bool IsReady => TeleportCooldown.ExpiredOrNotRunning(Runner);

        private NetworkPlayer _player;

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority) return;
            if (_player == null) _player = GetComponent<NetworkPlayer>();
            if (_player.IsBot || !MatchRules.IsPlaying || !_player.Health.IsAlive) return;

            if (Photon.PlayerInputSource.TryGet(this, out Photon.NetworkInputData data))
            {
                bool wantsTeleport = data.Buttons.IsSet(Photon.InputButton.Teleport);

                if (wantsTeleport && TeleportCooldown.ExpiredOrNotRunning(Runner) && (_player == null || _player.HeldBy == 0))
                {
                    ExecuteTeleport(data);
                }
            }
        }

        private void ExecuteTeleport(Photon.NetworkInputData data)
        {
            Vector3 origin = transform.position;

            // AimDirection carries the cursor point on the XZ plane.
            Vector3 targetPoint = new Vector3(data.AimDirection.x, origin.y, data.AimDirection.y);
            Vector3 toTarget = targetPoint - origin;
            Vector3 dest = toTarget.magnitude > _range ? origin + toTarget.normalized * _range : targetPoint;

            var map = Maps.MapDirector.Instance;
            if (map != null) dest = map.Inside(dest);

            // Changing LastTeleportDest triggers OnTeleportChangedRender on every client.
            LastTeleportOrigin = origin;
            LastTeleportDest   = dest;

            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.position = dest;
            if (cc != null) cc.enabled = true;

            TeleportCooldown = TickTimer.CreateFromSeconds(Runner, _cooldown);

            RedesLog.Info(RedesLog.PLAYER, $"Player {Object.InputAuthority} teleported {origin:F1} -> {dest:F1} (cooldown {_cooldown}s)");
        }

        private void OnTeleportChangedRender()
        {
            string context = Object.HasInputAuthority ? "local" : "remote";
            RedesLog.Info(RedesLog.PLAYER, $"Player {Object.InputAuthority} ({context}) teleport VFX {LastTeleportOrigin:F1} -> {LastTeleportDest:F1}");

            PlayTeleportVfx(_teleportOriginVfxPrefab, LastTeleportOrigin);
            PlayTeleportVfx(_teleportDestVfxPrefab, LastTeleportDest);

            _eventBus?.TriggerTeleport(LastTeleportOrigin, LastTeleportDest);
        }

        // Falls back to the shared spark VFX when no prefab is assigned.
        private static void PlayTeleportVfx(GameObject prefab, Vector3 position)
        {
            if (prefab != null)
            {
                Instantiate(prefab, position, Quaternion.identity);
            }
            else if (Views.VFXManager.Instance != null)
            {
                Views.VFXManager.Instance.PlaySpark(position, Quaternion.identity);
            }
        }
    }
}
