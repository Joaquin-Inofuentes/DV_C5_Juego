using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>MVC - VIEW. Pooled hit/muzzle/spark particles and positional SFX.</summary>
    public class VFXManager : MonoBehaviour
    {
        public static VFXManager Instance { get; private set; }

        [SerializeField] private ParticleSystem _hitVfxPrefab;
        [SerializeField] private ParticleSystem _muzzleFlashPrefab;
        [SerializeField] private ParticleSystem _sparkVfxPrefab;

        [Header("Procedural particles")]
        [SerializeField] private Material _particleMaterial;

        [Header("SFX")]
        [SerializeField] private AudioClip _obstacleHitSound;
        [SerializeField] private AudioClip[] _ouchSounds;
        [SerializeField] private AudioMixerGroup _sfxGroup;

        private List<ParticleSystem> _muzzlePool = new List<ParticleSystem>();
        private List<ParticleSystem> _hitPool = new List<ParticleSystem>();
        private List<ParticleSystem> _sparkPool = new List<ParticleSystem>();
        private List<ParticleSystem> _bloodPool = new List<ParticleSystem>();
        private List<ParticleSystem> _splatPool = new List<ParticleSystem>();
        private List<ParticleSystem> _debrisPool = new List<ParticleSystem>();
        private ParticleSystem _bloodTemplate;
        private ParticleSystem _splatTemplate;
        private ParticleSystem _debrisTemplate;
        private List<ParticleSystem> _shockwavePool = new List<ParticleSystem>();
        private ParticleSystem _shockwaveTemplate;

        private const float GroundSplatHeight = 0.03f;

        private const int PoolSize = 20;

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitializePools();
        }

        private void InitializePools()
        {
            FillPool(_muzzlePool, _muzzleFlashPrefab);
            FillPool(_hitPool, _hitVfxPrefab);
            FillPool(_sparkPool, _sparkVfxPrefab);

            if (_particleMaterial == null) return;

            _bloodTemplate = ParticleFactory.CreateBloodBurst(_particleMaterial, transform);
            _splatTemplate = ParticleFactory.CreateGroundSplat(_particleMaterial, transform);
            _debrisTemplate = ParticleFactory.CreateDebris(_particleMaterial, transform);
            FillPool(_bloodPool, _bloodTemplate);
            FillPool(_splatPool, _splatTemplate);
            FillPool(_debrisPool, _debrisTemplate);
            _shockwaveTemplate = ParticleFactory.CreateShockwave(_particleMaterial, transform);
            FillPool(_shockwavePool, _shockwaveTemplate);
        }

        private void FillPool(List<ParticleSystem> pool, ParticleSystem prefab)
        {
            pool.Clear();
            if (prefab == null) return;

            for (int i = 0; i < PoolSize; i++)
            {
                pool.Add(CreatePooledInstance(prefab));
            }
        }

        private ParticleSystem CreatePooledInstance(ParticleSystem prefab)
        {
            var inst = Instantiate(prefab, transform);
            inst.gameObject.AddComponent<PooledParticleHelper>();
            inst.gameObject.SetActive(false);
            return inst;
        }

        private static void Activate(ParticleSystem inst, Vector3 position, Quaternion rotation)
        {
            if (inst == null) return;
            inst.transform.SetPositionAndRotation(position, rotation);
            inst.gameObject.SetActive(true);
        }

        private ParticleSystem GetFromPool(List<ParticleSystem> pool, ParticleSystem prefab)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && !pool[i].gameObject.activeSelf)
                {
                    return pool[i];
                }
            }

            // Pool depleted: grow it instead of dropping the effect.
            if (prefab == null) return null;
            var inst = CreatePooledInstance(prefab);
            pool.Add(inst);
            return inst;
        }

        public void PlayHit(Vector3 position, Quaternion rotation)
        {
            RedesLog.Info(RedesLog.VFX, $"Hit VFX played at {position}");
            Activate(GetFromPool(_hitPool, _hitVfxPrefab), position, rotation);
        }

        public void PlayHit(Vector3 position)
        {
            PlayHit(position, Quaternion.identity);
        }

        /// <summary>Blood spray along the hit direction plus a splat left on the ground.</summary>
        public void PlayBlood(Vector3 position, Vector3 direction, float intensity)
        {
            Quaternion rotation = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            ParticleSystem burst = GetFromPool(_bloodPool, _bloodTemplate);
            Activate(burst, position, rotation);
            if (burst != null) burst.transform.localScale = Vector3.one * Mathf.Max(0.5f, intensity);

            Vector3 ground = new Vector3(position.x, GroundSplatHeight, position.z);
            Activate(GetFromPool(_splatPool, _splatTemplate), ground, Quaternion.identity);
            RedesLog.Info(RedesLog.VFX, $"Blood burst and ground splat at {position} (intensity {intensity:F1})");
        }

        /// <summary>Fragments and dust when a destructible prop breaks.</summary>
        public void PlayDebris(Vector3 position)
        {
            Activate(GetFromPool(_debrisPool, _debrisTemplate), position + Vector3.up * 0.5f, Quaternion.identity);
            RedesLog.Info(RedesLog.VFX, $"Debris burst at {position}");
        }

        /// <summary>Expanding ground shockwave for explosions; its diameter matches the blast radius.</summary>
        public void PlayShockwave(Vector3 position, float radius)
        {
            ParticleSystem wave = GetFromPool(_shockwavePool, _shockwaveTemplate);
            Activate(wave, position + Vector3.up * 0.15f, Quaternion.identity);
            if (wave != null) wave.transform.localScale = Vector3.one * (radius * 2f);
            RedesLog.Info(RedesLog.VFX, $"Shockwave at {position} radius {radius:F1}");
        }

        public void PlayMuzzleFlash(Transform muzzlePoint)
        {
            RedesLog.Info(RedesLog.VFX, $"Muzzle flash played at {muzzlePoint.position}");
            Activate(GetFromPool(_muzzlePool, _muzzleFlashPrefab), muzzlePoint.position, muzzlePoint.rotation);
        }

        public void PlaySpark(Vector3 position, Quaternion rotation)
        {
            RedesLog.Info(RedesLog.VFX, $"Spark VFX played at {position}");
            Activate(GetFromPool(_sparkPool, _sparkVfxPrefab), position, rotation);

            if (_obstacleHitSound != null)
            {
                RedesLog.Info(RedesLog.VFX, $"Obstacle hit sound played at {position}");
                PlayClipAtPointRouted(_obstacleHitSound, position, 0.7f);
            }
        }

        public void PlayOuch(Vector3 position)
        {
            if (_ouchSounds == null || _ouchSounds.Length == 0) return;
            var clip = _ouchSounds[Random.Range(0, _ouchSounds.Length)];
            if (clip != null)
            {
                RedesLog.Info(RedesLog.VFX, $"Pain sound '{clip.name}' played at {position}");
                PlayClipAtPointRouted(clip, position, 0.75f);
            }
        }

        private void PlayClipAtPointRouted(AudioClip clip, Vector3 position, float volume)
        {
            if (clip == null) return;
            GameObject tempGo = new GameObject("TempSFX_" + clip.name);
            tempGo.transform.position = position;
            AudioSource source = tempGo.AddComponent<AudioSource>();
            source.clip = clip;
            source.outputAudioMixerGroup = _sfxGroup;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.minDistance = 2f;
            source.maxDistance = 20f;
            source.Play();
            Destroy(tempGo, clip.length + 0.1f);
        }
    }
}
