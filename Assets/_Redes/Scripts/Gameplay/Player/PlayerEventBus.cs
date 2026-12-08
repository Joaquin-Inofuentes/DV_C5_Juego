using System;
using UnityEngine;

namespace Redes.Player
{
    /// <summary>
    /// Mini Event Bus for a single player instance to decouple player logic from views.
    /// Each player prefab has this script, which acts as a dispatcher for player-specific actions.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerEventBus : MonoBehaviour
    {
        // Attacker PlayerId and the bullet GameObject (or null).
        public Action<int, GameObject> OnTookDamage;

        // Argument: animation speed.
        public Action<float> OnShoot;

        // Argument: horizontal velocity.
        public Action<Vector3> OnMove;

        public Action OnSpawned;

        // Argument: hit direction.
        public Action<Vector3> OnDied;

        public Action OnReload;

        // Arguments: current ammo, magazine size.
        public Action<int, int> OnAmmoChanged;

        // Argument: is crouching.
        public Action<bool> OnCrouch;

        // Arguments: origin and destination positions.
        public Action<Vector3, Vector3> OnTeleport;

        public void TriggerTookDamage(int attackerId, GameObject bulletObj)
        {
            OnTookDamage?.Invoke(attackerId, bulletObj);
        }

        public void TriggerShoot(float animSpeed = 1f)
        {
            OnShoot?.Invoke(animSpeed);
        }

        public void TriggerMove(Vector3 velocity)
        {
            OnMove?.Invoke(velocity);
        }

        public void TriggerSpawned()
        {
            OnSpawned?.Invoke();
        }

        public void TriggerDied(Vector3 hitDirection = default)
        {
            OnDied?.Invoke(hitDirection);
        }

        public void TriggerReload()
        {
            OnReload?.Invoke();
        }

        public void TriggerAmmoChanged(int currentAmmo, int maxMagazine)
        {
            OnAmmoChanged?.Invoke(currentAmmo, maxMagazine);
        }

        public void TriggerCrouch(bool isCrouching)
        {
            OnCrouch?.Invoke(isCrouching);
        }

        public void TriggerTeleport(Vector3 origin, Vector3 destination)
        {
            OnTeleport?.Invoke(origin, destination);
        }
    }
}
