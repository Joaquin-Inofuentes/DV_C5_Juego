using Fusion;
using UnityEngine;
using Redes.Core;
using Redes.Photon;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Combat
{
    /// <summary>
    /// Bullet as a Network Object, spawned by PlayerShooting on the host. The host moves it,
    /// and on hit it calls IDamageable.TakeDamage (depends on the abstraction, not on the player).
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class Projectile : NetworkBehaviour
    {
        private const float HIT_RADIUS = 0.3f;
        private const int OBSTACLE_LAYER = 6;

        [Header("Tuning")]
        [SerializeField] private float _speed = GameConstants.BULLET_SPEED;
        [SerializeField] private int _damage = GameConstants.DEFAULT_BULLET_DAMAGE;
        [SerializeField] private float _lifeTime = 3f;

        // Who fired this bullet, so the hit can credit the attacker.
        [Networked] public PlayerRef Owner { get; set; }

        // Host-side despawn timer.
        [Networked] public TickTimer Life { get; set; }

        private readonly Collider[] _hitBuffer = new Collider[5];

        public int Damage { get => _damage; set => _damage = value; }

        public override void Spawned()
        {
            if (Object.HasStateAuthority)
            {
                Life = TickTimer.CreateFromSeconds(Runner, _lifeTime);
                RedesLog.Trace(RedesLog.COMBAT, nameof(Projectile), nameof(Spawned), null, $"bullet speed={_speed:F0} u/s");
            }
        }

        public override void FixedUpdateNetwork()
        {
            // Only the host moves the bullet, resolves collisions and despawns it.
            if (!Object.HasStateAuthority) return;

            if (!MatchRules.IsPlaying)
            {
                Runner.Despawn(Object);
                return;
            }

            if (Life.Expired(Runner))
            {
                Runner.Despawn(Object);
                return;
            }

            // A fast bullet crosses several radii per tick, so it advances in sub-steps to avoid tunnelling through targets.
            float distance = _speed * Runner.DeltaTime;
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / HIT_RADIUS));
            Vector3 step = transform.forward * (distance / steps);
            for (int s = 0; s < steps; s++)
            {
                transform.position += step;
                if (ResolveHits()) return;
            }
        }

        private bool ResolveHits()
        {
            int hitCount = Runner.GetPhysicsScene().OverlapSphere(transform.position, HIT_RADIUS, _hitBuffer, -1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var hit = _hitBuffer[i];
                if (hit == null || hit.isTrigger) continue;

                var damageable = hit.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    var netPlayer = hit.GetComponentInParent<NetworkPlayer>();
                    if (netPlayer != null && netPlayer.Object.InputAuthority == Owner) continue;

                    ApplyDamage(damageable);
                    PlaySparkAt(hit);
                    Runner.Despawn(Object);
                    return true;
                }

                var prop = hit.GetComponentInParent<DestructibleProp>();
                if (prop != null && prop.IsIntact)
                {
                    RedesLog.Info(RedesLog.COMBAT, $"Bullet {Object.Id} hit destructible '{prop.name}'");
                    PlaySparkAt(hit);
                    prop.ApplyDamage(_damage);
                    Runner.Despawn(Object);
                    return true;
                }

                if (hit.gameObject.layer == OBSTACLE_LAYER || hit.CompareTag("Obstacle"))
                {
                    RedesLog.Info(RedesLog.VFX, $"Bullet {Object.Id} hit obstacle '{hit.name}'");
                    PlaySparkAt(hit);
                    Runner.Despawn(Object);
                    return true;
                }
            }

            return false;
        }

        private void ApplyDamage(IDamageable damageable)
        {
            // A throwing damage handler must not stop the host simulation or leave the bullet alive.
            try
            {
                damageable.TakeDamage(_damage, Owner);
            }
            catch (System.Exception ex)
            {
                RedesLog.Error(RedesLog.COMBAT, $"TakeDamage threw for bullet {Object.Id} (owner {Owner}): {ex}");
            }
        }

        private void PlaySparkAt(Collider hit)
        {
            var matchNet = FindFirstObjectByType<MatchNetworkController>();
            if (matchNet == null) return;

            Vector3 normal = (transform.position - hit.bounds.center).normalized;
            matchNet.RpcPlaySparkVfx(transform.position, normal);
        }
    }
}
