using Fusion;
using UnityEngine;
using Redes.Core;
using Redes.Combat;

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

        // Un soldado recien eliminado conserva su colision hasta el fin del cuadro: una bala puede preguntarle.
        public bool IsAlive => Object != null && Object.IsValid && CurrentHealth > 0;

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

            bool own = Object.HasInputAuthority;
            Redes.Core.GameBus.Emit(new Redes.Core.SoundRequested(_hitSound, own ? 1f : 0.6f, 0.06f, own));

            Redes.Core.GameBus.Emit(new Redes.Core.FxRequested(Redes.Core.FxKind.Hit, center, way: direction));
            Redes.Core.GameBus.Emit(new Redes.Core.FxRequested(Redes.Core.FxKind.Blood, center, size: killed ? 2.5f : 1f, way: direction));
            if (killed) Redes.Core.GameBus.Emit(new Redes.Core.FxRequested(Redes.Core.FxKind.Ouch, transform.position));   // las demas quejas las da PlayerAnimationView

            RedesLog.Info(RedesLog.VFX, $"Damage feedback on player {Object.InputAuthority} (local={Object.HasInputAuthority}, killed={killed})");

            if (SplitScreen.Split) { Redes.Core.GameBus.Emit(new Redes.Core.ShakeRequested(killed ? 0.5f : 0.25f, 0.25f)); return; }   // el destello es por mitad
            if (!Object.HasInputAuthority) return;

            Redes.Core.GameBus.Emit(new Redes.Core.ShakeRequested(killed ? 0.7f : 0.35f, 0.3f));
            Redes.Core.GameBus.Emit(new Redes.Core.DamageTaken());
        }

        private NetworkPlayer _owner;
        /// <summary>En los modos de zombies las cartas suben el tope y cada caida lo baja.</summary>
        public int MaxHealth => Cap;
        private int Cap => (_owner != null || TryGetComponent(out _owner)) && _owner.IsSpawned ? (_owner.Infected > 0 ? Modes.Versus.Health(_owner.Infected) : Modes.Survivor.MaxHealth(_owner, _maxHealth)) : _maxHealth;

        public override void Spawned()
        {
            if (Object.HasStateAuthority)
            {
                CurrentHealth = _maxHealth;
                LastHitDirection = Vector3.up;
            }
            OnHealthChanged?.Invoke(CurrentHealth);
        }

        /// <summary>Host: dano del escenario (tren, lava, laser, explosiones).</summary>
        public void TakeHazard(int amount, Vector3 direction)
        {
            if (!Object.HasStateAuthority || !MatchRules.IsPlaying || !IsAlive) return;

            amount = Redes.Balance.CombatRules.Enemy(amount, CurrentHealth, Cap);
            LastHitDirection = direction == Vector3.zero ? Vector3.up : direction;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            if (IsAlive) return;

            Die(-1);
        }

        private void Die(int attackerSeat)
        {
            GetComponent<NetworkPlayer>().ScoreDeath();
            GameMessages.PlayerLost(Object.InputAuthority);
            _playerEventBus?.TriggerDied();
            _eventBus?.TriggerPlayerDied(Object.InputAuthority, PlayerRef.None);
            Photon.MatchNetworkController.Instance?.Outcome.SoldierDied(GetComponent<NetworkPlayer>(), attackerSeat);
        }

        /// <summary>Host: vuelve a la pelea con la vida completa.</summary>
        public void Revive(float fraction = 1f)
        {
            if (!Object.HasStateAuthority) return;
            CurrentHealth = Mathf.Max(1, Mathf.RoundToInt(Cap * fraction));
            LastHitDirection = Vector3.up;
        }

        /// <summary>Host: vuelve con una vida exacta (al pasar a manejar a un companero de la IA).</summary>
        public void ReviveWith(int health)
        {
            if (!Object.HasStateAuthority) return;
            CurrentHealth = Mathf.Clamp(health, 1, Cap);
            LastHitDirection = Vector3.up;
        }

        /// <summary>Host: cae sin contar como baja de nadie.</summary>
        public void Vanish()
        {
            if (!Object.HasStateAuthority) return;
            CurrentHealth = 0;
        }

        public void Heal(int amount)
        {
            if (Object.HasStateAuthority && IsAlive) CurrentHealth = Mathf.Max(CurrentHealth, Mathf.Min(Cap, CurrentHealth + amount));
        }

        public void TakeDamage(int amount, int attackerSeat)
        {
            if (!MatchRules.IsPlaying || !IsAlive) return;

            GameMessages.PlayerHit(Object.InputAuthority);
            _playerEventBus?.TriggerTookDamage(attackerSeat + 1, null);

            // Only the host mutates health; clients receive it through [Networked].
            if (!Object.HasStateAuthority) return;

            NetworkPlayer attacker = PlayerRegistry.BySeat(attackerSeat);
            LastHitDirection = attacker != null ? (transform.position - attacker.transform.position).normalized : Vector3.up;

            var self = GetComponent<NetworkPlayer>();
            if (attacker != null && attacker.IsBot && !self.IsBot) amount = Mathf.Max(1, Mathf.RoundToInt(amount * Redes.Balance.CombatRules.BotBullet * Modes.DifficultyDirector.EnemyDamage));
            if ((attacker == null || attacker.IsBot) && Redes.Balance.CombatRules.LastStand(CurrentHealth, Cap))
                amount = Mathf.Max(1, Mathf.RoundToInt(amount * Redes.Balance.CombatRules.MercyScale));

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            RedesLog.Info(RedesLog.COMBAT, $"Soldier {self.Seat} took {amount} damage from {attackerSeat}, health is now {CurrentHealth}");

            if (attacker != null && !attacker.IsBot && !SplitScreen.Enabled) attacker.RpcNotifyHitMarker();
            _eventBus?.TriggerPlayerTookDamage(Object.InputAuthority, CurrentHealth, attacker != null ? attacker.Object.InputAuthority : PlayerRef.None);

            if (!IsAlive) Die(attackerSeat);
        }
    }
}
