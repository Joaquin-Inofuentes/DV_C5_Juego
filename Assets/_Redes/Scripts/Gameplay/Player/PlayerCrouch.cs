using Fusion;
using UnityEngine;
using Redes.Core;

namespace Redes.Player
{
    /// <summary>
    /// Extra mechanic: crouch while holding the crouch button.
    /// Scale, CharacterController height and transparency shrink while crouched; the state is
    /// [Networked] so every client sees it. Input is read on the State Authority to avoid host/client desync.
    /// </summary>
    public class PlayerCrouch : NetworkBehaviour
    {
        private const float SCALE_SPEED = 10f;
        private const float CROUCH_ALPHA = 0.6f;

        [Networked, OnChangedRender(nameof(OnCrouchChangedRender))]
        public NetworkBool IsCrouching { get; set; }

        private Vector3 _standingScale = Vector3.one;
        private Vector3 _crouchingScale;

        private CharacterController _controller;
        private PlayerEventBus _eventBus;

        private float _standingHeight;
        private float _crouchingHeight;
        private Vector3 _standingCenter;
        private Vector3 _crouchingCenter;
        private float _currentAlpha = 1f;

        private void Awake()
        {
            _eventBus      = GetComponent<PlayerEventBus>();
            _controller    = GetComponent<CharacterController>();
            _standingScale = transform.localScale;
            _crouchingScale = new Vector3(
                _standingScale.x,
                _standingScale.y * GameConstants.CROUCH_SCALE_Y,
                _standingScale.z);

            if (_controller != null)
            {
                _standingHeight = _controller.height;
                _crouchingHeight = _standingHeight * GameConstants.CROUCH_SCALE_Y;
                _standingCenter = _controller.center;
                _crouchingCenter = new Vector3(_standingCenter.x, _standingCenter.y * GameConstants.CROUCH_SCALE_Y, _standingCenter.z);
            }
        }

        public override void FixedUpdateNetwork()
        {
            // Keep the physical size in sync on every simulated tick (prediction included).
            if (_controller != null && _controller.enabled)
            {
                _controller.height = IsCrouching ? _crouchingHeight : _standingHeight;
                _controller.center = IsCrouching ? _crouchingCenter : _standingCenter;
            }

            if (!Object.HasStateAuthority) return;
            if (!MatchRules.IsPlaying) return;

            if (Photon.PlayerInputSource.TryGet(this, out Photon.NetworkInputData data))
            {
                bool wantsCrouch = data.Buttons.IsSet(Photon.InputButton.Crouch);

                if (wantsCrouch != IsCrouching)
                {
                    IsCrouching = wantsCrouch;
                    RedesLog.Info(RedesLog.PLAYER, $"Player {Object.InputAuthority} {(wantsCrouch ? "crouched" : "stood up")}");
                }
            }
        }

        public override void Render()
        {
            Vector3 targetScale = IsCrouching ? _crouchingScale : _standingScale;
            transform.localScale = Vector3.Lerp(
                transform.localScale,
                targetScale,
                Time.deltaTime * SCALE_SPEED);

            float targetAlpha = IsCrouching ? CROUCH_ALPHA : 1f;
            _currentAlpha = Mathf.MoveTowards(_currentAlpha, targetAlpha, Time.deltaTime * SCALE_SPEED);
            if (_currentAlpha == _appliedAlpha) return;
            _appliedAlpha = _currentAlpha;
            SetVisualsAlpha(_currentAlpha);
        }

        private float _appliedAlpha = 1f;

        private void SetVisualsAlpha(float alpha)
        {
            var spriteRenderers = GetComponentsInChildren<SpriteRenderer>();
            foreach (var sr in spriteRenderers)
            {
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }

            var renderers = GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                if (r is SpriteRenderer) continue;
                if (r.material != null)
                {
                    Color c = r.material.color;
                    c.a = alpha;
                    r.material.color = c;
                }
            }
        }

        private void OnCrouchChangedRender()
        {
            _eventBus?.TriggerCrouch(IsCrouching);

            string context = Object.HasInputAuthority ? "local" : "remote";
            RedesLog.Info(RedesLog.PLAYER, $"Player {Object.InputAuthority} ({context}) crouch state changed to {(IsCrouching ? "crouched" : "standing")}");
        }
    }
}
