using System;
using UnityEngine;
using UnityEngine.UI;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>MVC view for the main menu. It exposes button clicks as events and holds no flow logic.</summary>
    public class MainMenuView : MonoBehaviour
    {
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _quitButton;

        public event Action OnPlayClicked;
        public event Action OnQuitClicked;
        public event Action OnSplitClicked;
        public event Action OnBotClicked;

        private void Awake()
        {
            if (_playButton != null) _playButton.onClick.AddListener(() => OnPlayClicked?.Invoke());
            if (_quitButton != null) _quitButton.onClick.AddListener(() => OnQuitClicked?.Invoke());
            BuildSplitButtons();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_quitButton != null) _quitButton.gameObject.SetActive(false);   // en el navegador no se puede cerrar
#endif
        }

        /// <summary>Online, contra la IA, pantalla partida, y abajo el check de division junto al selector de nivel.</summary>
        private void BuildSplitButtons()
        {
            if (_playButton == null || _quitButton == null) return;
            var playRect = (RectTransform)_playButton.transform;
            var split = Instantiate(_playButton, playRect.parent);
            split.name = "SplitButton";
            var bot = Instantiate(_playButton, playRect.parent);
            bot.name = "BotButton";
            var check = Instantiate(_quitButton, playRect.parent);
            check.name = "StackedToggle";
            var map = Instantiate(_quitButton, playRect.parent);
            map.name = "MapButton";

            var credits = Instantiate(_quitButton, playRect.parent);
            credits.name = "CreditsButton";
            Slot(credits, "CREDITS", 0f, 0f, 250f);
            var corner = (RectTransform)credits.transform;
            corner.anchorMin = corner.anchorMax = corner.pivot = Vector2.one;
            corner.anchoredPosition = new Vector2(-24f, -24f);
            corner.sizeDelta = new Vector2(250f, 84f);
            credits.gameObject.SetActive(true);
            credits.onClick.AddListener(Redes.Photon.TouchSticks.Credits);

            Slot(_playButton, "PLAY ONLINE", 0f, -40f, 720f);
            Slot(bot, "VS AI", 0f, -168f, 720f);
            Slot(split, "SPLIT SCREEN", 0f, -296f, 720f);
            Slot(check, "TOP / BOTTOM", -255f, -424f, 490f);
            Slot(map, "ARENAS", 255f, -424f, 490f);
            MapButton.Attach(map);

            split.onClick.AddListener(() => MapSelectView.Show(_ => OnSplitClicked?.Invoke()));
            bot.onClick.AddListener(() => MapSelectView.Show(_ => OnBotClicked?.Invoke()));

            var checkLabel = check.GetComponentInChildren<Text>(true);
            if (checkLabel != null) checkLabel.rectTransform.offsetMin += new Vector2(90f, 0f);
            var box = Square(check.transform, "Box", 58f, Color.white);
            box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
            box.anchoredPosition = new Vector2(56f, 0f);
            var mark = Square(box, "Mark", 38f, new Color(0.91f, 0.42f, 0.09f));
            mark.gameObject.SetActive(SplitScreen.Stacked);
            check.onClick.AddListener(() =>
            {
                SplitScreen.Stacked = !SplitScreen.Stacked;
                mark.gameObject.SetActive(SplitScreen.Stacked);
            });
        }

        /// <summary>Posicion desde el centro de la pantalla, en unidades del lienzo.</summary>
        private static void Slot(Button button, string label, float x, float y, float width)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, 108f);
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null) text.text = label;
        }

        private static RectTransform Square(Transform parent, string name, float size, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image.rectTransform;
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }
    }
}
