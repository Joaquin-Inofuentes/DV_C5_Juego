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

        [Networked] public int WeaponIndex { get; set; }
        [Networked] public int WeaponAmmo { get; set; }
        [Networked] public TickTimer DamageBoost { get; set; }

        private PlayerEventBus _playerEventBus;
        private NetworkPlayer _self;

        public Maps.Weapon Weapon => Maps.Weapon.All[Mathf.Clamp(WeaponIndex, 0, Maps.Weapon.All.Length - 1)];
        public bool IsBoosted => Runner != null && !DamageBoost.ExpiredOrNotRunning(Runner);
        public void Boost(float seconds) => DamageBoost = TickTimer.CreateFromSeconds(Runner, seconds);

        public void Equip(int index)
        {
            WeaponIndex = index;
            WeaponAmmo = Maps.Weapon.All[index].Ammo;
            if (Modes.Mods.Has(_self, Modes.Mod.Extended)) WeaponAmmo = WeaponAmmo * 3 / 2;
        }

        public bool IsShooting => !ShootTimer.ExpiredOrNotRunning(Runner);

        private void Awake()
        {
            _playerEventBus = GetComponent<PlayerEventBus>();
            _self = GetComponent<NetworkPlayer>();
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
            if (_self == null || !_self.Health.IsAlive) return;   // un caido no dispara

            if (WeaponIndex != 0)
            {
                if (!ShootTimer.ExpiredOrNotRunning(Runner)) return;
            }
            else if (_ammo != null && !_ammo.TryConsume())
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
                Maps.Weapon weapon = Weapon;
                Quaternion aim = _self.IsBot ? _muzzle.rotation : AutoAim(_muzzle.rotation);
                for (int i = 0; i < weapon.Pellets; i++) SpawnProjectile(weapon, aim, (i - (weapon.Pellets - 1) / 2f) * weapon.Spread);
            }

            ShootCount++;
            ShootTimer = TickTimer.CreateFromSeconds(Runner, (WeaponIndex == 0 ? FIRE_COOLDOWN_SECONDS : Weapon.Cooldown) * (Modes.Mods.Has(_self, Modes.Mod.Rapid) ? 0.8f : 1f) / _self.Haste);
            if (WeaponIndex != 0 && --WeaponAmmo <= 0) WeaponIndex = 0;

            if (_eventBus != null) _eventBus.TriggerPlayerShooting(Object.InputAuthority);

            GameMessages.PlayerShot(Object.InputAuthority);
        }

        /// <summary>El host sabe si este jugador apunta con el dedo: lo manda su propio control.</summary>
        public bool TouchAim { get; set; }

        /// <summary>Autoapuntado: el disparo se corrige hacia el enemigo que elige <see cref="Combat.AimAssist"/>.</summary>
        private Quaternion AutoAim(Quaternion rotation) =>
            Combat.AimAssist.Find(Runner.GetPhysicsScene(), _self, _muzzle.position, rotation * Vector3.forward, TouchAim, out Vector3 way)
                ? Quaternion.LookRotation(way) : rotation;

        private void SpawnProjectile(Maps.Weapon weapon, Quaternion aim, float angle)
        {
            int damage = Modes.WarEconomy.Boost(_self.Team, weapon.Damage * (IsBoosted ? 2 : 1));
            if (Modes.Mods.Has(_self, Modes.Mod.Hollow)) damage = damage * 5 / 4;
            damage = Mathf.RoundToInt(damage * _self.Power);
            int pierce = weapon.Pierce + (Modes.Mods.Has(_self, Modes.Mod.Pierce) ? 1 : 0);
            int owner = _self.Seat;
            var bullet = Runner.Spawn(_projectilePrefab, _muzzle.position, Quaternion.Euler(0f, angle, 0f) * aim, PlayerRef.None, (runner, obj) =>
            {
                var projectile = obj.GetComponent<Combat.Projectile>();
                if (projectile != null)
                {
                    projectile.Owner = owner;
                    projectile.ShotDamage = damage;
                    projectile.ShotSpeed = weapon.Speed;
                    projectile.ShotLife = weapon.Life;
                    projectile.ShotBlast = weapon.Blast;
                    projectile.Arm(pierce);
                }
            });

            if (bullet == null)
            {
                RedesLog.Error(RedesLog.COMBAT, $"Runner.Spawn returned null for the projectile of player {owner}");
            }
        }
    }
}
