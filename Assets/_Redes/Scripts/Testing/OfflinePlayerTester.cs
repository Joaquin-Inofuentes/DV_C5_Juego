using UnityEngine;
using UnityEngine.UI;
using Redes.Player;
using Redes.Core;

namespace Redes.Test
{
    public enum PlayerInputMode
    {
        WASD_Mouse,
        Arrows_Space
    }

    /// <summary>
    /// Offline player controller for the test scene. Drives movement, shooting, reload and death through
    /// PlayerEventBus without Fusion, for local input/animation/VFX testing.
    /// </summary>
    public class OfflinePlayerTester : MonoBehaviour
    {
        [Header("Input Setup")]
        [SerializeField] private PlayerInputMode _inputMode = PlayerInputMode.WASD_Mouse;

        [Header("Movement")]
        [SerializeField] private float _moveSpeed = 5f;

        [Header("Shooting")]
        [SerializeField] private int _damage = 25;
        [SerializeField] private float _fireRate = 0.2f;
        [SerializeField] private Transform _muzzle;

        [Header("Ammo")]
        [SerializeField] private int _maxAmmo = 10;
        [SerializeField] private float _reloadDuration = 1.5f;

        [Header("References")]
        [SerializeField] private PlayerEventBus _eventBus;
        [SerializeField] private DummyEnemy _target;
        [SerializeField] private AudioClip _shootSound;
        [SerializeField] private AudioClip _reloadSound;
        [SerializeField] private AudioClip _deathSound;
        [SerializeField] private GameObject _bulletPrefab;
        [SerializeField] private Text _debugText;
        [SerializeField] private Views.EntityDisplayView _displayView;

        [Header("Health Config")]
        [SerializeField] private int _maxHealth = 100;

        private const float RespawnDelaySeconds = 10f;

        private float _fireCooldown;
        private int _shotsFired;

        private int _currentAmmo;
        private bool _isReloading;
        private float _reloadTimer;
        private float _shootClipDuration = 0.5f;
        private Coroutine _recoilCoroutine;
        private int _currentHealth;
        private bool _isDead;
        private Vector3 _lastHitDirection;

        private void Start()
        {
            _currentAmmo = _maxAmmo;
            _currentHealth = _maxHealth;
            _isDead = false;

            if (_displayView != null)
            {
                _displayView.SetNickname("PLAYER");
                _displayView.SetHealth(1f);
            }

            // The shoot clip length scales the shoot animation speed to the fire rate.
            var model = FindVisualModel();
            if (model != null)
            {
                var animator = model.GetComponent<Animator>();
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    {
                        if (clip.name.ToLower().Contains("shoot"))
                        {
                            _shootClipDuration = clip.length;
                            break;
                        }
                    }
                }
            }

            RedesLog.Info(RedesLog.TEST, $"Offline player started mode={_inputMode} eventBus={_eventBus != null} muzzle={_muzzle != null} target={_target != null} bullet={_bulletPrefab != null} fireRate={_fireRate:F2}s clip={_shootClipDuration:F3}s");

            _eventBus?.TriggerAmmoChanged(_currentAmmo, _maxAmmo);

            var bgm = GameObject.Find("AmbientMusic");
            if (bgm != null)
            {
                var src = bgm.GetComponent<AudioSource>();
                if (src != null && !src.isPlaying)
                {
                    src.Play();
                }
            }
        }

        private void Update()
        {
            if (_isDead) return;

            HandleMovement();
            HandleShooting();
            HandleReloadInput();
            HandleReloadTimer();
            HandleDebugKey();
            UpdateDebugUI();
        }

        private void LateUpdate()
        {
            if (_displayView != null && Camera.main != null)
            {
                Vector3 worldPos = transform.position + Vector3.up * 2.2f;
                Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);
                if (screenPos.z > 0 && !_isDead)
                {
                    _displayView.SetVisible(true);
                    _displayView.SetPosition(screenPos);
                    float reloadProgress = _isReloading ? 1f - (_reloadTimer / _reloadDuration) : 0f;
                    _displayView.SetReloadProgress(reloadProgress, _isReloading);
                }
                else
                {
                    _displayView.SetVisible(false);
                }
            }
        }

        public void TakeDamage(int amount, Vector3 hitDirection = default)
        {
            if (_isDead) return;
            _lastHitDirection = hitDirection;

            _currentHealth = Mathf.Max(0, _currentHealth - amount);
            if (_displayView != null)
            {
                _displayView.SetHealth((float)_currentHealth / _maxHealth);
            }

            if (_currentHealth <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            _isDead = true;
            _isReloading = false;
            _eventBus?.TriggerDied(_lastHitDirection);
            RedesLog.Info(RedesLog.TEST, "Offline player died");
            DebugSystem.EventBus.TriggerPlayerDeath(DebugSystem.LocalNetworkMock.LocalActorID, 0, "DummyEnemy");
            StartCoroutine(RespawnCoroutine());
        }

        private System.Collections.IEnumerator RespawnCoroutine()
        {
            yield return new WaitForSeconds(RespawnDelaySeconds);

            transform.position = Vector3.zero;
            _currentHealth = _maxHealth;
            _currentAmmo = _maxAmmo;
            _isDead = false;

            if (_displayView != null)
            {
                _displayView.SetVisible(true);
                _displayView.SetHealth(1f);
            }

            _eventBus?.TriggerSpawned();
            _eventBus?.TriggerAmmoChanged(_currentAmmo, _maxAmmo);
            DebugSystem.EventBus.TriggerRespawnExecuted();
            RedesLog.Info(RedesLog.TEST, "Offline player respawned");
        }

        private void HandleMovement()
        {
            float h = 0f;
            float v = 0f;

            if (_inputMode == PlayerInputMode.WASD_Mouse)
            {
                h = Input.GetAxisRaw("Horizontal");
                v = Input.GetAxisRaw("Vertical");
            }
            else
            {
                if (Input.GetKey(KeyCode.UpArrow)) v += 1f;
                if (Input.GetKey(KeyCode.DownArrow)) v -= 1f;
                if (Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
                if (Input.GetKey(KeyCode.RightArrow)) h += 1f;
            }

            Vector3 dir = new Vector3(h, 0, v);

            bool isSprinting = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float currentMoveSpeed = _moveSpeed * (isSprinting ? 1.2f : 1.0f);

            if (dir.sqrMagnitude > 0.01f)
            {
                Vector3 move = dir.normalized * currentMoveSpeed * Time.deltaTime;
                transform.position += move;

                _eventBus?.TriggerMove(dir.normalized * currentMoveSpeed);
            }
            else
            {
                _eventBus?.TriggerMove(Vector3.zero);
            }

            if (_inputMode == PlayerInputMode.WASD_Mouse)
            {
                if (TryGetMouseGroundPoint(out Vector3 lookPoint))
                {
                    Vector3 lookDir = lookPoint - transform.position;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.LookRotation(lookDir);
                    }
                }
            }
            else if (dir.sqrMagnitude > 0.01f)
            {
                // Keyboard-only player faces the movement direction.
                transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
        }

        private bool TryGetMouseGroundPoint(out Vector3 point)
        {
            point = default;
            if (Camera.main == null) return false;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            var groundPlane = new Plane(Vector3.up, new Vector3(0, transform.position.y, 0));
            if (!groundPlane.Raycast(ray, out float rayDistance)) return false;

            point = ray.GetPoint(rayDistance);
            return true;
        }

        private Transform FindVisualModel()
        {
            return transform.Find("VisualModel") ?? transform.Find("Model");
        }

        private void HandleShooting()
        {
            _fireCooldown -= Time.deltaTime;

            if (_isReloading) return;

            bool firePressed = _inputMode == PlayerInputMode.WASD_Mouse
                ? Input.GetMouseButton(0)
                : Input.GetKey(KeyCode.Space);

            if (firePressed && _fireCooldown <= 0f)
            {
                _fireCooldown = _fireRate;
                if (_currentAmmo > 0)
                {
                    Shoot();
                }
                else
                {
                    // Empty magazine: reload automatically.
                    StartReload();
                }
            }
        }

        private void Shoot()
        {
            _currentAmmo--;
            _shotsFired++;
            _eventBus?.TriggerAmmoChanged(_currentAmmo, _maxAmmo);

            RedesLog.Info(RedesLog.TEST, $"Shot #{_shotsFired} mode={_inputMode} ammo={_currentAmmo}/{_maxAmmo}");

            // Half speed: the shoot animation lasts twice the fire interval.
            float animSpeed = (_shootClipDuration / _fireRate) * 0.5f;

            _eventBus?.TriggerShoot(animSpeed);

            if (_recoilCoroutine != null) StopCoroutine(_recoilCoroutine);
            _recoilCoroutine = StartCoroutine(RecoilCoroutine());

            Vector3 shootDir = transform.forward;
            if (_inputMode == PlayerInputMode.WASD_Mouse && _muzzle != null && TryGetMouseGroundPoint(out Vector3 lookPoint))
            {
                Vector3 targetPoint = new Vector3(lookPoint.x, _muzzle.position.y, lookPoint.z);
                shootDir = (targetPoint - _muzzle.position).normalized;
            }

            if (_bulletPrefab != null && _muzzle != null)
            {
                var bulletGo = Instantiate(_bulletPrefab, _muzzle.position, Quaternion.LookRotation(shootDir));
                var offlineBullet = bulletGo.AddComponent<OfflineBullet>();
                offlineBullet.Speed = 25f;
                offlineBullet.Damage = _damage;
            }
            else if (_target != null && _target.IsAlive)
            {
                // No bullet prefab: instant hit within range.
                float dist = Vector3.Distance(transform.position, _target.transform.position);
                if (dist < 15f)
                {
                    RedesLog.Info(RedesLog.TEST, $"Prefab-less hit on dummy at {dist:F1}m, damage={_damage}");
                    _target.TakeDamage(_damage);
                }
            }
        }

        private System.Collections.IEnumerator RecoilCoroutine()
        {
            var model = FindVisualModel();
            if (model == null) yield break;

            Vector3 origPos = Vector3.zero;
            float elapsed = 0f;
            float duration = 0.12f;
            Vector3 kickback = -Vector3.forward * 0.35f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                float weight = Mathf.Sin(t * Mathf.PI);
                model.localPosition = origPos + kickback * weight;
                yield return null;
            }

            model.localPosition = origPos;
            _recoilCoroutine = null;
        }

        private void HandleReloadInput()
        {
            if (Input.GetKeyDown(KeyCode.R) && _inputMode == PlayerInputMode.WASD_Mouse)
            {
                StartReload();
            }
        }

        private void StartReload()
        {
            if (_isReloading || _currentAmmo == _maxAmmo) return;
            _isReloading = true;
            _reloadTimer = _reloadDuration;
            RedesLog.Info(RedesLog.TEST, $"Reload started mode={_inputMode}");
            _eventBus?.TriggerReload();
        }

        private void HandleReloadTimer()
        {
            if (!_isReloading) return;

            _reloadTimer -= Time.deltaTime;
            if (_reloadTimer <= 0f)
            {
                _currentAmmo = _maxAmmo;
                _isReloading = false;
                _eventBus?.TriggerAmmoChanged(_currentAmmo, _maxAmmo);
                RedesLog.Info(RedesLog.TEST, $"Reload finished mode={_inputMode}");
            }
        }

        private void HandleDebugKey()
        {
            if (!Input.GetKeyDown(KeyCode.T)) return;

            RedesLog.Info(RedesLog.TEST, $"Debug reset: eventBus={_eventBus != null} target={(_target != null ? "HP=" + _target.CurrentHealth : "null")} shots={_shotsFired}");
            _eventBus?.TriggerSpawned();
        }

        private void UpdateDebugUI()
        {
            if (_debugText == null) return;

            string ctrlInfo = _inputMode == PlayerInputMode.WASD_Mouse
                ? "WASD: Move | LMB: Shoot | R: Reload"
                : "ARROWS: Move | SPACE: Shoot (auto-reload)";

            _debugText.text = $"{ctrlInfo} | T: Debug Reset\n" +
                              $"Pos: {transform.position:F1}\n" +
                              $"Shots: {_shotsFired}\n" +
                              $"Ammo: {_currentAmmo}/{_maxAmmo} {(_isReloading ? "(Reloading...)" : "")}\n" +
                              $"Enemy HP: {(_target != null ? _target.CurrentHealth + "/" + 100 : "N/A")}\n" +
                              $"EventBus: {(_eventBus != null ? "ok" : "missing")}";
        }
    }
}
