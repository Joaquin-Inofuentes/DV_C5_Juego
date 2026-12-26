using Fusion;

namespace Redes.Combat
{
    /// <summary>
    /// SOLID (Interface Segregation + Dependency Inversion):
    /// Anything that can be hit implements this. Projectile depends on this
    /// abstraction, NOT on PlayerHealth directly, so new damageable things
    /// (crates, turrets) can be added without touching combat code.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>
        /// Applies damage. 'attackerSeat' (-1 = el escenario) identifies who scored the hit (needed for the win/lose notification).
        /// </summary>
        void TakeDamage(int amount, int attackerSeat);

        bool IsAlive { get; }
    }
}
