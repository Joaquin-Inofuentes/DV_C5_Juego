using Redes.Modes;
using System;
using Redes.Controllers;
using Redes.Core;
using Redes.Maps;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views.Screens
{
    /// <summary>Mapa (o nivel) y cantidad de jugadores; lo que falte lo completan los bots.</summary>
    public class SetupScreen : IMenuScreen
    {
        private int _page, _levels = -1;
        private bool _top;
        private RectTransform _panel;
        private MenuController _menu;

        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            _panel = panel;
            _menu = menu;
            Mode mode = MatchSetup.Selected;
            if (_top) { Top(); return; }
            MatchSetup.SelectedSize = MatchSetup.FitSize(mode, MatchSetup.SelectedSize);
            int size = MatchSetup.SelectedSize, step = MatchSetup.SizeStep(mode);

            UiKit.Label(panel, mode == Mode.Campaign || mode == Mode.Rts ? "NIVEL Y JUGADORES" : "MAPA Y JUGADORES", 34, Tall.At(new Vector2(0f, 262f), new Vector2(0f, 470f)), new Vector2(600f, 44f));
            bool story = mode == Mode.Rts && MatchSetup.RtsLevel > 0;
            string people = story || mode == Mode.Rts ? (story ? size : size / 2) + " VS " + (story ? size : size / 2)
                : mode == Mode.Solo ? size + " JUGADORES" : MatchSetup.IsCoop(mode) ? size + (size == 1 ? " SOBREVIVIENTE" : " SOBREVIVIENTES") : (size + 1) / 2 + " VS " + size / 2;
            Choice("-", false, Tall.At(new Vector2(-190f, 198f), new Vector2(-210f, 398f)), new Vector2(84f, 64f), 36, () => MatchSetup.SelectedSize = MatchSetup.FitSize(mode, size - step));
            Label(people, 30, Tall.At(new Vector2(0f, 198f), new Vector2(0f, 398f)), new Vector2(290f, 50f));
            Choice("+", false, Tall.At(new Vector2(190f, 198f), new Vector2(210f, 398f)), new Vector2(84f, 64f), 36, () => MatchSetup.SelectedSize = MatchSetup.FitSize(mode, size + step));
            Label("Los puestos libres los completan los bots", 17, Tall.At(new Vector2(0f, 153f), new Vector2(0f, 345f)), new Vector2(600f, 24f), UiKit.Soft);

            if (mode == Mode.Campaign)
            {
                int pages = (MatchSetup.CampaignLevels + 5) / 6;
                if (_levels < 0) _levels = MatchSetup.Level / 6;
                for (int i = 0; i < 6 && _levels * 6 + i < MatchSetup.CampaignLevels; i++)
                {
                    int chosen = _levels * 6 + i;
                    Thumb($"{chosen + 1} · {Modes.Campaign.At(chosen).Name}", (int)Modes.Campaign.Map(chosen), MatchSetup.Level == chosen,
                        Tall.At(new Vector2((i % 3 - 1) * 235f, i < 3 ? 57f : -82f), Cell(i)), Tall.Now ? 220f : 190f, () => MatchSetup.Level = chosen);
                }
                Choice("<", false, Tall.At(new Vector2(-430f, -12f), new Vector2(-180f, -325f)), Tall.At(new Vector2(96f, 130f), new Vector2(140f, 64f)), 40, () => _levels = (_levels + pages - 1) % pages);
                Choice(">", false, Tall.At(new Vector2(430f, -12f), new Vector2(180f, -325f)), Tall.At(new Vector2(96f, 130f), new Vector2(140f, 64f)), 40, () => _levels = (_levels + 1) % pages);
                Label($"{_levels + 1}/{pages}", 20, Tall.At(new Vector2(430f, -100f), new Vector2(0f, -325f)), new Vector2(90f, 30f));
                Label(Help.Goal(mode, MatchSetup.Level), 19, Tall.At(new Vector2(0f, -170f), new Vector2(0f, -387f)), Tall.At(new Vector2(980f, 26f), new Vector2(590f, 50f)), UiKit.Soft);
            }
            else if (mode == Mode.Rts)
            {
                for (int i = 0; i <= Modes.Story.Chapters; i++)
                {
                    int chosen = i;
                    string title = i == 0 ? "ESCARAMUZA (clásica)" : i + " · " + Modes.Story.At(i).Name;
                    Choice(title, MatchSetup.RtsLevel == i, Tall.At(new Vector2((i % 3 - 1) * 300f, 90f - i / 3 * 62f), new Vector2(i % 2 == 0 ? -152f : 152f, 270f - i / 2 * 70f)), new Vector2(290f, 56f), 17, () => MatchSetup.RtsLevel = chosen);
                }
                Label((Modes.Story.At(MatchSetup.RtsLevel) is { } chapter ? MapDefs.Name(chapter.Map) + " · " : "") + Help.Goal(mode, MatchSetup.RtsLevel), 17, Tall.At(new Vector2(0f, -170f), new Vector2(0f, -387f)), Tall.At(new Vector2(980f, 26f), new Vector2(590f, 60f)), UiKit.Soft);
            }
            else if (MatchSetup.IsWar(mode) || mode == Mode.Escort)
                Label(Help.Goal(mode, MatchSetup.Level) + "\n\nEste modo tiene su propio mapa.", 24, new Vector2(0f, -10f), Tall.At(new Vector2(940f, 180f), new Vector2(580f, 320f)));
            else
            {
                // La primera tarjeta de la primera pagina es "al azar"; despues, los mapas.
                int cards = MapDefs.Choices + 1, pages = (cards + 5) / 6;
                _page = Mathf.Clamp(_page, 0, pages - 1);
                for (int i = 0; i < 6 && _page * 6 + i < cards; i++)
                {
                    var at = Tall.At(new Vector2((i % 3 - 1) * 235f, i < 3 ? 62f : -98f), Cell(i));
                    int index = _page * 6 + i - 1;
                    float card = Tall.Now ? 220f : 170f;
                    if (index < 0) { Random(at, card); continue; }
                    int map = MapDefs.Choice(index);
                    Thumb(MapDefs.Name(map), map, !MapDefs.Random && MapDefs.Selected == map, at, card, () => { MapDefs.Selected = map; MapDefs.Random = false; });
                }
                Choice("<", false, Tall.At(new Vector2(-430f, -12f), new Vector2(-180f, -325f)), Tall.At(new Vector2(96f, 130f), new Vector2(140f, 64f)), 40, () => _page = (_page + pages - 1) % pages);
                Choice(">", false, Tall.At(new Vector2(430f, -12f), new Vector2(180f, -325f)), Tall.At(new Vector2(96f, 130f), new Vector2(140f, 64f)), 40, () => _page = (_page + 1) % pages);
                Label($"{_page + 1}/{pages}", 20, Tall.At(new Vector2(430f, -100f), new Vector2(0f, -325f)), new Vector2(90f, 30f));
            }

            Choice("RANKING", false, Tall.At(new Vector2(-190f, -255f), new Vector2(-100f, -428f)), new Vector2(180f, 56f), 22, () => _top = true);
            UiKit.Primary(panel, "EMPEZAR", menu.StartMatch);
        }

        /// <summary>El ranking publico del modo elegido.</summary>
        private void Top()
        {
            int mode = (int)MatchSetup.Selected;
            Label("MEJORES 20 · " + MatchSetup.Name(MatchSetup.Selected), 30, Tall.At(new Vector2(0f, 258f), new Vector2(0f, 470f)), new Vector2(600f, 40f));
            var list = Label("Cargando...", 17, new Vector2(0f, 6f), Tall.At(new Vector2(940f, 450f), new Vector2(590f, 800f)), new Color(0.9f, 0.93f, 1f));
            Choice("LISTO", true, Tall.At(new Vector2(0f, -256f), new Vector2(110f, -505f)), new Vector2(380f, 56f), 30, () => _top = false);
            RankingController.Top(mode, entries =>
            {
                if (list == null) return;
                if (entries == null) { list.text = "No se pudo leer el ranking. Prueba más tarde."; return; }
                if (entries.Length == 0) { list.text = "Todavía no hay puntajes."; return; }
                var text = new System.Text.StringBuilder();
                for (int i = 0; i < entries.Length; i++)
                {
                    var e = entries[i];
                    text.Append(i + 1).Append(".   ").Append(e.Name).Append("   ·   ").Append(e.Kills).Append(" bajas   ·   mejor racha ").Append(e.Streak)
                        .Append("   ·   ").Append(e.Won ? "GANÓ" : "-").Append(e.At.Year > 2000 ? "   ·   " + e.At.ToString("yyyy-MM-dd") : "").Append('\n');
                }
                list.text = text.ToString();
            });
        }

        private static Vector2 Cell(int i) => new Vector2(i % 2 == 0 ? -130f : 130f, 225f - i / 2 * 196f);

        private Text Label(string value, int size, Vector2 position, Vector2 area, Color? color = null) => UiKit.Label(_panel, value, size, position, area, color);

        private void Choice(string text, bool chosen, Vector2 position, Vector2 size, int fontSize, Action onClick) =>
            UiKit.TextButton(_panel, text, chosen, position, size, fontSize, () => { onClick(); _menu.Render(); });

        private void Random(Vector2 position, float width)
        {
            float picture = (width - 12f) * 3f / 4f;
            var card = UiKit.Button(_panel, MapDefs.Random ? UiKit.Accent : UiKit.Card, position, new Vector2(width, picture + 34f), () => { MapDefs.Random = true; _menu.Render(); }, "RandomMap");
            UiKit.Box(card.transform, UiKit.Ink, new Vector2(0f, 11f), new Vector2(width - 12f, picture));
            UiKit.Label(card.transform, "?", 74, new Vector2(0f, 11f), new Vector2(width, picture), UiKit.Soft);
            UiKit.Label(card.transform, "ALEATORIO", 17, new Vector2(0f, -picture / 2f - 4f), new Vector2(width, 26f));
        }

        private void Thumb(string name, int map, bool chosen, Vector2 position, float width, Action onClick)
        {
            float picture = (width - 12f) * 3f / 4f;
            var card = UiKit.Button(_panel, chosen ? UiKit.Accent : UiKit.Card, position, new Vector2(width, picture + 34f), () => { onClick(); _menu.Render(); });
            var image = new GameObject("Thumb", typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(card.transform, false);
            image.raycastTarget = false;
            image.texture = Resources.Load<Texture2D>("Thumbs/map" + map);
            image.rectTransform.sizeDelta = new Vector2(width - 12f, picture);
            image.rectTransform.anchoredPosition = new Vector2(0f, 11f);
            TextFit.OneLine(UiKit.Label(card.transform, name, 17, new Vector2(0f, -picture / 2f - 4f), new Vector2(width, 26f)), name, 17);
        }
    }
}
