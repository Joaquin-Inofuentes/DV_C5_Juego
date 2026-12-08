using Fusion;
using UnityEngine;
using Redes.Core;
using Redes.Combat;
using Redes.Views;

namespace Redes.Player
{
    /// <summary>
    /// Player health. Implements IDamageable so projectiles damage it without knowing the concrete type.
    /// Health is [Networked]: the host is the source of truth and the value is replicated to all clients.
    /// </summary>
    public class PlayerHealth : NetworkBehaviour, IDamageable
    {
        [Header("Tuning")]
        [SerializeField] private int _maxHealth = GameConstants.DEFAULT_MAX_HEALTH;

        [Header("Refs (assigned by the Prefab tool)")]
        [SerializeField] private GameEventBus _eventBus;

        // The OnChangedRender hook runs on every client and drives the HUD and hit feedback.
        [Networked, OnChangedRender(nameof(OnHealthChangedRender))] public int CurrentHealth { get; set; }
        [Networked] public Vector3 LastHitDirection { get; set; }

        [SerializeField] private AudioClip _hitSound;

        private PlayerEventBus _playerEventBus;
        private int _lastHealth = GameConstants.DEFAULT_MAX_HEALTH;

        public bool IsAlive => CurrentHealth > 0;

        public event System.Action<int> OnHealthChanged;

        private void Awake()
        {
            _playerEventBus = GetComponent<PlayerEventBus>();
        }

        private void OnHealthChangedRender()
        {
            try
            {
                if (CurrentHealth < _lastHealth)
                {
                    PlayHitFeedback();
                }
                _lastHealth = CurrentHealth;

                OnHealthChanged?.Invoke(CurrentHealth);
            }
            catch (System.Exception ex)
            {
                // A throwing subscriber must not break the network render callback.
                RedesLog.Error(RedesLog.COMBAT, $"OnHealthChangedRender failed for player {Object.InputAuthority}: {ex}");
            }
        }

        private void PlayHitFeedback()
        {
            Vector3 center = transform.position + Vector3.up;
            Vector3 direction = LastHitDirection != Vector3.zero ? LastHitDirection : Vector3.up;
            bool killed = !IsAlive;

            if (_hitSound != null) AudioSource.PlayClipAtPoint(_hitSound, transform.position);

            if (VFXManager.Instance != null)
            {
                VFXManager.Instance.PlayHit(center, Quaternion.LookRotation(direction));
                VFXManager.Instance.PlayBlood(center, direction, killed ? 2.5f : 1f);
                VFXManager.Instance.PlayOuch(transform.position);
            }

            RedesLog.Info(RedesLog.VFX, $"Damage feedback on player {Object.InputAuthority} (local={Object.HasInputAuthority}, killed={killed})");

            if (!Object.HasInputAuthority) return;

            CameraShake.Trigger(killed ? 0.7f : 0.35f, 0.3f);
            DamageFlashView.Instance?.Flash();
        }

        public override void Spawned()
        {
            if (Object.HasStateAuthority)
            {
                CurrentHealth = _maxHealth;
                LastHitDirection = Vector3.up;
            }
            OnHealthChanged?.Invoke(CurrentHealth);
        }

        public void TakeDamage(int amount, PlayerRef attacker)
        {
            if (!MatchRules.IsPlaying) return;

            GameMessages.PlayerHit(Object.InputAuthority);

            if (_playerEventBus != null)
            {
                _playerEventBus.TriggerTookDamage(attacker.PlayerId, null);
            }

            // Only the host mutates health; clients receive it through [Networked].
            if (!Object.HasStateAuthority) return;

            var attackerObject = PlayerLookup.Find(Runner, attacker);
            LastHitDirection = attackerObject != null
                ? (transform.position - attackerObject.transform.position).normalized
                : Vector3.up;

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            RedesLog.Info(RedesLog.COMBAT, $"Player {Object.InputAuthority} took {amount} damage from {attacker}, health is now {CurrentHealth}");

            // Tell the attacker's client to show the hit marker on its cursor.
            attackerObject?.GetComponent<NetworkPlayer>()?.RpcNotifyHitMarker();

            if (_eventBus != null)
            {
                _eventBus.TriggerPlayerTookDamage(Object.InputAuthority, CurrentHealth, attacker);
            }

            if (!IsAlive)
            {
                GameMessages.PlayerLost(Object.InputAuthority);

                if (_playerEventBus != null)
                {
                    _playerEventBus.TriggerDied();
                }

                if (_eventBus != null)
                {
                    _eventBus.TriggerPlayerDied(Object.InputAuthority, attacker);
                }
            }
        }
    }
}
