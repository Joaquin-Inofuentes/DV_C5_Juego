using Redes.Controllers;
using Redes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views.Screens
{
    /// <summary>El modo de juego: una tarjeta por modo con un dibujo simple que lo identifica.</summary>
    public class ModeScreen : IMenuScreen
    {
        private static readonly string[] Names = { "SOLOS", "EQUIPOS", "BANDERAS", "LA LIMUSINA", "SUPERVIVENCIA", "HISTORIA ZOMBIE", "CARRILES (MOBA)", "ESTRATEGIA (RTS)", "VERSUS" };
        private static readonly string[] About =
        {
            "Todos contra todos: gana quien primero llega a las bajas.",
            "Azules contra rojos: cada baja suma para tu equipo.",
            "Trae la bandera enemiga a tu base tres veces.",
            "Los azules escoltan la limusina y los rojos la frenan.",
            "Aguanta las oleadas de zombies y levanta a tus compañeros.",
            "La campaña: niveles con historia, puzles y jefes.",
            "Empuja con tus súbditos, rompe torres y destruye la base.",
            "Toma puntos, compra tropas y vence. Incluye la historia de guerra.",
            "Un equipo sobrevive y el otro juega como los infectados."
        };

        // En que orden se ven: las arenas, despues los de estrategia y despues los de zombies.
        private static readonly int[] Order = { 0, 1, 2, 3, 6, 5, 4, 7, 8 };

        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            UiKit.Label(panel, "MODO DE JUEGO", 34, Tall.At(new Vector2(0f, 262f), new Vector2(0f, 470f)), new Vector2(600f, 44f));
            for (int slot = 0; slot < Names.Length; slot++)
            {
                int i = Order[slot];
                Mode mode = (Mode)i;
                bool chosen = MatchSetup.Selected == mode;
                var at = Tall.At(new Vector2(slot < 5 ? (slot - 2) * 196f : (slot - 6.5f) * 196f, slot < 5 ? 148f : -36f), new Vector2((slot % 3 - 1) * 198f, 300f - slot / 3 * 196f));
                var card = UiKit.Button(panel, chosen ? UiKit.Accent : UiKit.Card, at, new Vector2(188f, 172f), () => menu.ChooseMode(mode), "Mode" + i);
                var icon = new GameObject("Icon", typeof(RawImage)).GetComponent<RawImage>();
                icon.transform.SetParent(card.transform, false);
                icon.raycastTarget = false;
                icon.texture = Resources.Load<Texture2D>("ModeIcons/mode" + i);
                icon.rectTransform.sizeDelta = new Vector2(176f, 118f);
                icon.rectTransform.anchoredPosition = new Vector2(0f, 20f);
                UiKit.Label(card.transform, Names[i], 16, new Vector2(0f, -63f), new Vector2(184f, 40f));
            }
            UiKit.Label(panel, About[(int)MatchSetup.Selected], 21, Tall.At(new Vector2(0f, -160f), new Vector2(0f, -320f)), Tall.At(new Vector2(960f, 34f), new Vector2(590f, 90f)), UiKit.Soft);
            UiKit.Primary(panel, "SIGUIENTE", menu.Next);
        }
    }
}
