using Redes.Controllers;
using Redes.Core;
using UnityEngine;

namespace Redes.Views.Screens
{
    /// <summary>Inicio: creditos o jugar.</summary>
    public class HomeScreen : IMenuScreen
    {
        public bool Opaque => false;

        public void Build(RectTransform panel, MenuController menu)
        {
            UiKit.TextButton(panel, "CRÉDITOS", false, new Vector2(-190f, -90f), new Vector2(340f, 110f), 34, menu.Credits);
            UiKit.TextButton(panel, "JUGAR", true, new Vector2(190f, -90f), new Vector2(340f, 110f), 44, menu.Play);
            var chip = UiKit.Button(panel, Hues.Of(Hues.Saved), new Vector2(400f, 250f), new Vector2(150f, 52f), menu.ChangeColor, "ChangeColor");
            UiKit.Label(chip.transform, "COLOR", 20, Vector2.zero, new Vector2(150f, 40f), Hues.Saved == 1 || Hues.Saved == 2 || Hues.Saved == 4 ? Color.white : Color.black);
        }
    }

    /// <summary>Tres formas de jugar, cada una con su dibujo.</summary>
    public class PlayScreen : IMenuScreen
    {
        public bool Opaque => false;

        public void Build(RectTransform panel, MenuController menu)
        {
            var online = Tile(panel, -310f, "ONLINE", menu.Online);
            for (int i = 0; i < 3; i++) Person(online, new Vector2((i - 1) * 62f, 32f + (i == 1 ? 14f : 0f)), Hues.Of(i));
            var solo = Tile(panel, 0f, "SOLO", menu.Solo);
            Person(solo, new Vector2(0f, 38f), Hues.Of(Hues.Saved));
            var split = Tile(panel, 310f, "PANTALLA DIVIDIDA", menu.Split);
            UiKit.Box(split, UiKit.Ink, new Vector2(0f, 36f), new Vector2(180f, 104f));
            UiKit.Box(split, Color.white, new Vector2(0f, 36f), new Vector2(5f, 104f));
            Person(split, new Vector2(-46f, 36f), Hues.Of(1));
            Person(split, new Vector2(46f, 36f), Hues.Of(2));
        }

        private static Transform Tile(RectTransform panel, float x, string name, System.Action click)
        {
            var button = UiKit.Button(panel, UiKit.Card, new Vector2(x, -90f), new Vector2(290f, 220f), click);
            UiKit.Label(button.transform, name, 25, new Vector2(0f, -76f), new Vector2(284f, 50f));
            return button.transform;
        }

        internal static void Person(Transform parent, Vector2 at, Color color)
        {
            UiKit.Box(parent, color, at + new Vector2(0f, 20f), new Vector2(30f, 26f));
            UiKit.Box(parent, color, at + new Vector2(0f, -12f), new Vector2(42f, 32f));
        }
    }

    public class OnlineScreen : IMenuScreen
    {
        public bool Opaque => false;

        public void Build(RectTransform panel, MenuController menu)
        {
            UiKit.TextButton(panel, "CREAR SALA NUEVA", true, new Vector2(-210f, -90f), new Vector2(390f, 130f), 30, menu.CreateRoom);
            UiKit.TextButton(panel, "UNIRSE A UNA SALA", false, new Vector2(210f, -90f), new Vector2(390f, 130f), 30, menu.BrowseRooms);
            UiKit.Label(panel, "Te vas a presentar como: " + DeviceName.Value, 21, new Vector2(0f, -205f), new Vector2(900f, 34f), UiKit.Soft);
        }
    }

    /// <summary>Como se corta la pantalla para dos: vertical u horizontal, dibujado.</summary>
    public class SplitChoiceScreen : IMenuScreen
    {
        public bool Opaque => false;

        public void Build(RectTransform panel, MenuController menu)
        {
            Option(panel, -200f, "VERTICAL", false, () => menu.Divide(false));
            Option(panel, 200f, "HORIZONTAL", true, () => menu.Divide(true));
        }

        private static void Option(RectTransform panel, float x, string name, bool stacked, System.Action click)
        {
            var button = UiKit.Button(panel, UiKit.Card, new Vector2(x, -90f), new Vector2(340f, 250f), click);
            var screen = UiKit.Box(button.transform, Color.white, new Vector2(0f, 24f), new Vector2(268f, 164f)).transform;
            Vector2 half = stacked ? new Vector2(256f, 74f) : new Vector2(125f, 152f);
            Vector2 step = stacked ? new Vector2(0f, 39f) : new Vector2(65.5f, 0f);
            UiKit.Box(screen, new Color(0.25f, 0.45f, 0.85f), stacked ? step : -step, half);
            UiKit.Box(screen, new Color(0.85f, 0.3f, 0.3f), stacked ? -step : step, half);
            PlayScreen.Person(screen, (stacked ? step : -step) + new Vector2(0f, -2f), Color.white);
            PlayScreen.Person(screen, (stacked ? -step : step) + new Vector2(0f, -2f), Color.white);
            UiKit.Label(button.transform, name, 28, new Vector2(0f, -94f), new Vector2(330f, 40f));
        }
    }
}
