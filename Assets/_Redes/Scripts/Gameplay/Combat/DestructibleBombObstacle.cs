using Fusion;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using Redes.Player;
using Redes.Core;

namespace Redes.Combat
{
    /// <summary>
    /// Destructible bomb obstacle. One hit sets it on fire; after a delay the host explodes it,
    /// damaging players inside the blast radius. State is [Networked] so all clients play the visuals.
    /// </summary>
    public class DestructibleBombObstacle : NetworkBehaviour, IDamageable
    {
        [Header("Explosion Tuning")]
        [SerializeField] private int _bombHealth = 1;
        [SerializeField] private int _explosionDamage = 50;
        [SerializeField] private float _explosionRadius = 4f;
        [SerializeField] private AudioClip _explosionSound;

        [Header("Components")]
        [SerializeField] private Collider _boxCollider;
        [SerializeField] private SphereCollider _explosionTrigger;
        [SerializeField] private ParticleSystem _fireParticles;
        [SerializeField] private ParticleSystem _explosionParticles;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private Transform _visualCube;

        private const float FUSE_SECONDS = 2f;

        public enum BombState
        {
            Normal,
            OnFire,
            Exploded
        }

        [Networked, OnChangedRender(nameof(OnStateChangedRender))]
        public BombState CurrentState { get; set; }

        [Networked]
        private int _currentHealth { get; set; }

        public bool IsAlive => CurrentState == BombState.Normal;

        private Vector3 _originalScale;
        private Coroutine _fireLerpCoroutine;

        private Canvas _chargeCanvas;
        private Image _chargeImage;

        private void Awake()
        {
            if (_visualCube != null)
            {
                _originalScale = _visualCube.localScale;
            }
            else
            {
                _originalScale = transform.localScale;
            }

            if (_explosionTrigger != null)
            {
                _explosionTrigger.enabled = false;
                _explosionTrigger.isTrigger = true;
                _explosionTrigger.radius = _explosionRadius;
            }

            SetupChargeUI();
        }

        private void OnEnable()
        {
            if (_fireParticles != null) _fireParticles.Stop();
            if (_explosionParticles != null) _explosionParticles.Stop();
        }

        private void SetupChargeUI()
        {
            if (_chargeCanvas != null) return;

            GameObject canvasObj = new GameObject("ChargeCanvas");
            canvasObj.transform.SetParent(transform);
            canvasObj.transform.localPosition = new Vector3(0, 1.5f, 0);

            _chargeCanvas = canvasObj.AddComponent<Canvas>();
            _chargeCanvas.renderMode = RenderMode.WorldSpace;
            
            var rt = canvasObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(2, 2);
            
            GameObject imgObj = new GameObject("ChargeImage");
            imgObj.transform.SetParent(canvasObj.transform, false);
            
            _chargeImage = imgObj.AddComponent<Image>();
            _chargeImage.type = Image.Type.Filled;
            _chargeImage.fillMethod = Image.FillMethod.Radial360;
            _chargeImage.fillAmount = 0;
            _chargeImage.color = new Color(1f, 0.5f, 0f, 0.8f);
            
            var imgRt = imgObj.GetComponent<RectTransform>();
            imgRt.sizeDelta = new Vector2(1.5f, 1.5f);
            
            canvasObj.SetActive(false);
        }

        public override void Spawned()
        {
            if (Object.HasStateAuthority)
            {
                _currentHealth = _bombHealth;
                CurrentState = BombState.Normal;
            }
        }

        public void TakeDamage(int amount, PlayerRef attacker)
        {
            if (!Object.HasStateAuthority) return;
            if (CurrentState != BombState.Normal) return;

            _currentHealth -= amount;
            if (_currentHealth <= 0)
            {
                RedesLog.Info(RedesLog.COMBAT, $"Bomb {Object.Id} set on fire by {attacker}");
                CurrentState = BombState.OnFire;
                StartCoroutine(ServerOnFireTimer());
            }
        }

        private IEnumerator ServerOnFireTimer()
        {
            yield return new WaitForSeconds(FUSE_SECONDS);

            RedesLog.Info(RedesLog.COMBAT, $"Bomb {Object.Id} exploded");
            CurrentState = BombState.Exploded;

            if (_explosionTrigger != null)
            {
                _explosionTrigger.enabled = true;
            }

            // Give the trigger two physics steps to report overlaps before despawning.
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Runner.Despawn(Object);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!Object.HasStateAuthority) return;
            if (CurrentState != BombState.Exploded) return;

            var damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                var player = other.GetComponentInParent<Redes.Player.NetworkPlayer>();
                if (player != null)
                {
                    damageable.TakeDamage(_explosionDamage, PlayerRef.None);
                    RedesLog.Info(RedesLog.COMBAT, $"Bomb {Object.Id} explosion hit player {player.Object.InputAuthority} for {_explosionDamage} damage");
                }
            }
        }

        private void OnStateChangedRender()
        {
            switch (CurrentState)
            {
                case BombState.Normal:
                    ResetObstacle();
                    break;
                case BombState.OnFire:
                    StartOnFireVisuals();
                    break;
                case BombState.Exploded:
                    TriggerExplosionVisuals();
                    break;
            }
        }

        private void ResetObstacle()
        {
            if (_boxCollider != null) _boxCollider.enabled = true;
            if (_explosionTrigger != null) _explosionTrigger.enabled = false;
            if (_fireParticles != null) _fireParticles.Stop();
            if (_explosionParticles != null) _explosionParticles.Stop();
            if (_visualCube != null) _visualCube.localScale = _originalScale;
            if (_chargeCanvas != null) _chargeCanvas.gameObject.SetActive(false);
        }

        private void StartOnFireVisuals()
        {
            if (_fireParticles != null)
            {
                _fireParticles.Play();
            }

            if (_fireLerpCoroutine != null)
            {
                StopCoroutine(_fireLerpCoroutine);
            }
            _fireLerpCoroutine = StartCoroutine(FireWarningEffect());
        }

        private IEnumerator FireWarningEffect()
        {
            float duration = FUSE_SECONDS;
            float elapsed = 0f;
            float speed = 15f;

            Transform targetTransform = _visualCube != null ? _visualCube : transform;

            if (_chargeCanvas != null)
            {
                _chargeCanvas.gameObject.SetActive(true);
            }

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = elapsed / duration;

                float factor = 1.1f + Mathf.Sin(elapsed * speed) * 0.2f;
                targetTransform.localScale = _originalScale * factor;

                if (_chargeImage != null)
                {
                    _chargeImage.fillAmount = progress;
                }
                if (_chargeCanvas != null && Camera.main != null)
                {
                    _chargeCanvas.transform.rotation = Quaternion.LookRotation(_chargeCanvas.transform.position - Camera.main.transform.position);
                }

                yield return null;
            }

            targetTransform.localScale = _originalScale;
            if (_chargeCanvas != null) _chargeCanvas.gameObject.SetActive(false);
        }

        private void TriggerExplosionVisuals()
        {
            if (_fireLerpCoroutine != null)
            {
                StopCoroutine(_fireLerpCoroutine);
            }

            if (_chargeCanvas != null) _chargeCanvas.gameObject.SetActive(false);

            Transform targetTransform = _visualCube != null ? _visualCube : transform;
            targetTransform.localScale = _originalScale;

            if (_fireParticles != null) _fireParticles.Stop();

            if (_visualCube != null) _visualCube.gameObject.SetActive(false);
            if (_boxCollider != null) _boxCollider.enabled = false;

            if (_audioSource != null && _explosionSound != null)
            {
                _audioSource.PlayOneShot(_explosionSound);
            }
            else if (_explosionSound != null)
            {
                AudioSource.PlayClipAtPoint(_explosionSound, transform.position);
            }

            if (_explosionParticles != null)
            {
                _explosionParticles.transform.SetParent(null);
                _explosionParticles.gameObject.SetActive(true);
                _explosionParticles.Play();
                Destroy(_explosionParticles.gameObject, 4.0f);
            }

            StartCoroutine(GreenExplosionSphereRoutine());
        }

        private IEnumerator GreenExplosionSphereRoutine()
        {
            GameObject greenSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            greenSphere.transform.position = transform.position;

            Collider col = greenSphere.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer rend = greenSphere.GetComponent<Renderer>();
            Material greenMat = new Material(Shader.Find("Standard"));
            greenMat.color = new Color(0f, 1f, 0f, 0.5f);
            
            greenMat.SetFloat("_Mode", 3);
            greenMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            greenMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            greenMat.SetInt("_ZWrite", 0);
            greenMat.DisableKeyword("_ALPHATEST_ON");
            greenMat.EnableKeyword("_ALPHABLEND_ON");
            greenMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            greenMat.renderQueue = 3000;
            rend.material = greenMat;

            float duration = 0.5f;
            float elapsed = 0f;
            // The primitive sphere has diameter 1, so the radius needs a scale of radius * 2.
            float maxScale = _explosionRadius * 2f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = elapsed / duration;

                float currentScale = Mathf.Lerp(0.1f, maxScale, Mathf.Sin(progress * Mathf.PI));
                greenSphere.transform.localScale = Vector3.one * currentScale;

                Color c = greenMat.color;
                c.a = Mathf.Lerp(0.5f, 0f, progress);
                greenMat.color = c;

                yield return null;
            }

            Destroy(greenSphere);
        }
    }
}
