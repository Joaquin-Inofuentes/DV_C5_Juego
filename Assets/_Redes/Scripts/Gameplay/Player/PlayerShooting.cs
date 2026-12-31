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

        private const float AimCone = 30f, AimRange = 20f;   // grados en total: 15 a cada lado
        private static readonly Collider[] AimFound = new Collider[512];
        private static readonly RaycastHit[] AimPath = new RaycastHit[32];

        /// <summary>Autoapuntado: el disparo se corrige hacia el enemigo a la vista mas centrado dentro del cono.</summary>
        private Quaternion AutoAim(Quaternion rotation)
        {
            Vector3 from = _muzzle.position, forward = rotation * Vector3.forward;
            forward.y = 0f;
            var physics = Runner.GetPhysicsScene();
            int count = physics.OverlapSphere(from, AimRange, AimFound, -1, QueryTriggerInteraction.Ignore);
            float best = AimCone / 2f;
            Quaternion aim = rotation;
            for (int i = 0; i < count; i++)
            {
                if (!IsEnemy(AimFound[i])) continue;
                Vector3 to = AimFound[i].bounds.center - from;
                to.y = 0f;
                float angle = Vector3.Angle(forward, to);
                if (angle > best || to.sqrMagnitude < 0.5f || Blocked(physics, from, to)) continue;
                best = angle;
                aim = Quaternion.LookRotation(to);
            }
            if (aim != rotation) RedesLog.Info(RedesLog.COMBAT, $"AIM {best:F1} soldier {_self.Seat}");
            return aim;
        }

        private bool IsEnemy(Collider hit)
        {
            var target = hit.GetComponentInParent<Combat.IDamageable>();
            if (target == null || !target.IsAlive) return false;
            var soldier = target as PlayerHealth;
            if (soldier != null)
            {
                var other = soldier.GetComponent<NetworkPlayer>();
                return other != null && other != _self && !NetworkPlayer.Allied(_self, other);
            }
            var unit = target as Modes.UnitTarget;
            if (unit != null) return unit.Team != MatchSetup.TeamOf(_self.Seat);
            return target is Modes.ZombieTarget;   // barriles y cajas no atraen la punteria
        }

        private static bool Blocked(PhysicsScene physics, Vector3 from, Vector3 to)
        {
            int count = physics.Raycast(from, to.normalized, AimPath, to.magnitude, -1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = AimPath[i].collider;
                if (hit.gameObject.layer == Combat.Projectile.OBSTACLE_LAYER || hit.CompareTag("Obstacle") || hit.GetComponentInParent<Combat.DestructibleProp>() != null) return true;
            }
            return false;
        }

        private void SpawnProjectile(Maps.Weapon weapon, Quaternion aim, float angle)
        {
            int damage = Modes.War.Boost(_self.Team, weapon.Damage * (IsBoosted ? 2 : 1));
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
