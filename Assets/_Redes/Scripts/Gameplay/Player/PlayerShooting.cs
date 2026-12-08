using Fusion;
using UnityEngine;
using Redes.Core;

namespace Redes.Player
{
    /// <summary>
    /// Shooting mechanic. The State Authority (host) spawns Projectile NetworkObjects
    /// and consumes ammo from the sibling AmmoSystem.
    /// </summary>
    public class PlayerShooting : NetworkBehaviour
    {
        private const float FIRE_COOLDOWN_SECONDS = 0.2f;

        [Header("Refs (assigned by the Prefab tool)")]
        [SerializeField] private Transform _muzzle;
        [SerializeField] private NetworkObject _projectilePrefab;
        [SerializeField] private AmmoSystem _ammo;
        [SerializeField] private GameEventBus _eventBus;

        [Networked, OnChangedRender(nameof(OnShootCountChanged))] public int ShootCount { get; set; }
        [Networked] public TickTimer ShootTimer { get; set; }

        private PlayerEventBus _playerEventBus;

        public bool IsShooting => !ShootTimer.ExpiredOrNotRunning(Runner);

        private void Awake()
        {
            _playerEventBus = GetComponent<PlayerEventBus>();
        }

        // Runs on every client so the shoot feedback (UI, animation) is not host-only.
        private void OnShootCountChanged()
        {
            if (_playerEventBus != null)
            {
                _playerEventBus.TriggerShoot();
            }
        }

        /// <summary>Called from the input tick when the fire button is pressed.</summary>
        public void Fire()
        {
            // Only the State Authority spawns network objects.
            if (!Object.HasStateAuthority) return;

            if (_ammo != null && !_ammo.TryConsume())
            {
                if (!_ammo.IsReloading)
                {
                    RedesLog.Info(RedesLog.AMMO, $"Player {Object.InputAuthority} fired with an empty magazine, auto-reloading");
                    _ammo.StartReload();
                }
                return;
            }

            if (_projectilePrefab == null)
            {
                RedesLog.Error(RedesLog.COMBAT, $"Projectile prefab is not assigned on player {Object.InputAuthority}");
            }

            if (_muzzle == null)
            {
                RedesLog.Error(RedesLog.COMBAT, $"Muzzle transform is not assigned on player {Object.InputAuthority}");
            }

            if (_projectilePrefab != null && _muzzle != null)
            {
                SpawnProjectile();
            }

            ShootCount++;
            ShootTimer = TickTimer.CreateFromSeconds(Runner, FIRE_COOLDOWN_SECONDS);

            if (_eventBus != null) _eventBus.TriggerPlayerShooting(Object.InputAuthority);

            GameMessages.PlayerShot(Object.InputAuthority);
        }

        private void SpawnProjectile()
        {
            PlayerRef owner = Object.InputAuthority;
            var bullet = Runner.Spawn(_projectilePrefab, _muzzle.position, _muzzle.rotation, PlayerRef.None, (runner, obj) =>
            {
                var projectile = obj.GetComponent<Combat.Projectile>();
                if (projectile != null)
                {
                    projectile.Owner = owner;
                }
            });

            if (bullet == null)
            {
                RedesLog.Error(RedesLog.COMBAT, $"Runner.Spawn returned null for the projectile of player {owner}");
            }
        }
    }
}
