using Fusion;
using UnityEngine;
using Redes.Core;

namespace Redes.Player
{
    /// <summary>
    /// Extra mechanic: limited magazine with a timed reload.
    /// Ammo and reload state are [Networked] so host and clients stay in sync.
    /// </summary>
    public class AmmoSystem : NetworkBehaviour
    {
        [Header("Tuning")]
        [SerializeField] private int _magazineSize = GameConstants.DEFAULT_MAGAZINE_SIZE;
                [SerializeField] private GameEventBus _eventBus;

        [Networked, OnChangedRender(nameof(OnAmmoChangedRender))] public int CurrentAmmo { get; set; }
        [Networked] public NetworkBool IsReloading { get; set; }
        [Networked] public TickTimer ReloadTimer { get; set; }

        private PlayerEventBus _playerEventBus;

        public float ReloadProgress
        {
            get
            {
                if (!IsReloading) return 1f;
                float remaining = ReloadTimer.RemainingTime(Runner) ?? 0f;
                return Mathf.Clamp01(1f - (remaining / ReloadSeconds));
            }
        }

        public bool HasAmmo => CurrentAmmo > 0;
        /// <summary>Recarga corta: se lee en la animacion y no corta el ritmo.</summary>
        public const float ReloadSeconds = 0.45f;

        public event System.Action<int> OnAmmoChanged;

        private void Awake()
        {
            _playerEventBus = GetComponent<PlayerEventBus>();
        }

        private void OnAmmoChangedRender()
        {
            OnAmmoChanged?.Invoke(CurrentAmmo);
        }

        public override void Spawned()
        {
            if (Object.HasStateAuthority)
            {
                CurrentAmmo = _magazineSize;
            }
            OnAmmoChanged?.Invoke(CurrentAmmo);
        }

        /// <summary>Consumes one round. Returns false if empty or reloading.</summary>
        public bool TryConsume()
        {
            if (IsReloading || CurrentAmmo <= 0) return false;
            CurrentAmmo--;
            return true;
        }

        public void StartReload()
        {
            if (IsReloading || CurrentAmmo == _magazineSize) return;

            // El invitado vuelve a simular ticks ya vistos: los avisos (sonido, animacion) van una sola vez.
            if (Runner.IsForward)
            {
                RedesLog.Info(RedesLog.AMMO, $"Player {Object.InputAuthority} started reloading");
                if (_eventBus != null) _eventBus.TriggerPlayerReloadStarted(Object.InputAuthority);
                if (_playerEventBus != null) _playerEventBus.TriggerReload();
            }

            if (Object.HasStateAuthority)
            {
                IsReloading = true;
                ReloadTimer = TickTimer.CreateFromSeconds(Runner, ReloadSeconds);
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (Object.HasStateAuthority && IsReloading && ReloadTimer.Expired(Runner))
            {
                CurrentAmmo = _magazineSize;
                IsReloading = false;
                RedesLog.Info(RedesLog.AMMO, $"Player {Object.InputAuthority} finished reloading");
            }
        }
    }
}
