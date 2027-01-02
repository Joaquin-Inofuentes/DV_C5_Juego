using Fusion;
using UnityEngine;
using Redes.Combat;

namespace Redes.Maps
{
    /// <summary>Barril que explota al primer impacto. El estado vive en la red (un bit por barril).</summary>
    public class ExplosiveBarrel : MonoBehaviour, IDamageable
    {
        public int Index;
        public bool IsAlive { get; private set; } = true;

        public void TakeDamage(int amount, int attackerSeat) => MapDirector.Instance?.Damage.Detonate(Index);

        public void Show(bool alive)
        {
            IsAlive = alive;
            gameObject.SetActive(alive);
        }
    }
}
