using Redes.Combat;
using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Con pantalla tactil, marca a quien va a ir el disparo: el mismo calculo que hace el host.</summary>
    public class AimReticleView : MonoBehaviour
    {
        private RectTransform _mark;
        private Vector3 _target;
        private bool _found;
        private float _next;

        [RuntimeInitializeOnLoadMethod]
        private static void Create()
        {
            if (Application.isBatchMode) return;
            var go = new GameObject("[AimReticle]", typeof(Canvas));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            go.AddComponent<AimReticleView>();
        }

        private void LateUpdate()
        {
            var me = PlayerRegistry.Local;
            Camera camera = Camera.main;
            bool on = TouchSticks.Active && !SplitScreen.Split && camera != null && me != null && me.IsSpawned && me.Health.IsAlive;
            if (on && Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.1f;
                Vector3 from = me.transform.position + Vector3.up;
                _found = AimAssist.Find(me.Runner.GetPhysicsScene(), me, from, me.transform.forward, true, out Vector3 way);
                _target = from + way;
            }
            bool show = on && _found;
            if (_mark == null)
            {
                if (!show) return;
                _mark = (RectTransform)Icons.Make(transform, Icon.Target, new Color(1f, 0.35f, 0.25f, 0.9f), 10f).transform;
                _mark.anchorMin = _mark.anchorMax = Vector2.zero;
            }
            _mark.gameObject.SetActive(show);
            if (!show) return;
            _mark.sizeDelta = Vector2.one * (Screen.height > Screen.width ? Screen.width : Screen.height) * 0.09f;
            _mark.anchoredPosition = camera.WorldToScreenPoint(_target);
            _mark.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 90f);
        }
    }
}
