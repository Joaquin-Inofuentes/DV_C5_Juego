using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Un titulo en una sola linea: si no entra en su ancho, se achica.</summary>
    public static class TextFit
    {
        public static void OneLine(Text text, string value, int size)
        {
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.fontSize = size;
            text.text = value;
            float width = text.rectTransform.rect.width * 0.94f, wanted = text.preferredWidth;
            if (width > 0f && wanted > width) text.fontSize = Mathf.FloorToInt(size * width / wanted);
        }
    }
}
