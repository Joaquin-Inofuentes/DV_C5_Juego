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
        [SerializeField] private AudioSource _audioSource;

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
            FindLegBones();
        }

        private void Start()
        {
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

            Vector3 velocity = _movement != null ? _movement.NetworkVelocity : Vector3.zero;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;   // sin la caida: no hace correr mas rapido

            bool isMoving = speed > 0.3f;
            if (_animator != null)
            {
                AimLegs(velocity, isMoving);
                _animator.SetFloat(MoveSpeedId, isMoving ? speed : 0f);
                _animator.SetFloat(MultiplierId, (_backwards ? -1f : 1f) * RunStride.Multiplier(speed));

                // El paso suena cuando el ciclo apoya cada pie.
                AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
                if (isMoving && state.shortNameHash == RunId)
                {
                    int step = RunStride.Foot(state.normalizedTime);
                    if (step != _lastStep) PlaySound3D(_footstepSound, 0.3f);
                    _lastStep = step;
                }
            }

            DetectShot();
            DetectReload();
            DetectHealthChange();
        }

        private static readonly int MoveSpeedId = Animator.StringToHash("MoveSpeed");
        private static readonly int MultiplierId = Animator.StringToHash("MoveSpeedMultiplier");
        private static readonly int RunId = Animator.StringToHash("Run");
        private const float LegTurnSpeed = 720f;   // grados por segundo

        private Transform _pelvis, _spine;
        private Renderer _body;
        private bool _backwards;
        private float _legAngle;

        private void FindLegBones()
        {
            if (_animator == null) return;
            _body = _animator.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (Transform bone in _animator.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Bip001 Pelvis") _pelvis = bone;
                else if (bone.name == "Bip001 Spine") _spine = bone;
            }
        }

        /// <summary>
        /// Se apunta para un lado y se camina para otro, y solo hay un clip de correr hacia adelante: las piernas giran
        /// hacia donde se camina. Si es hacia atras, giran hacia el lado opuesto y el clip corre al reves.
        /// </summary>
        private void AimLegs(Vector3 velocity, bool isMoving)
        {
            float target = 0f;
            if (isMoving)
            {
                velocity.y = 0f;
                float angle = Vector3.SignedAngle(transform.forward, velocity, Vector3.up);
                _backwards = Mathf.Abs(angle) > (_backwards ? 95f : 115f);   // margen para no titilar de costado
                target = !_backwards ? angle : angle > 0f ? angle - 180f : angle + 180f;
            }
            _legAngle = Mathf.MoveTowards(_legAngle, target, LegTurnSpeed * Time.deltaTime);
        }

        private void LateUpdate()
        {
            // Fuera de camara el animator no reescribe los huesos: girarlos igual acumularia el giro.
            if (_pelvis == null || _spine == null || Mathf.Abs(_legAngle) < 0.5f) return;
            if (!_animator.enabled || _body == null || !_body.isVisible) return;

            Quaternion torso = _spine.rotation;
            _pelvis.rotation = Quaternion.AngleAxis(_legAngle, Vector3.up) * _pelvis.rotation;
            _spine.rotation = torso;   // el torso y el arma siguen apuntando
        }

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

            ResetAudioPitch();
            PlaySound3D(SelectShootClip(_cachedPlayerId), 0.85f);
            PlayMuzzleFlashEffect();
        }

        private void DetectReload()
        {
            bool currentIsReloading = _ammo != null && _ammo.IsReloading;
            if (currentIsReloading == _lastIsReloading) return;

            _lastIsReloading = currentIsReloading;
            if (currentIsReloading)
            {
                ResetAudioPitch();
                PlaySound3D(_reloadSound, 0.8f);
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
                    // Positional pain sound so the other client hears it from the victim.
                    if (VFXManager.Instance != null)
                    {
                        VFXManager.Instance.PlayOuch(transform.position);
                    }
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

            ResetAudioPitch();
            PlaySound3D(SelectShootClip(_cachedPlayerId), 0.85f);
            PlayMuzzleFlashEffect();
        }

        private void HandleReload()
        {
            if (_isNetworked) return;

            ResetAudioPitch();
            PlaySound3D(_reloadSound, 0.8f);
        }

        private void HandleDied(Vector3 hitDirection)
        {
            if (_isNetworked) return;
            ApplyDeath(hitDirection);
        }

        private void HandleSpawned()
        {
            if (_isNetworked) return;
            ApplyRespawn();
        }

        private void ApplyDeath(Vector3 hitDirection)
        {
            ResetAudioPitch();
            if (_animator != null)
            {
                _animator.SetBool("IsDead", true);
            }
            PlaySound3D(_deathSound, 0.2f);

            var ragdoll = GetComponentInParent<Player.RagdollController>();
            if (ragdoll != null)
            {
                ragdoll.SetRagdollActive(true, hitDirection);
            }
        }

        private void ApplyRespawn()
        {
            ResetAudioPitch();
            if (_animator != null)
            {
                _animator.SetBool("IsDead", false);
                _animator.SetFloat("MoveSpeed", 0f);
            }

            var ragdoll = GetComponentInParent<Player.RagdollController>();
            if (ragdoll != null)
            {
                ragdoll.ResetBones();
            }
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

        private void ResetAudioPitch()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = 1.0f;
            }
        }

        /// <summary>Picks the shot clip by 1-based PlayerId (wraps around the clip array).</summary>
        private AudioClip SelectShootClip(int playerId)
        {
            if (_shootSounds == null || _shootSounds.Length == 0) return null;
            int idx = (playerId - 1) % _shootSounds.Length;
            if (idx < 0) idx = 0;
            return _shootSounds[idx];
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
            if (_audioSource != null)
            {
                // Un tono apenas distinto cada vez para que la repeticion no canse.
                _audioSource.pitch = Random.Range(0.94f, 1.06f);
                if (Sfx.Allow(clip)) _audioSource.PlayOneShot(clip, volume);
            }
            else
            {
                Sfx.Play(clip, volume);
            }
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
