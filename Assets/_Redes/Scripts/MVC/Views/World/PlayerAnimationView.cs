using UnityEngine;
using Redes.Player;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>
    /// MVC - VIEW. Drives the animator, SFX, muzzle flash and ragdoll. Networked players are driven by
    /// transitions of networked state (shoot count, reload flag, health); offline players by PlayerEventBus.
    /// </summary>
    public class PlayerAnimationView : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator _animator;
        [SerializeField] private PlayerEventBus _eventBus;

        [Header("SFX Clips - Shots (one per player, picked by PlayerId % length)")]
        [SerializeField] private AudioClip[] _shootSounds;

        [Header("SFX Clips - Hit (random on damage)")]
        [SerializeField] private AudioClip[] _ouchSounds;

        [Header("SFX Clips - General")]
        [SerializeField] private AudioClip _reloadSound;
        [SerializeField] private AudioClip _deathSound;
        [SerializeField] private AudioClip _footstepSound;

        private int _cachedPlayerId = 1;

        [Header("Footstep Settings")]
        [SerializeField] private float _footstepInterval = 0.38f;
        private float _footstepTimer;
        private int _lastStep;
        private float _currentMoveSpeed;

        private Redes.Player.NetworkPlayer _netPlayer;
        private PlayerMovement _movement;
        private PlayerShooting _shooting;
        private PlayerHealth _health;
        private AmmoSystem _ammo;

        // Last observed networked values, used to detect transitions.
        private bool _isNetworked;
        private int _lastShootCount;
        private bool _lastIsReloading;
        private int _lastHealth = 100;

        private void Awake()
        {
            _netPlayer = GetComponent<Redes.Player.NetworkPlayer>();
            _movement = GetComponent<PlayerMovement>();
            _shooting = GetComponent<PlayerShooting>();
            _health = GetComponent<PlayerHealth>();
            _ammo = GetComponent<AmmoSystem>();
        }

        private void Start()
        {
            _rig = Redes.Art.SoldierAnimators.Of(gameObject);
            _animator = null;   // el soldado propio reemplaza al modelo animado
            _isNetworked = _netPlayer != null && _netPlayer.Object != null && _netPlayer.Object.IsValid;

            if (_isNetworked)
            {
                // Seed with current networked values so spawning does not fire false transitions.
                _lastShootCount = _shooting != null ? _shooting.ShootCount : 0;
                _lastIsReloading = _ammo != null && _ammo.IsReloading;
                _lastHealth = _health != null ? _health.CurrentHealth : 100;

                _cachedPlayerId = _netPlayer.Object.InputAuthority.PlayerId;
            }
        }

        private void OnEnable()
        {
            if (_eventBus != null)
            {
                _eventBus.OnMove += HandleMove;
                _eventBus.OnShoot += HandleShoot;
                _eventBus.OnReload += HandleReload;
                _eventBus.OnDied += HandleDied;
                _eventBus.OnSpawned += HandleSpawned;
            }
        }

        private void OnDisable()
        {
            if (_eventBus != null)
            {
                _eventBus.OnMove -= HandleMove;
                _eventBus.OnShoot -= HandleShoot;
                _eventBus.OnReload -= HandleReload;
                _eventBus.OnDied -= HandleDied;
                _eventBus.OnSpawned -= HandleSpawned;
            }
        }

        private void Update()
        {
            if (_isNetworked)
            {
                UpdateNetworkedState();
            }
            else
            {
                UpdateOfflineFootsteps();
            }
        }

        private void UpdateNetworkedState()
        {
            if (_netPlayer == null || !_netPlayer.Object.IsValid) return;

            if (_rig.Steps != _lastStep) { _lastStep = _rig.Steps; PlaySound3D(_footstepSound, 0.3f); }
            _rig.Reload(_ammo != null && _ammo.IsReloading ? _ammo.ReloadProgress : -1f);

            DetectShot();
            DetectReload();
            DetectHealthChange();
        }

        private Redes.Art.ISoldierAnimator _rig;
        // Puede pedirse antes de Start: Spawned avisa la aparicion apenas nace el jugador.
        private Redes.Art.ISoldierAnimator Rig => _rig ??= Redes.Art.SoldierAnimators.Of(gameObject);

        private void DetectShot()
        {
            int currentShootCount = _shooting != null ? _shooting.ShootCount : 0;
            if (currentShootCount <= _lastShootCount) return;

            _lastShootCount = currentShootCount;
            RedesLog.Info(RedesLog.VFX, $"Player '{_netPlayer.Nickname}' ({OwnerLabel()}) shot #{currentShootCount}: muzzle flash and shot SFX");

            if (_animator != null)
            {
                _animator.SetFloat("ShootSpeed", 1.0f);
                _animator.SetTrigger("Shoot");
            }

            _rig.Fire();
            Heat(0.16f);
            Redes.Art.LightRig.Flash(transform.position, 6.5f, new Color(0.9f, 0.7f, 0.35f), 0.12f);
            PlayShot();
            PlayMuzzleFlashEffect();
        }

        private void DetectReload()
        {
            bool currentIsReloading = _ammo != null && _ammo.IsReloading;
            if (currentIsReloading == _lastIsReloading) return;

            _lastIsReloading = currentIsReloading;
            if (currentIsReloading)
            {
                PlaySound3D(_reloadSound, 0.8f * 0.3f);   // la recarga tambien al 30 %
            }
        }

        private void DetectHealthChange()
        {
            int currentHealth = _health != null ? _health.CurrentHealth : 100;
            if (currentHealth == _lastHealth) return;
            if (_lastHealth <= 0 && currentHealth > 0) ApplyRespawn();

            if (currentHealth < _lastHealth)
            {
                if (currentHealth <= 0)
                {
                    RedesLog.Info(RedesLog.VFX, $"Player '{_netPlayer.Nickname}' ({OwnerLabel()}) died: death SFX and ragdoll");
                    Vector3 hitForceDir = _health != null ? _health.LastHitDirection : Vector3.up;
                    ApplyDeath(hitForceDir);
                }
                else
                {
                    RedesLog.Info(RedesLog.VFX, $"Player '{_netPlayer.Nickname}' ({OwnerLabel()}) took {_lastHealth - currentHealth} damage, health={currentHealth}: pain SFX");
                    PlaySound3D(SelectRandomOuchClip(), 0.95f);
                    _rig.Hurt(_health != null ? _health.LastHitDirection : Vector3.zero);
                    Heat(0.35f);
                }
            }
            else if (_lastHealth <= 0)
            {
                ApplyRespawn();
            }

            _lastHealth = currentHealth;
        }

        private string OwnerLabel()
        {
            return _netPlayer.Object.HasInputAuthority ? "LOCAL" : "REMOTE";
        }

        private void UpdateOfflineFootsteps()
        {
            if (_currentMoveSpeed > 0.2f)
            {
                _footstepTimer -= Time.deltaTime;
                if (_footstepTimer <= 0f)
                {
                    _footstepTimer = _footstepInterval / (IsSprintKeyHeld() ? 1.2f : 1.0f);
                    PlaySound3D(_footstepSound, 0.3f);
                }
            }
            else
            {
                _footstepTimer = 0f;
            }
        }

        private void HandleMove(Vector3 velocity)
        {
            if (_isNetworked) return;

            _currentMoveSpeed = velocity.magnitude;

            if (_animator != null)
            {
                float sprintFactor = IsSprintKeyHeld() ? 1.2f : 1.0f;
                _animator.SetFloat("MoveSpeed", _currentMoveSpeed);
                _animator.SetFloat("MoveSpeedMultiplier", GetFeetDirection(velocity) * sprintFactor);
            }
        }

        private void HandleShoot(float animSpeed)
        {
            if (_isNetworked) return;

            if (_animator != null)
            {
                _animator.SetFloat("ShootSpeed", animSpeed);
                _animator.SetTrigger("Shoot");
            }

            PlayShot();
            PlayMuzzleFlashEffect();
        }

        private void HandleReload()
        {
            if (_isNetworked) return;

            PlaySound3D(_reloadSound, 0.8f * 0.3f);   // la recarga tambien al 30 %
        }

        private void HandleDied(Vector3 hitDirection)
        {
            if (_isNetworked) return;
            ApplyDeath(hitDirection);
        }

        /// <summary>Avisa a la musica que hay pelea cerca de quien mira.</summary>
        private void Heat(float amount)
        {
            var me = Player.PlayerRegistry.Local;
            if (me != null) Redes.Core.CombatHeat.Report(transform.position, me.transform.position, amount);
        }

        private void HandleSpawned()
        {
            if (_isNetworked) return;
            ApplyRespawn();
        }

        private void ApplyDeath(Vector3 hitDirection)
        {
            if (_animator != null)
            {
                _animator.SetBool("IsDead", true);
            }
            PlaySound3D(_deathSound, 0.45f);

            Rig.Die(hitDirection);
            Heat(0.8f);
            var ragdoll = GetComponentInParent<Player.RagdollController>();
            if (ragdoll != null) ragdoll.SetRagdollActive(true);
        }

        private void ApplyRespawn()
        {
            if (_animator != null)
            {
                _animator.SetBool("IsDead", false);
                _animator.SetFloat("MoveSpeed", 0f);
            }

            Rig.Revive();
            var ragdoll = GetComponentInParent<Player.RagdollController>();
            if (ragdoll != null) ragdoll.ResetBones();
        }

        private static bool IsSprintKeyHeld()
        {
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        /// <summary>Returns -1 when walking backwards relative to the facing direction (reverses the feet animation), else 1.</summary>
        private float GetFeetDirection(Vector3 velocity)
        {
            if (velocity.sqrMagnitude <= 0.01f * 0.01f) return 1f;
            return Vector3.Dot(transform.forward, velocity.normalized) < -0.1f ? -1f : 1f;
        }

        /// <summary>Picks the shot clip by 1-based PlayerId (wraps around the clip array).</summary>
        private AudioClip SelectShootClip(int playerId)
        {
            if (_shootSounds == null || _shootSounds.Length == 0) return null;
            int idx = (playerId - 1) % _shootSounds.Length;
            if (idx < 0) idx = 0;
            return _shootSounds[idx];
        }

        private const float ShotVolume = 0.85f * 0.3f;   // los disparos molestaban: quedan al 30 %
        private const int Variants = 5;
        private static readonly System.Collections.Generic.Dictionary<string, AudioClip> ShotClips = new System.Collections.Generic.Dictionary<string, AudioClip>();
        private int _lastVariant;

        /// <summary>Cinco tomas por sonido, nunca dos veces seguidas la misma; cada arma lo dice mas grave o mas agudo.</summary>
        private void PlayShot()
        {
            AudioClip basic = SelectShootClip(_cachedPlayerId);
            if (basic == null) return;
            _lastVariant = (_lastVariant + Random.Range(1, Variants)) % Variants;
            string name = "Shots/" + basic.name + "_" + (_lastVariant + 1);
            if (!ShotClips.TryGetValue(name, out AudioClip clip)) ShotClips[name] = clip = Resources.Load<AudioClip>(name);

            var shooting = GetComponentInParent<Redes.Player.PlayerShooting>();
            int index = shooting != null ? shooting.WeaponIndex : 0;
            float tone = 1f;
            if (index > 0)
            {
                Redes.Maps.Weapon w = shooting.Weapon;
                tone = w.Blast > 0f ? 0.72f : w.Damage >= 40 ? 0.82f : w.Pellets > 1 ? 0.9f : w.Cooldown < 0.12f ? 1.18f : 1f;
                tone += (index % 5 - 2) * 0.02f;
            }
            bool own = _netPlayer == null || _netPlayer.Object == null || !_netPlayer.Object.IsValid
                       || (!_netPlayer.IsBot && _netPlayer.Object.HasInputAuthority);
            Sfx.Play(clip != null ? clip : basic, own ? ShotVolume : ShotVolume * 0.45f, null, 0.04f, own, tone, basic);
        }

        private AudioClip SelectRandomOuchClip()
        {
            if (_ouchSounds == null || _ouchSounds.Length == 0) return null;
            return _ouchSounds[Random.Range(0, _ouchSounds.Length)];
        }

        private void PlaySound3D(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;

            // Los demas suenan mas bajo que uno mismo: ocho tiradores a la par cansan el oido.
            bool own = _netPlayer == null || _netPlayer.Object == null || !_netPlayer.Object.IsValid
                       || (!_netPlayer.IsBot && _netPlayer.Object.HasInputAuthority);
            if (!own) volume *= 0.45f;
            Sfx.Play(clip, volume, null, 0.06f, own);
        }

        private void PlayMuzzleFlashEffect()
        {
            if (VFXManager.Instance == null) return;

            Transform muzzle;
            Transform parent = transform.parent;
            if (parent != null)
            {
                muzzle = FindMuzzle(parent);
                if (muzzle == null && parent.parent != null)
                {
                    muzzle = FindMuzzle(parent.parent);
                }
            }
            else
            {
                muzzle = FindMuzzle(transform);
            }

            if (muzzle != null)
            {
                VFXManager.Instance.PlayMuzzleFlash(muzzle);
            }
        }

        private static Transform FindMuzzle(Transform root)
        {
            return root.Find("Muzzle");
        }
    }
}
