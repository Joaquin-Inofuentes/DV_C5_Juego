using UnityEngine;

namespace Redes.Player
{
    /// <summary>
    /// Apaga y prende el cuerpo solido del jugador al morir y reaparecer. La caida como muneco de trapo la hace
    /// el propio soldado (Art/SoldierRig), igual en todos los equipos y sin fisica de Unity.
    /// </summary>
    public class RagdollController : MonoBehaviour
    {
        private Rigidbody _mainRigidbody;
        private Collider _mainCollider;

        private void Awake()
        {
            _mainRigidbody = GetComponent<Rigidbody>();
            _mainCollider = GetComponent<Collider>();
        }

        public void SetRagdollActive(bool active, Vector3 forceDirection = default)
        {
            if (_mainRigidbody != null) _mainRigidbody.isKinematic = active;
            if (_mainCollider != null) _mainCollider.enabled = !active;
        }

        public void ResetBones() => SetRagdollActive(false);
    }
}
