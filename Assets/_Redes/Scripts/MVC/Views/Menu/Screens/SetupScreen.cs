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
        private bool _deck, _top;
        private RectTransform _panel;
        private MenuController _menu;

        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            _panel = panel;
            _menu = menu;
            Mode mode = MatchSetup.Selected;
            if (_deck) { Deck(); return; }
            if (_top) { Top(); return; }
            MatchSetup.SelectedSize = MatchSetup.FitSize(mode, MatchSetup.SelectedSize);
            int size = MatchSetup.SelectedSize, step = MatchSetup.SizeStep(mode);

            UiKit.Label(panel, mode == Mode.Campaign || mode == Mode.Rts ? "NIVEL Y JUGADORES" : "MAPA Y JUGADORES", 34, new Vector2(0f, 262f), new Vector2(900f, 44f));
            bool story = mode == Mode.Rts && MatchSetup.RtsLevel > 0;
            string people = story || mode == Mode.Rts ? (story ? size : size / 2) + " VS " + (story ? size : size / 2)
                : mode == Mode.Solo ? size + " JUGADORES" : MatchSetup.IsCoop(mode) ? size + (size == 1 ? " SOBREVIVIENTE" : " SOBREVIVIENTES") : (size + 1) / 2 + " VS " + size / 2;
            Choice("-", false, new Vector2(-190f, 198f), new Vector2(84f, 64f), 36, () => MatchSetup.SelectedSize = MatchSetup.FitSize(mode, size - step));
            Label(people, 30, new Vector2(0f, 198f), new Vector2(290f, 50f));
            Choice("+", false, new Vector2(190f, 198f), new Vector2(84f, 64f), 36, () => MatchSetup.SelectedSize = MatchSetup.FitSize(mode, size + step));
            Label("Los puestos libres los completan los bots", 17, new Vector2(0f, 148f), new Vector2(700f, 24f), UiKit.Soft);

            if (mode == Mode.Campaign)
            {
                int pages = (MatchSetup.CampaignLevels + 5) / 6;
                if (_levels < 0) _levels = MatchSetup.Level / 6;
                for (int i = 0; i < 6 && _levels * 6 + i < MatchSetup.CampaignLevels; i++)
                {
                    int chosen = _levels * 6 + i;
                    Thumb($"{chosen + 1} · {Modes.Campaign.At(chosen).Name}", (int)Modes.Campaign.Map(chosen), MatchSetup.Level == chosen,
                        new Vector2((i % 3 - 1) * 235f, i < 3 ? 57f : -82f), 190f, () => MatchSetup.Level = chosen);
                }
                Choice("<", false, new Vector2(-430f, -12f), new Vector2(96f, 130f), 40, () => _levels = (_levels + pages - 1) % pages);
                Choice(">", false, new Vector2(430f, -12f), new Vector2(96f, 130f), 40, () => _levels = (_levels + 1) % pages);
                Label($"{_levels + 1}/{pages}", 20, new Vector2(430f, -100f), new Vector2(90f, 30f));
                Label(Help.Goal(mode, MatchSetup.Level), 19, new Vector2(0f, -170f), new Vector2(980f, 26f), UiKit.Soft);
            }
            else if (mode == Mode.Rts)
            {
                for (int i = 0; i <= Modes.Story.Chapters; i++)
                {
                    int chosen = i;
                    string title = i == 0 ? "ESCARAMUZA (clásica)" : i + " · " + Modes.Story.At(i).Name;
                    Choice(title, MatchSetup.RtsLevel == i, new Vector2((i % 3 - 1) * 300f, 90f - i / 3 * 62f), new Vector2(290f, 56f), 17, () => MatchSetup.RtsLevel = chosen);
                }
                Label((Modes.Story.At(MatchSetup.RtsLevel) is { } chapter ? MapDefs.Name(chapter.Map) + " · " : "") + Help.Goal(mode, MatchSetup.RtsLevel), 17, new Vector2(0f, -170f), new Vector2(980f, 26f), UiKit.Soft);
            }
            else if (MatchSetup.IsWar(mode) || mode == Mode.Escort)
                Label(Help.Goal(mode, MatchSetup.Level) + "\n\nEste modo tiene su propio mapa.", 24, new Vector2(0f, -10f), new Vector2(940f, 180f));
            else
            {
                // La primera tarjeta de la primera pagina es "al azar"; despues, los mapas.
                int cards = MapDefs.Choices + 1, pages = (cards + 5) / 6;
                _page = Mathf.Clamp(_page, 0, pages - 1);
                for (int i = 0; i < 6 && _page * 6 + i < cards; i++)
                {
                    var at = new Vector2((i % 3 - 1) * 235f, i < 3 ? 62f : -98f);
                    int index = _page * 6 + i - 1;
                    if (index < 0) { Random(at, 170f); continue; }
                    int map = MapDefs.Choice(index);
                    Thumb(MapDefs.Name(map), map, !MapDefs.Random && MapDefs.Selected == map, at, 170f, () => { MapDefs.Selected = map; MapDefs.Random = false; });
                }
                Choice("<", false, new Vector2(-430f, -12f), new Vector2(96f, 130f), 40, () => _page = (_page + pages - 1) % pages);
                Choice(">", false, new Vector2(430f, -12f), new Vector2(96f, 130f), 40, () => _page = (_page + 1) % pages);
                Label($"{_page + 1}/{pages}", 20, new Vector2(430f, -100f), new Vector2(90f, 30f));
            }

            Choice("RANKING", false, new Vector2(-190f, -255f), new Vector2(180f, 60f), 22, () => _top = true);
            if (MatchSetup.IsZombies(mode)) Choice("MAZO", false, new Vector2(10f, -255f), new Vector2(180f, 60f), 22, () => _deck = true);
            UiKit.TextButton(panel, "EMPEZAR", true, new Vector2(330f, -250f), new Vector2(300f, 70f), 30, menu.StartMatch);
        }

        /// <summary>El ranking publico del modo elegido.</summary>
        private void Top()
        {
            int mode = (int)MatchSetup.Selected;
            Label("MEJORES 20 · " + MatchSetup.Name(MatchSetup.Selected), 30, new Vector2(0f, 258f), new Vector2(900f, 40f));
            var list = Label("Cargando...", 17, new Vector2(0f, 6f), new Vector2(940f, 450f), new Color(0.9f, 0.93f, 1f));
            Choice("LISTO", true, new Vector2(0f, -256f), new Vector2(380f, 56f), 30, () => _top = false);
            _menu.StartCoroutine(Ranking.Top(mode, entries =>
            {
                if (list == null) return;
                if (entries == null) { list.text = "No se pudo leer el ranking. Prueba más tarde."; return; }
                if (entries.Length == 0) { list.text = "Todavía no hay puntajes."; return; }
                var text = new System.Text.StringBuilder();
                for (int i = 0; i < entries.Length; i++)
                {
                    Ranking.Entry e = entries[i];
                    text.Append(i + 1).Append(".   ").Append(e.name).Append("   ·   ").Append(e.kills).Append(" bajas   ·   mejor racha ").Append(e.streak)
                        .Append("   ·   ").Append(e.won == 1 ? "GANÓ" : "-").Append("   ·   ").Append(System.DateTimeOffset.FromUnixTimeSeconds(e.at).ToString("yyyy-MM-dd")).Append('\n');
                }
                list.text = text.ToString();
            }));
        }

        /// <summary>Armar el mazo: hasta ocho cartas; en la partida cada ronda ofrece tres de ellas.</summary>
        private void Deck()
        {
            int deck = Modes.Survivor.SavedDeck, count = 0;
            for (int i = 0; i < Modes.Survivor.Cards; i++) count += (deck >> i) & 1;
            Label("TU MAZO", 34, new Vector2(0f, 255f), new Vector2(600f, 46f));
            string note = count == 0 ? "Mazo vacío: puede salir cualquiera" : count < Modes.Survivor.DeckMin ? $"{count}/{Modes.Survivor.DeckSize} · elige al menos {Modes.Survivor.DeckMin}" : $"{count}/{Modes.Survivor.DeckSize} cartas";
            Label(note, 20, new Vector2(0f, 212f), new Vector2(900f, 28f), UiKit.Soft);
            for (int i = 0; i < Modes.Survivor.Cards; i++)
            {
                int bit = 1 << i;
                bool chosen = (deck & bit) != 0;
                Choice(Modes.Survivor.Name((Modes.Card)i).Replace(": ", "\n"), chosen, new Vector2(i % 2 == 0 ? -240f : 240f, 162f - (i / 2) * 58f), new Vector2(465f, 52f), 15, () =>
                {
                    if (chosen) Modes.Survivor.SavedDeck = deck & ~bit;
                    else if (count < Modes.Survivor.DeckSize) Modes.Survivor.SavedDeck = deck | bit;
                });
            }
            Choice("BORRAR", false, new Vector2(-250f, -252f), new Vector2(260f, 60f), 28, () => Modes.Survivor.SavedDeck = 0);
            Choice("LISTO", true, new Vector2(190f, -252f), new Vector2(380f, 60f), 30, () =>
            {
                // Con menos del minimo no hay mazo que valga: queda vacio (salen todas).
                if (count > 0 && count < Modes.Survivor.DeckMin) Modes.Survivor.SavedDeck = 0;
                _deck = false;
            });
        }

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
