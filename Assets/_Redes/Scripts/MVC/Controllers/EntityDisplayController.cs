using System.Collections.Generic;
using UnityEngine;
using Redes.Models;
using Redes.Views;

namespace Redes.Controllers
{
    /// <summary>
    /// MVC - CONTROLLER. Keeps a pool of overlay views on the Canvas and anchors one to each active
    /// entity (via IEntityDisplayModel) by converting its world position to screen space.
    /// </summary>
    public class EntityDisplayController : MonoBehaviour
    {
        [Header("Prefab & Parent")]
        [SerializeField] private EntityDisplayView _viewPrefab;
        [SerializeField] private RectTransform _canvasParent;

        [Header("Tuning")]
        [SerializeField] private int _poolSize = 20;
        [SerializeField] private Vector3 _worldOffset = new Vector3(0f, 2.2f, 0f);

        private readonly List<EntityDisplayView> _pool = new List<EntityDisplayView>();
        private readonly List<IEntityDisplayModel> _activeEntities = new List<IEntityDisplayModel>();
        private Camera _mainCamera;

        private void Awake()
        {
            _mainCamera = Camera.main;
            InitializePool();
        }

        private void InitializePool()
        {
            enabled = false;   // nombre y barra los reemplaza la barra bajo cada soldado
            if (enabled == false) return;

            if (_viewPrefab == null || _canvasParent == null) return;

            for (int i = 0; i < _poolSize; i++)
            {
                var view = Instantiate(_viewPrefab, _canvasParent);
                foreach (var text in view.GetComponentsInChildren<UnityEngine.UI.Text>(true)) UiFxInstaller.StabilizeText(text);
                view.SetVisible(false);
                _pool.Add(view);
            }
        }

        private void LateUpdate()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
                if (_mainCamera == null) return;
            }

            CollectActiveEntities();

            for (int i = 0; i < _pool.Count; i++)
            {
                var view = _pool[i];
                if (i < _activeEntities.Count)
                {
                    UpdateView(view, _activeEntities[i]);
                }
                else
                {
                    view.SetVisible(false);
                }
            }
        }

        private void CollectActiveEntities()
        {
            _activeEntities.Clear();
            var players = Redes.Player.PlayerRegistry.All;
            foreach (var p in players)
            {
                if (p.IsActive)
                {
                    _activeEntities.Add(p);
                }
            }
        }

        private void UpdateView(EntityDisplayView view, IEntityDisplayModel entity)
        {
            Vector3 screenPos = _mainCamera.WorldToScreenPoint(entity.WorldPosition + _worldOffset);

            // Behind the camera: hide instead of drawing a mirrored bar.
            if (screenPos.z <= 0f)
            {
                view.SetVisible(false);
                return;
            }

            // De noche, sin luz encima no se ve la barra de vida.
            bool lit = Redes.Art.LightRig.Seen(entity.WorldPosition + Vector3.up) >= 0.18f;
            view.SetVisible(lit);
            view.SetPosition(screenPos);
            view.SetHealth(entity.HealthProgress);
            view.SetNickname(entity.Nickname);
            view.SetReloadProgress(entity.ReloadProgress, entity.IsReloading);
        }
    }
}
