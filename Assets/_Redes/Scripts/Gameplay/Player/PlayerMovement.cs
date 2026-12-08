using Fusion;
using UnityEngine;
using Redes.Core;
using Redes.Photon;

namespace Redes.Player
{
    /// <summary>
    /// Top-down movement, simulated identically on host and clients via Fusion input.
    /// </summary>
    public class PlayerMovement : NetworkBehaviour
    {
        [Header("Tuning")]
        [SerializeField] private float _moveSpeed = GameConstants.DEFAULT_MOVE_SPEED;

        [SerializeField] private Rigidbody _body;
        private CharacterController _controller;
        private PlayerEventBus _eventBus;

        [Networked] public Vector3 NetworkVelocity { get; set; }

        private void Awake()
        {
            _eventBus = GetComponent<PlayerEventBus>();
            _controller = GetComponent<CharacterController>();

            if (_controller != null)
            {
                // Disabled by default so NetworkTransform can roll back freely; it is only enabled during Move().
                _controller.enabled = false;
            }
        }

        public override void Spawned()
        {
            if (_controller != null)
            {
                // The host keeps the collider on so bullet overlap checks can hit it; clients keep it off for rollback.
                _controller.enabled = Object.HasStateAuthority;
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (Runner == null || !Runner.IsRunning || !MatchRules.IsPlaying)
            {
                NetworkVelocity = Vector3.zero;
                return;
            }

            if (GetInput(out NetworkInputData data))
            {
                Vector3 dir = new Vector3(data.Move.x, 0, data.Move.y);
                Vector3 moveVelocity = dir.normalized * _moveSpeed;

                if (_controller != null)
                {
                    // Clients predicting enable it temporarily; the host already has it enabled.
                    bool wasEnabled = _controller.enabled;
                    if (!wasEnabled) _controller.enabled = true;

                    if (!_controller.isGrounded)
                    {
                        moveVelocity.y = -9.81f;
                    }

                    _controller.Move(moveVelocity * Runner.DeltaTime);
                    NetworkVelocity = _controller.velocity;

                    if (!wasEnabled) _controller.enabled = false;
                }
                else
                {
                    transform.position += moveVelocity * Runner.DeltaTime;
                    NetworkVelocity = moveVelocity;
                }

                Vector3 horizontalVelocity = moveVelocity;
                horizontalVelocity.y = 0;

                if (_eventBus != null && horizontalVelocity.sqrMagnitude > 0.01f)
                {
                    _eventBus.TriggerMove(horizontalVelocity);
                }

                Vector3 lookPos = new Vector3(data.AimDirection.x, transform.position.y, data.AimDirection.y);
                Vector3 lookDir = lookPos - transform.position;
                lookDir.y = 0;

                if (lookDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(lookDir);
                }
            }
        }
    }
}
