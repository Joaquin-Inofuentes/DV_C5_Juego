using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Las piezas de las pantallas del menu: cajas, textos y botones hechos por codigo.</summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.06f, 0.08f, 0.13f, 1f);
        public static readonly Color Card = new Color(0.2f, 0.25f, 0.36f, 1f);
        public static readonly Color Accent = new Color(0.95f, 0.5f, 0.12f, 1f);
        public static readonly Color Soft = new Color(1f, 0.82f, 0.5f);

        private static Font _font;
        private static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Image Box(Transform parent, Color color, Vector2 position, Vector2 size, string name = "Box")
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            return image;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Text Label(Transform parent, string value, int size, Vector2 position, Vector2 area, Color? color = null)
        {
            var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = Font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color ?? Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.sizeDelta = area;
            text.rectTransform.anchoredPosition = position;
            return text;
        }

        /// <summary>Boton que crece al pasar el puntero y se hunde al tocarlo.</summary>
        public static Button Button(Transform parent, Color color, Vector2 position, Vector2 size, Action onClick, string name = "Button")
        {
            var image = Box(parent, color, position, size, name);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            image.gameObject.AddComponent<ButtonFx>();
            button.onClick.AddListener(() => onClick());
            return button;
        }

        /// <summary>El boton principal de la pantalla (siguiente, empezar): abajo a la derecha, o a lo ancho en vertical.</summary>
        public static Button Primary(Transform parent, string text, Action onClick) =>
            TextButton(parent, text, true, Tall.At(new Vector2(330f, -250f), new Vector2(110f, -505f)), Tall.At(new Vector2(300f, 70f), new Vector2(380f, 80f)), 30, onClick);

        public static Button TextButton(Transform parent, string text, bool chosen, Vector2 position, Vector2 size, int fontSize, Action onClick)
        {
            var button = Button(parent, chosen ? Accent : Card, position, size, onClick);
            Label(button.transform, text, fontSize, Vector2.zero, size);
            return button;
        }
    }
}
