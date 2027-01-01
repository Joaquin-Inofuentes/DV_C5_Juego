using Redes.Controllers;
using Redes.Core;
using UnityEngine;

namespace Redes.Views.Screens
{
    /// <summary>Solo las salas abiertas: color, nombre, desde que hora existen y cuantos hay.</summary>
    public class RoomsScreen : IMenuScreen
    {
        private const int PerPage = 4;
        private int _page;

        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            UiKit.Label(panel, "SALAS", 40, Tall.At(new Vector2(0f, 250f), new Vector2(0f, 470f)), new Vector2(600f, 54f));
            var rooms = menu.Rooms;
            string status = rooms.Count == 0 ? (string.IsNullOrEmpty(menu.Status) ? "No hay salas todavía." : menu.Status) : "Toca una sala para entrar.";
            UiKit.Label(panel, status, 21, Tall.At(new Vector2(0f, 208f), new Vector2(0f, 420f)), Tall.At(new Vector2(940f, 32f), new Vector2(590f, 32f)), UiKit.Soft);
            int pages = Mathf.Max(1, (rooms.Count + PerPage - 1) / PerPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            for (int i = 0; i < PerPage && _page * PerPage + i < rooms.Count; i++)
            {
                RoomInfo room = rooms[_page * PerPage + i];
                Color color = Hues.Of(room.Color);
                float wide = Tall.Now ? 590f : 780f;
                var card = UiKit.Button(panel, Color.Lerp(color, UiKit.Ink, 0.62f), new Vector2(0f, (Tall.Now ? 300f : 140f) - i * (Tall.Now ? 110f : 92f)), new Vector2(wide, 82f),
                    () => { if (!room.Full) menu.Join(room); }, "RoomButton");
                UiKit.Box(card.transform, color, new Vector2(14f - wide / 2f, 0f), new Vector2(28f, 82f));
                UiKit.Label(card.transform, room.Title, 28, new Vector2(10f, 15f), new Vector2(wide - 60f, 36f));
                string state = room.Full ? "LLENA" : room.Configuring ? "configurando..." : "en juego";
                UiKit.Label(card.transform, $"desde las {room.Created:HH:mm}   ·   {room.Players}/{room.Max}   ·   {state}", Tall.Now ? 17 : 19, new Vector2(10f, -20f), new Vector2(wide - 40f, 28f), UiKit.Soft);
            }
            if (pages > 1)
            {
                UiKit.TextButton(panel, "<", false, Tall.At(new Vector2(-445f, 0f), new Vector2(-100f, -220f)), Tall.At(new Vector2(70f, 120f), new Vector2(150f, 80f)), 34, () => { _page = (_page + pages - 1) % pages; menu.Render(); });
                UiKit.TextButton(panel, ">", false, Tall.At(new Vector2(445f, 0f), new Vector2(100f, -220f)), Tall.At(new Vector2(70f, 120f), new Vector2(150f, 80f)), 34, () => { _page = (_page + 1) % pages; menu.Render(); });
            }
        }
    }
}
