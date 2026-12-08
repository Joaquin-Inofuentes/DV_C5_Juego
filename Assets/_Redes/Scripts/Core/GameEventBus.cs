using System;
using UnityEngine;
using Fusion;

namespace Redes.Core
{
    /// <summary>
    /// Global event bus. Decouples network logic from visual/audio responses so any system
    /// (UI, audio, game flow) can react to key events without direct cross references.
    /// </summary>
    [CreateAssetMenu(fileName = "GameEventBus", menuName = "Redes/Game Event Bus")]
    public class GameEventBus : ScriptableObject
    {
        /// <summary>Raised when a player fires a shot.</summary>
        public event Action<PlayerRef> OnPlayerShooting;

        /// <summary>Raised when a player starts reloading.</summary>
        public event Action<PlayerRef> OnPlayerReloadStarted;

        /// <summary>Raised when a player takes damage. Arguments: victim, new health, attacker.</summary>
        public event Action<PlayerRef, int, PlayerRef> OnPlayerTookDamage;

        /// <summary>Raised when a player dies (health = 0). Arguments: victim, attacker.</summary>
        public event Action<PlayerRef, PlayerRef> OnPlayerDied;

        public void TriggerPlayerShooting(PlayerRef player)
        {
            OnPlayerShooting?.Invoke(player);
        }

        public void TriggerPlayerReloadStarted(PlayerRef player)
        {
            OnPlayerReloadStarted?.Invoke(player);
        }

        public void TriggerPlayerTookDamage(PlayerRef victim, int newHealth, PlayerRef attacker)
        {
            OnPlayerTookDamage?.Invoke(victim, newHealth, attacker);
        }

        public void TriggerPlayerDied(PlayerRef victim, PlayerRef attacker)
        {
            OnPlayerDied?.Invoke(victim, attacker);
        }
    }
}
