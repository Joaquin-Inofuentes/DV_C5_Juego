using Redes.Controllers;
using Redes.Core;
using UnityEngine;

namespace Redes.Views.Screens
{
    /// <summary>Primer paso: el color favorito. Los ocupados en la sala se ven apagados y avisan al tocarlos.</summary>
    public class ColorScreen : IMenuScreen
    {
        private static readonly string[] Names = { "AMARILLO", "AZUL", "ROJO", "VERDE", "VIOLETA", "CELESTE", "NARANJA", "BLANCO" };

        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            UiKit.Label(panel, "ELIGE TU COLOR FAVORITO", Tall.Now ? 36 : 44, Tall.At(new Vector2(0f, 210f), new Vector2(0f, 430f)), Tall.At(new Vector2(960f, 60f), new Vector2(600f, 60f)));
            for (int i = 0; i < Hues.Count; i++)
            {
                int hue = i;
                bool taken = (menu.TakenColors & (1 << i)) != 0;
                var at = Tall.At(new Vector2((i % 4 - 1.5f) * 215f, i < 4 ? 65f : -115f), new Vector2(i % 2 == 0 ? -150f : 150f, 290f - i / 2 * 190f));
                var size = Tall.At(new Vector2(192f, 152f), new Vector2(276f, 172f));
                if (i == Hues.Saved && !taken) UiKit.Box(panel, Color.white, at, size + new Vector2(12f, 12f));
                Color color = taken ? Color.Lerp(Hues.Of(i), new Color(0.2f, 0.22f, 0.27f), 0.86f) : Hues.Of(i);
                var button = UiKit.Button(panel, color, at, size, () => menu.PickColor(hue), "Color" + i);
                bool dark = !taken && (i == 0 || i == 3 || i == 5 || i == 7);
                UiKit.Label(button.transform, Names[i], 27, Vector2.zero, new Vector2(190f, 80f), taken ? new Color(1f, 1f, 1f, 0.25f) : dark ? Color.black : Color.white);
            }
        }
    }
}
