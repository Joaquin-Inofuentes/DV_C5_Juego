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
        internal const int OBSTACLE_LAYER = 6;

        [Header("Tuning")]
        [SerializeField] private float _speed = GameConstants.BULLET_SPEED;
        [SerializeField] private int _damage = GameConstants.DEFAULT_BULLET_DAMAGE;
        [SerializeField] private float _lifeTime = 3f;

        // Who fired this bullet, so the hit can credit the attacker.
        [Networked] public int Owner { get; set; }   // puesto del tirador

        // Host-side despawn timer.
        [Networked] public TickTimer Life { get; set; }

        // Lo que cambia segun el arma (0 = valores del prefab).
        [Networked] public int ShotDamage { get; set; }
        [Networked] public float ShotSpeed { get; set; }
        [Networked] public float ShotLife { get; set; }
        [Networked] public float ShotBlast { get; set; }

        private Vector3 _baseScale;
        private int _pierce;   // solo el host
        private IDamageable _passed;

        /// <summary>Host: cuantos enemigos de la horda atraviesa. Se llama al disparar (las balas se reciclan).</summary>
        public void Arm(int pierce) { _pierce = pierce; _passed = null; }
        private static MatchNetworkController _matchNet;

        private void Awake() => _baseScale = transform.localScale;
        private readonly Collider[] _hitBuffer = new Collider[5];

        public int Damage { get => _damage; set => _damage = value; }

        public override void Spawned()
        {
            transform.localScale = _baseScale * (ShotBlast > 0f ? 2.4f : 1f);
            Redes.Core.GameBus.Emit(new Redes.Core.BulletFired(gameObject, ShotBlast > 0f));
            if (Object.HasStateAuthority)
            {
                Life = TickTimer.CreateFromSeconds(Runner, ShotLife > 0f ? ShotLife : _lifeTime);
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
            float distance = (ShotSpeed > 0f ? ShotSpeed : _speed) * Runner.DeltaTime;
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / HIT_RADIUS));
            Vector3 step = transform.forward * (distance / steps);
            Vector3 from = transform.position;
            if (Runner.GetPhysicsScene().OverlapCapsule(from + step, from + step * steps, HIT_RADIUS, _hitBuffer, -1, QueryTriggerInteraction.Ignore) == 0)
            {
                transform.position = from + step * steps;
                return;
            }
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
                if (damageable != null && damageable == _passed) continue;
                if (damageable != null && damageable.IsAlive)
                {
                    // Tambien pasan por las tropas y torres propias.
                    var unit = damageable as Redes.Modes.UnitTarget;
                    if (unit != null && unit.Team == MatchSetup.TeamOf(Owner)) continue;
                    var netPlayer = hit.GetComponentInParent<NetworkPlayer>();
                    // Las balas pasan por el tirador y sus companeros.
                    if (netPlayer != null && (netPlayer.Seat == Owner || (netPlayer.Team != PlayerTeam.None && netPlayer.Team == MatchSetup.TeamOf(Owner)))) continue;

                    if (ShotBlast <= 0f || (netPlayer == null && unit == null)) ApplyDamage(damageable);   // al jugador lo dana la explosion
                    PlaySparkAt(hit);
                    if (_pierce > 0 && ShotBlast <= 0f && (damageable is Redes.Modes.ZombieTarget || unit != null || netPlayer != null))
                    {
                        _pierce--;
                        _passed = damageable;
                        continue;
                    }
                    Finish();
                    return true;
                }

                var prop = hit.GetComponentInParent<DestructibleProp>();
                if (prop != null && prop.IsIntact)
                {
                    RedesLog.Info(RedesLog.COMBAT, $"Bullet {Object.Id} hit destructible '{prop.name}'");
                    PlaySparkAt(hit);
                    prop.ApplyDamage(Shot);
                    Finish();
                    return true;
                }

                if (hit.gameObject.layer == OBSTACLE_LAYER || hit.CompareTag("Obstacle"))
                {
                    RedesLog.Info(RedesLog.VFX, $"Bullet {Object.Id} hit obstacle '{hit.name}'");
                    PlaySparkAt(hit);
                    Finish();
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
                damageable.TakeDamage(Shot, Owner);
            }
            catch (System.Exception ex)
            {
                RedesLog.Error(RedesLog.COMBAT, $"TakeDamage threw for bullet {Object.Id} (owner {Owner}): {ex}");
            }
        }

        private int Shot => ShotDamage > 0 ? ShotDamage : _damage;

        private void Finish()
        {
            if (ShotBlast > 0f)
            {
                Maps.MapDirector.Blast(transform.position, ShotBlast, Shot, Owner);
                // Con muchos tiradores, un chispazo cada tanto alcanza (la bala se quita igual).
                if (Time.unscaledTime >= _nextSpark)
                {
                    _nextSpark = Time.unscaledTime + 0.1f;
                    if (_matchNet == null) _matchNet = FindAnyObjectByType<MatchNetworkController>();
                    _matchNet?.RpcExplosion(transform.position, ShotBlast);
                }
            }
            Runner.Despawn(Object);
        }

        private static float _nextSpark;

        private void PlaySparkAt(Collider hit)
        {
            if (_matchNet == null) _matchNet = FindAnyObjectByType<MatchNetworkController>();
            var matchNet = _matchNet;
            if (matchNet == null) return;

            Vector3 normal = (transform.position - hit.bounds.center).normalized;
            matchNet.RpcPlaySparkVfx(transform.position, normal);
        }
    }
}
