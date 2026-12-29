using Redes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Al entrar al juego, una sola vez: con que color se juega.</summary>
    public class ColorPickView : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Ask()
        {
            // Las pruebas automaticas entran directo.
            if (RedesLog.HasArgument("-verbose") || RedesLog.ReadArgument("-color") != null) return;
            var go = new GameObject("[ColorPick]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            go.AddComponent<ColorPickView>().Build();
        }

        private void Build()
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var shade = Box(transform, new Color(0.05f, 0.07f, 0.12f, 1f), Vector2.zero, Vector2.zero);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            Label(transform, "PICK YOUR RING COLOR", 44, Color.white, new Vector2(0f, 200f), new Vector2(900f, 60f));
            int last = Hues.Saved;
            for (int i = 0; i < Hues.Count; i++)
            {
                int hue = i;
                var at = new Vector2((i % 4 - 1.5f) * 210f, i < 4 ? 60f : -110f);
                if (i == last) Box(transform, Color.white, at, new Vector2(200f, 160f));
                var swatch = Box(transform, Hues.Of(i), at, new Vector2(188f, 148f));
                var button = swatch.gameObject.AddComponent<Button>();
                button.targetGraphic = swatch;
                button.onClick.AddListener(() => { Hues.Saved = hue; Destroy(gameObject); });
                Label(swatch.transform, Hues.Names[i], 28, i == 0 || i == 3 || i == 5 || i == 7 ? Color.black : Color.white, Vector2.zero, new Vector2(188f, 40f));
            }
        }

        private static Image Box(Transform parent, Color color, Vector2 position, Vector2 size)
        {
            var image = new GameObject("Box", typeof(Image)).GetComponent<Image>();
            image.color = color;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            return image;
        }

        private static void Label(Transform parent, string value, int size, Color color, Vector2 position, Vector2 area)
        {
            var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = area;
            text.rectTransform.anchoredPosition = position;
        }
    }
}
