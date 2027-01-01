using Redes.Controllers;
using Redes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views.Screens
{
    /// <summary>Inicio: creditos o jugar.</summary>
    public class HomeScreen : IMenuScreen
    {
        public bool Opaque => false;

        public void Build(RectTransform panel, MenuController menu)
        {
            // Arriba, el nombre: tocarlo lo edita y el boton de al lado sortea otro.
            var name = UiKit.Button(panel, UiKit.Card, Tall.At(new Vector2(-95f, 52f), new Vector2(0f, 180f)), new Vector2(470f, 72f), menu.EditName, "Name");
            UiKit.Label(name.transform, Core.PlayerName.Current, 34, new Vector2(0f, 9f), new Vector2(450f, 42f));
            UiKit.Label(name.transform, "toca para cambiar tu nombre", 15, new Vector2(0f, -22f), new Vector2(450f, 20f), UiKit.Soft);
            UiKit.TextButton(panel, "AL AZAR", false, Tall.At(new Vector2(255f, 52f), new Vector2(0f, 80f)), new Vector2(200f, 72f), 26, menu.RandomName);
            Raise(UiKit.TextButton(panel, "★  CRÉDITOS", false, Tall.At(new Vector2(190f, -90f), new Vector2(0f, -230f)), Tall.At(new Vector2(340f, 110f), new Vector2(470f, 100f)), 34, menu.Credits));
            Raise(UiKit.TextButton(panel, "▶  JUGAR", true, Tall.At(new Vector2(-190f, -90f), new Vector2(0f, -70f)), Tall.At(new Vector2(340f, 110f), new Vector2(470f, 150f)), 46, menu.Play));
            Button mute = null;
            mute = UiKit.TextButton(panel, Sound.Label, false, Tall.At(new Vector2(240f, 250f), new Vector2(215f, 445f)), new Vector2(150f, 52f), 20,
                () => { Sound.Toggle(); mute.GetComponentInChildren<Text>().text = Sound.Label; });
            Raise(mute);
            var chip = UiKit.Button(panel, Hues.Of(Hues.Saved), Tall.At(new Vector2(400f, 250f), new Vector2(215f, 510f)), new Vector2(150f, 52f), menu.ChangeColor, "ChangeColor");
            UiKit.Label(chip.transform, "COLOR", 20, Vector2.zero, new Vector2(150f, 40f), Hues.Saved == 1 || Hues.Saved == 2 || Hues.Saved == 4 ? Color.white : Color.black);
        }


        /// <summary>Relieve: sombra debajo, brillo arriba y borde oscuro abajo.</summary>
        private static void Raise(Button button)
        {
            var size = ((RectTransform)button.transform).sizeDelta;
            button.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -9f);
            var outline = button.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.25f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            UiKit.Box(button.transform, new Color(1f, 1f, 1f, 0.09f), new Vector2(0f, size.y * 0.3f), new Vector2(size.x - 14f, size.y * 0.28f), "Shine").raycastTarget = false;
            UiKit.Box(button.transform, new Color(0f, 0f, 0f, 0.28f), new Vector2(0f, -size.y * 0.5f + 5f), new Vector2(size.x, 10f), "Edge").raycastTarget = false;
        }
    }

    /// <summary>Tres formas de jugar, cada una con su dibujo.</summary>
    public class PlayScreen : IMenuScreen
    {
        public bool Opaque => false;

        public void Build(RectTransform panel, MenuController menu)
        {
            // Dividir la pantalla solo tiene sentido en un equipo tactil, con los dos jugadores enfrentados.
            bool mobile = Photon.TouchSticks.Active;
            float step = mobile ? 310f : 340f, left = mobile ? -310f : -170f;
            var online = Tile(panel, Tall.At(new Vector2(left, -90f), new Vector2(0f, 130f)), "EN LÍNEA", menu.Online);
            for (int i = 0; i < 3; i++) Person(online, new Vector2((i - 1) * 62f, 32f + (i == 1 ? 14f : 0f)), Hues.Of(i));
            var solo = Tile(panel, Tall.At(new Vector2(left + step, -90f), new Vector2(0f, -110f)), "SOLO", menu.Solo);
            Person(solo, new Vector2(0f, 38f), Hues.Of(Hues.Saved));
            if (!mobile) return;
            var split = Tile(panel, Tall.At(new Vector2(left + step * 2f, -90f), new Vector2(0f, -350f)), "PANTALLA DIVIDIDA", menu.Split);
            UiKit.Box(split, UiKit.Ink, new Vector2(0f, 36f), new Vector2(180f, 104f));
            UiKit.Box(split, Color.white, new Vector2(0f, 36f), new Vector2(5f, 104f));
            Person(split, new Vector2(-46f, 36f), Hues.Of(1));
            Person(split, new Vector2(46f, 36f), Hues.Of(2));
        }

        private static Transform Tile(RectTransform panel, Vector2 at, string name, System.Action click)
        {
            var button = UiKit.Button(panel, UiKit.Card, at, new Vector2(290f, 220f), click);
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
            UiKit.TextButton(panel, "CREAR SALA NUEVA", true, Tall.At(new Vector2(-210f, -90f), new Vector2(0f, 40f)), Tall.At(new Vector2(390f, 130f), new Vector2(470f, 130f)), 30, menu.CreateRoom);
            UiKit.TextButton(panel, "UNIRSE A UNA SALA", false, Tall.At(new Vector2(210f, -90f), new Vector2(0f, -120f)), Tall.At(new Vector2(390f, 130f), new Vector2(470f, 130f)), 30, menu.BrowseRooms);
            UiKit.TextButton(panel, "Recibir invitaciones: " + (SocialController.AllowInvites ? "SÍ" : "NO"), false, Tall.At(new Vector2(0f, -200f), new Vector2(0f, -260f)), new Vector2(420f, 56f), 22,
                () => { SocialController.AllowInvites = !SocialController.AllowInvites; menu.Render(); });
        }
    }
}
