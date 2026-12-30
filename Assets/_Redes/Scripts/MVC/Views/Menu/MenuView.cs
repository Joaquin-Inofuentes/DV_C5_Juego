using System.Collections.Generic;
using Redes.Controllers;
using Redes.Models;
using Redes.Views.Screens;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>MVC view del menu: el lienzo, el boton de volver y la pantalla del paso actual.</summary>
    public class MenuView : MonoBehaviour
    {
        private MenuController _menu;
        private Image _shade;
        private RectTransform _panel;
        private GameObject _popup;
        private MenuStep _shown;
        private float _since;

        private readonly Dictionary<MenuStep, IMenuScreen> _screens = new Dictionary<MenuStep, IMenuScreen>
        {
            { MenuStep.Color, new ColorScreen() }, { MenuStep.Home, new HomeScreen() }, { MenuStep.Play, new PlayScreen() },
            { MenuStep.Online, new OnlineScreen() }, { MenuStep.Rooms, new RoomsScreen() }, { MenuStep.Split, new SplitChoiceScreen() },
            { MenuStep.Mode, new ModeScreen() }, { MenuStep.Setup, new SetupScreen() }, { MenuStep.Waiting, new WaitingScreen() }
        };

        public bool Visible => gameObject.activeSelf;

        public static MenuView Create(Transform parent, MenuController menu)
        {
            var go = new GameObject("View", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<MenuView>();
            view.Build(menu);
            go.SetActive(false);
            return view;
        }

        private void Build(MenuController menu)
        {
            _menu = menu;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _shade = UiKit.Box(transform, UiKit.Ink, Vector2.zero, Vector2.zero, "Shade");
            UiKit.Stretch(_shade.rectTransform);
            _panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            _panel.SetParent(transform, false);
            _panel.sizeDelta = new Vector2(1000f, 580f);
        }

        public void SetVisible(bool visible) => gameObject.SetActive(visible);

        public void Render(MenuStep step)
        {
            foreach (Transform child in _panel) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            if (!_screens.TryGetValue(step, out IMenuScreen screen)) return;
            if (step != _shown) { _shown = step; _since = Time.unscaledTime; _panel.localScale = Vector3.one * 0.95f; Dismiss(); }
            // Las pantallas livianas dejan ver el titulo y el fondo del menu.
            _shade.color = screen.Opaque ? UiKit.Ink : new Color(0f, 0f, 0f, 0f);
            _shade.raycastTarget = true;
            screen.Build(_panel, _menu);
            if (_menu.CanGoBack) UiKit.TextButton(_panel, "ATRÁS", false, new Vector2(-400f, -255f), new Vector2(170f, 60f), 24, _menu.Back);
        }

        /// <summary>Aviso que tapa la pantalla hasta que se acepta.</summary>
        public void Popup(string message)
        {
            Dismiss();
            var veil = UiKit.Box(transform, new Color(0f, 0f, 0f, 0.7f), Vector2.zero, Vector2.zero, "Popup");
            UiKit.Stretch(veil.rectTransform);
            veil.raycastTarget = true;
            var box = UiKit.Box(veil.transform, UiKit.Card, Vector2.zero, new Vector2(560f, 260f));
            UiKit.Label(box.transform, message, 28, new Vector2(0f, 40f), new Vector2(520f, 140f));
            UiKit.TextButton(box.transform, "ENTENDIDO", true, new Vector2(0f, -75f), new Vector2(280f, 70f), 26, Dismiss);
            _popup = veil.gameObject;
        }

        private void Dismiss() { if (_popup != null) Destroy(_popup); _popup = null; }

        private void Update()
        {
            if (_panel.localScale.x < 1f) _panel.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, (Time.unscaledTime - _since) / 0.16f);
        }
    }
}
