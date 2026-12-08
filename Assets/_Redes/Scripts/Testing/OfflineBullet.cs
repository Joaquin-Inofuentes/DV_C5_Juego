using UnityEngine;

namespace Redes.Test
{
    /// <summary>
    /// Offline test bullet: moves forward and applies damage on trigger hits
    /// (player bullets hit DummyEnemy, enemy bullets hit OfflinePlayerTester).
    /// </summary>
    public class OfflineBullet : MonoBehaviour
    {
        public float Speed = 25f;
        public int Damage = 25;
        public float LifeTime = 2f;

        public bool IsEnemyBullet = false;

        private void Start()
        {
            Destroy(gameObject, LifeTime);
        }

        private void Update()
        {
            transform.position += transform.forward * Speed * Time.deltaTime;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsEnemyBullet)
            {
                var player = other.GetComponentInParent<OfflinePlayerTester>();
                if (player != null)
                {
                    player.TakeDamage(Damage, transform.forward);
                    Destroy(gameObject);
                }
            }
            else
            {
                var dummy = other.GetComponentInParent<DummyEnemy>();
                if (dummy != null && dummy.IsAlive)
                {
                    dummy.TakeDamage(Damage, transform.forward);

                    var cursorView = Object.FindAnyObjectByType<Views.CustomCursorView>();
                    if (cursorView != null)
                    {
                        cursorView.TriggerHit();
                    }

                    Destroy(gameObject);
                }
            }
        }
    }
}
