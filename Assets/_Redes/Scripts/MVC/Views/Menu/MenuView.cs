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
        private Text _note;
        private float _noteSince;
        private MenuStep _shown;
        private float _since;

        private readonly Dictionary<MenuStep, IMenuScreen> _screens = new Dictionary<MenuStep, IMenuScreen>
        {
            { MenuStep.Color, new ColorScreen() }, { MenuStep.Home, new HomeScreen() }, { MenuStep.Play, new PlayScreen() },
            { MenuStep.Online, new OnlineScreen() }, { MenuStep.Rooms, new RoomsScreen() }, { MenuStep.Mode, new ModeScreen() }, { MenuStep.Team, new TeamScreen() }, { MenuStep.Setup, new SetupScreen() }, { MenuStep.Waiting, new WaitingScreen() }, { MenuStep.Room, new RoomScreen() }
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
            OrientedScaler.Add(scaler, new Vector2(620f, 1136f));
            _shade = UiKit.Box(transform, UiKit.Ink, Vector2.zero, Vector2.zero, "Shade");
            UiKit.Stretch(_shade.rectTransform);
            _panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            _panel.SetParent(transform, false);
            _panel.sizeDelta = new Vector2(1000f, 580f);
        }

        public void SetVisible(bool visible) => gameObject.SetActive(visible);

        /// <summary>Por encima de todo (cambiar de modo en plena partida o sobre la tabla del final).</summary>
        public void Front(bool front) => GetComponent<Canvas>().sortingOrder = front ? 260 : 50;

        private bool _tall;

        public void Render(MenuStep step)
        {
            _tall = Tall.Now;
            _panel.sizeDelta = Tall.At(new Vector2(1000f, 580f), new Vector2(610f, 1110f));
            foreach (Transform child in _panel) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            if (!_screens.TryGetValue(step, out IMenuScreen screen)) return;
            if (step != _shown) { _shown = step; _since = Time.unscaledTime; _panel.localScale = Vector3.one * 0.95f; Dismiss(); }
            // Las pantallas livianas dejan ver el titulo y el fondo del menu.
            _shade.color = screen.Opaque ? UiKit.Ink : new Color(0f, 0f, 0f, 0f);
            _shade.raycastTarget = true;
            screen.Build(_panel, _menu);
            if (_menu.CanGoBack) UiKit.TextButton(_panel, "ATRÁS", false, Tall.At(new Vector2(-400f, -255f), new Vector2(-205f, -505f)), Tall.At(new Vector2(170f, 60f), new Vector2(180f, 80f)), 24, _menu.Back);
        }

        /// <summary>Aviso corto en rojo, abajo, que late y se apaga solo. No tapa ni bloquea nada.</summary>
        public void Flash(string message)
        {
            Dismiss();
            _note = UiKit.Label(transform, message, 22, Tall.At(new Vector2(0f, -235f), new Vector2(0f, -420f)), Tall.At(new Vector2(700f, 40f), new Vector2(600f, 40f)), new Color(1f, 0.25f, 0.22f));
            _note.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
            _noteSince = Time.unscaledTime;
        }

        private void Dismiss() { if (_note != null) Destroy(_note.gameObject); _note = null; }

        private void Update()
        {
            if (_note != null)
            {
                float age = Time.unscaledTime - _noteSince;
                _note.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.35f - age) * 1.2f + Mathf.Sin(age * 14f) * 0.04f);
                if (age > 2.2f) Dismiss();
            }
            if (Tall.Now != _tall) { _menu.Render(); return; }   // se giro el equipo
            if (_panel.localScale.x < 1f) _panel.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, (Time.unscaledTime - _since) / 0.16f);
        }
    }
}
