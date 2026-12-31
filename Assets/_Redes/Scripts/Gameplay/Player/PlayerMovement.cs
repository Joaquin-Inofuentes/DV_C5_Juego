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
        private NetworkPlayer _self;

        [Networked] public Vector3 NetworkVelocity { get; set; }
        [Networked] public TickTimer SpeedBoost { get; set; }

        private const float BoostFactor = 1.6f, IceGrip = 9f;

        public bool IsBoosted => Runner != null && !SpeedBoost.ExpiredOrNotRunning(Runner);
        public void Boost(float seconds) => SpeedBoost = TickTimer.CreateFromSeconds(Runner, seconds);

        /// <summary>Host: lleva al jugador a otro punto (tren, teletransporte) sin que se vea deslizar.</summary>
        public void Place(Vector3 position)
        {
            bool wasEnabled = _controller != null && _controller.enabled;
            if (wasEnabled) _controller.enabled = false;
            if (TryGetComponent(out NetworkTransform networkTransform)) networkTransform.Teleport(position);
            else transform.position = position;
            if (wasEnabled) _controller.enabled = true;
        }

        private void Awake()
        {
            _eventBus = GetComponent<PlayerEventBus>();
            _self = GetComponent<NetworkPlayer>();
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

        /// <summary>
        /// Quita de la velocidad lo que se meteria adentro de otro jugador (rodearlo sigue andando). La fisica sola no
        /// alcanza: ve al otro donde se lo dibujo, no donde esta en el tick, y al chocar de frente se atravesaban.
        /// </summary>
        private Vector3 StopAtPlayers(Vector3 velocity)
        {
            float reach = 2f * (_controller.radius * transform.lossyScale.x + _controller.skinWidth);
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer other = all[i];
                if (other == null || other.gameObject == gameObject || other.Object == null || !other.Object.IsValid || !other.Health.IsAlive) continue;

                Vector3 to = other.transform.position - transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance < 0.01f) continue;

                to /= distance;
                float excess = Vector3.Dot(velocity, to) - Mathf.Max(0f, distance - reach) / Runner.DeltaTime;
                if (excess > 0f) velocity -= to * excess;
            }
            return velocity;
        }

        private int _syncedFrame = -1;

        public override void FixedUpdateNetwork()
        {
            if (Runner == null || !Runner.IsRunning || !MatchRules.IsPlaying || !_self.Health.IsAlive)
            {
                NetworkVelocity = Vector3.zero;
                return;
            }

            if (PlayerInputSource.TryGet(this, out NetworkInputData data))
            {
                Vector3 dir = new Vector3(data.Move.x, 0, data.Move.y);
                Vector3 moveVelocity = dir.normalized * (_moveSpeed * (IsBoosted ? BoostFactor : 1f) * _self.Haste * (_self.Beast ? Balance.CombatRules.BeastFactor : 1f));

                Vector3 wind = Vector3.zero;
                var map = Maps.MapDirector.Instance;
                if (map != null)
                {
                    if (map.Slippery)   // en el hielo cuesta arrancar y frenar
                    {
                        var current = new Vector3(NetworkVelocity.x, 0f, NetworkVelocity.z);
                        moveVelocity = Vector3.MoveTowards(current, moveVelocity, IceGrip * Runner.DeltaTime);
                    }
                    if (map.Traps != null) moveVelocity = map.Traps.Slow(transform.position, NetworkVelocity, moveVelocity, Runner.DeltaTime);
                    wind = map.Wind();
                    if (map.Weather != null) moveVelocity = map.Weather.Water(transform.position, moveVelocity);
                }

                if (MatchSetup.Zombies)
                {
                    if (_self.HeldBy != 0) { }   // agarrado: se resuelve abajo
                    else if (_self.Infected > 0) moveVelocity = _self.DashTimer.ExpiredOrNotRunning(Runner) ? moveVelocity * Modes.Versus.Speed(_self.Infected) : _self.Dash;
                    else
                    {
                        if (Modes.Survivor.Has(_self, Modes.Card.Swift)) moveVelocity *= 1.12f;
                        if (_self.Slowed) moveVelocity *= 0.55f;
                        if (_self.Carrying) moveVelocity *= 0.7f;
                    }
                }

                if (_self.HeldBy != 0) moveVelocity = _self.Pull;   // lo tienen agarrado (zombie o tornado): va adonde lo llevan
                Vector3 own = moveVelocity;   // lo que camina, sin el empuje del viento
                moveVelocity += wind;

                if (_controller != null)
                {
                    // Clients predicting enable it temporarily; the host already has it enabled.
                    bool wasEnabled = _controller.enabled;
                    // Se apaga y prende tambien en el host: si no, Move arranca desde la posicion interpolada del
                    // ultimo dibujo y no desde la del tick, y se camina mas lento cuantos menos cuadros haya.
                    // Con varios pasos en el mismo cuadro, del segundo en adelante ya esta en su sitio.
                    if (_syncedFrame != Time.frameCount || !_controller.enabled)
                    {
                        _syncedFrame = Time.frameCount;
                        _controller.enabled = false;
                        _controller.enabled = true;
                    }
                    moveVelocity = StopAtPlayers(moveVelocity);

                    if (!_controller.isGrounded)
                    {
                        moveVelocity.y = -9.81f;
                    }

                    Vector3 before = transform.position;
                    _controller.Move(moveVelocity * Runner.DeltaTime);

                    // CharacterController.velocity divide por Time.deltaTime (el cuadro), no por el tick: a 60 fps con
                    // ticks de 16 Hz decia 18.7 u/s caminando a 5. Se mide lo recorrido en el tick.
                    Vector3 real = (transform.position - before) / Runner.DeltaTime;
                    NetworkVelocity = wind == Vector3.zero ? new Vector3(real.x, 0f, real.z) : own;

                    if (!wasEnabled) _controller.enabled = false;
                }
                else
                {
                    transform.position += moveVelocity * Runner.DeltaTime;
                    NetworkVelocity = own;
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
