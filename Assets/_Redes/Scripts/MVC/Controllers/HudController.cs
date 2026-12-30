using UnityEngine;
using Redes.Core;
using Redes.Models;
using Redes.Views;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Controllers
{
    /// <summary>
    /// MVC controller that binds the LOCAL player's networked state to the HUD.
    /// The local NetworkPlayer calls Bind() when it spawns; from then on the HUD mirrors the networked values.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        private const float MovingSpeedThreshold = 0.01f;

        [SerializeField] private GameHudView _hudView;
        [SerializeField] private TeleportCooldownView _teleportCooldownView;

        private PlayerModel _model;
        private NetworkPlayer _localPlayer;

        public void Bind(NetworkPlayer player)
        {
            _localPlayer = player;
            _model = new PlayerModel();

            _model.OnHealthChanged += health => { if (_hudView != null) _hudView.ShowHealth(health); };
            _model.OnAmmoChanged += ammo => { if (_hudView != null) _hudView.ShowAmmo(ammo, Redes.Player.PlayerRegistry.Local != null && Redes.Player.PlayerRegistry.Local.Ammo != null ? Redes.Player.PlayerRegistry.Local.Ammo.Capacity : GameConstants.DEFAULT_MAGAZINE_SIZE); };

            if (player.Health != null)
            {
                player.Health.OnHealthChanged += _model.SetHealth;
                _model.SetHealth(player.Health.CurrentHealth);
            }

            if (player.Ammo != null)
            {
                player.Ammo.OnAmmoChanged += _model.SetAmmo;
                _model.SetAmmo(player.Ammo.CurrentAmmo);
            }

            if (_teleportCooldownView != null && player.Teleport != null)
                _teleportCooldownView.Bind(player.Teleport, player.EventBus, player.transform);
        }

        private void Update()
        {
            if (_hudView == null || _localPlayer == null || _localPlayer.Object == null || !_localPlayer.Object.IsValid) return;

            _hudView.ShowState(ResolveStateLabel());

            if (_localPlayer.Ammo != null)
                _hudView.ShowReloadProgress(_localPlayer.Ammo.ReloadProgress);

            if (IsValid(_localPlayer.Crouch))
                _hudView.ShowCrouch(_localPlayer.Crouch.IsCrouching);
        }

        private string ResolveStateLabel()
        {
            if (IsValid(_localPlayer.Crouch) && _localPlayer.Crouch.IsCrouching) return "Agachado";
            if (IsValid(_localPlayer.Ammo) && _localPlayer.Ammo.IsReloading) return "Recargando";
            if (_localPlayer.Shooting != null && _localPlayer.Shooting.IsShooting) return "Disparando";
            if (_localPlayer.Movement != null && _localPlayer.Movement.NetworkVelocity.sqrMagnitude > MovingSpeedThreshold) return "Moviéndose";
            return "Quieto";
        }

        private static bool IsValid(Fusion.NetworkBehaviour behaviour)
        {
            return behaviour != null && behaviour.Object != null && behaviour.Object.IsValid;
        }
    }
}
