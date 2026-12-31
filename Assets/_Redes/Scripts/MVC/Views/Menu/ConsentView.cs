using Redes.Controllers;
using Redes.Models;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>La pregunta, en el inicio y una sola vez, de si se guardan datos de uso. Se cambia en el menu de opciones.</summary>
    public static class ConsentView
    {
        public static void Build(RectTransform panel, MenuController menu)
        {
            if (ConsentModel.Answered) return;
            var card = UiKit.Button(panel, UiKit.Card, new Vector2(0f, -232f), new Vector2(900f, 104f), () => { }, "Consent");
            UiKit.Label(card.transform, "¿Guardamos datos anónimos de uso para mejorar el juego?", 21, new Vector2(-150f, 18f), new Vector2(560f, 56f));
            UiKit.Label(card.transform, "País, tipo de aparato, partidas y puntajes. Sin tu ubicación exacta.", 15, new Vector2(-150f, -28f), new Vector2(560f, 22f), UiKit.Soft);
            UiKit.TextButton(card.transform as RectTransform, "SÍ", true, new Vector2(220f, 0f), new Vector2(150f, 70f), 30, () => Answer(true, menu));
            UiKit.TextButton(card.transform as RectTransform, "NO", false, new Vector2(372f, 0f), new Vector2(130f, 70f), 30, () => Answer(false, menu));
        }

        private static void Answer(bool allowed, MenuController menu)
        {
            ConsentModel.Set(allowed);
            menu.Render();
        }
    }
}
