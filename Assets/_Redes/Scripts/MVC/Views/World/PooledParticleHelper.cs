using UnityEngine;

namespace Redes.Views
{
    /// <summary>Plays the particle system when enabled and returns the object to its pool when finished.</summary>
    public class PooledParticleHelper : MonoBehaviour
    {
        private ParticleSystem _particleSystem;

        private void Awake()
        {
            _particleSystem = GetComponent<ParticleSystem>();
        }

        private void OnEnable()
        {
            if (_particleSystem != null)
            {
                _particleSystem.Play();
            }
        }

        private void Update()
        {
            if (_particleSystem != null && !_particleSystem.IsAlive(true))
            {
                gameObject.SetActive(false);
            }
        }
    }
}
