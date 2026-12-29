using System;
using Redes.Core;
using Redes.Maps;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Preparar la partida: modo, cantidad de jugadores, aliados IA y nivel (con su miniatura).</summary>
    public class MapSelectView : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.06f, 0.08f, 0.13f, 1f);
        private static readonly Color Card = new Color(0.2f, 0.25f, 0.36f, 1f);
        private static readonly Color Accent = new Color(0.95f, 0.5f, 0.12f, 1f);
        private static MapSelectView _open;

        private RectTransform _panel;
        private Action<int> _picked;
        private Font _font;
        private float _since;

        public static void Show(Action<int> picked)
        {
            if (_open != null) return;
            _open = new GameObject("[Setup]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).AddComponent<MapSelectView>();
            _open.Build(picked);
        }

        /// <summary>Atras: cierra la seleccion si esta abierta.</summary>
        public static bool CloseOpen()
        {
            if (_open == null) return false;
            _open.Close();
            return true;
        }

        private void Build(Action<int> picked)
        {
            _picked = picked;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var back = Box(transform, "Shade", Ink);
            back.rectTransform.anchorMin = Vector2.zero;
            back.rectTransform.anchorMax = Vector2.one;
            back.rectTransform.offsetMin = back.rectTransform.offsetMax = Vector2.zero;
            _panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            _panel.SetParent(transform, false);
            _panel.sizeDelta = new Vector2(1000f, 580f);
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _since = Time.unscaledTime;
            _panel.localScale = Vector3.one * 0.94f;
            Fill();
        }

        /// <summary>Se redibuja entero en cada eleccion: asi lo marcado y lo disponible siempre coinciden.</summary>
        private void Fill()
        {
            foreach (Transform child in _panel) Destroy(child.gameObject);
            Mode mode = MatchSetup.Selected;
            if (_deck) { Deck(); return; }
            if (_top) { Top(); return; }
            MatchSetup.SelectedSize = Mathf.Clamp(MatchSetup.SelectedSize, MatchSetup.MinSize(mode), MatchSetup.MaxSize(mode));
            int size = MatchSetup.SelectedSize;

            for (int i = 0; i < 9; i++)
            {
                Mode option = (Mode)i;
                Choice(MatchSetup.Name(option), mode == option, new Vector2(-340f + (i % 5) * 170f, i < 5 ? 263f : 198f), new Vector2(164f, 62f), 15,
                    () => MatchSetup.Selected = option);
            }

            Choice("-", false, new Vector2(-420f, 128f), new Vector2(84f, 64f), 36, () => MatchSetup.SelectedSize--);
            bool story = mode == Mode.Rts && MatchSetup.RtsLevel > 0;
            string people = story ? size + " VS " + Modes.Story.At(MatchSetup.RtsLevel).Rivals + " + ARMY" : mode == Mode.Solo ? size + " PLAYERS" : MatchSetup.IsCoop(mode) ? size + (size == 1 ? " SURVIVOR" : " SURVIVORS") : (size + 1) / 2 + " VS " + size / 2;
            Label(_panel, people, 28, Color.white, new Vector2(-267f, 128f), new Vector2(230f, 50f));
            Choice("+", false, new Vector2(-115f, 128f), new Vector2(84f, 64f), 36, () => MatchSetup.SelectedSize++);
            string who = mode == Mode.Solo ? "AI RIVALS" : MatchSetup.IsCoop(mode) || story ? "AI ALLIES" : "AI ALLIES & RIVALS";
            Choice(who + (MatchSetup.SelectedBots ? ": ON" : ": OFF"), MatchSetup.SelectedBots, new Vector2(225f, 128f), new Vector2(470f, 64f), 22,
                () => MatchSetup.SelectedBots = !MatchSetup.SelectedBots);

            if (mode == Mode.Campaign)
            {
                int pages = (MatchSetup.CampaignLevels + 5) / 6;
                if (_levels < 0) _levels = MatchSetup.Level / 6;
                for (int i = 0; i < 6 && _levels * 6 + i < MatchSetup.CampaignLevels; i++)
                {
                    int chosen = _levels * 6 + i;
                    Thumb($"{chosen + 1} · {Modes.Campaign.At(chosen).Name}", (int)Modes.Campaign.Map(chosen), MatchSetup.Level == chosen,
                        new Vector2((i % 3 - 1) * 235f, i < 3 ? 27f : -112f), 190f, () => MatchSetup.Level = chosen);
                }
                Choice("<", false, new Vector2(-430f, -42f), new Vector2(96f, 130f), 40, () => _levels = (_levels + pages - 1) % pages);
                Choice(">", false, new Vector2(430f, -42f), new Vector2(96f, 130f), 40, () => _levels = (_levels + 1) % pages);
                Label(_panel, $"{_levels + 1}/{pages}", 20, Color.white, new Vector2(430f, -130f), new Vector2(90f, 30f));
            }
            else if (mode == Mode.Rts)
            {
                for (int i = 0; i <= Modes.Story.Chapters; i++)
                {
                    int chosen = i;
                    string title = i == 0 ? "SKIRMISH (classic)" : i + " · " + Modes.Story.At(i).Name;
                    Choice(title, MatchSetup.RtsLevel == i, new Vector2((i % 3 - 1) * 300f, 58f - i / 3 * 62f), new Vector2(290f, 56f), 17, () => MatchSetup.RtsLevel = chosen);
                }
                Label(_panel, (Modes.Story.At(MatchSetup.RtsLevel) is { } chapter ? MapDefs.Name(chapter.Map) + " · " + chapter.Rivals + " ENEMY SOLDIERS · " : "") + Help.Goal(mode, MatchSetup.RtsLevel), 17, new Color(1f, 0.82f, 0.5f), new Vector2(0f, -197f), new Vector2(980f, 26f));
            }
            else if (MatchSetup.IsWar(mode))
                Label(_panel, "Two lanes, creep waves and towers.\nBreak a tower to open the enemy base, then destroy it.\nYour team levels up with every kill.", 24, Color.white, new Vector2(0f, -40f), new Vector2(960f, 140f));
            else if (mode == Mode.Escort)
                Label(_panel, "Blue keeps next to the limo so it advances through the fields.\nRed stops it: destroy it or hold until time runs out.", 24, Color.white, new Vector2(0f, -40f), new Vector2(960f, 120f));
            else
            {
                int pages = (MapDefs.Choices + 5) / 6;
                _page = Mathf.Clamp(_page, 0, pages - 1);
                for (int i = 0; i < 6 && _page * 6 + i < MapDefs.Choices; i++)
                {
                    int map = MapDefs.Choice(_page * 6 + i);
                    Thumb(MapDefs.Name(map), map, MapDefs.Selected == map, new Vector2((i % 3 - 1) * 235f, i < 3 ? 27f : -112f), 190f, () => MapDefs.Selected = map);
                }
                Pager(pages);
            }

            if (mode != Mode.Escort && !MatchSetup.IsWar(mode))
                Label(_panel, Help.Goal(mode, MatchSetup.Level), 19, new Color(1f, 0.82f, 0.5f), new Vector2(0f, -197f), new Vector2(980f, 26f));
            bool touch = Redes.Photon.TouchSticks.Active;
            Choice("TOP", false, new Vector2(-450f, touch ? -252f : -241f), new Vector2(110f, touch ? 64f : 50f), 24, () => _top = true);
            if (MatchSetup.IsZombies(mode)) Choice("DECK", false, new Vector2(450f, touch ? -252f : -241f), new Vector2(110f, touch ? 64f : 50f), 24, () => _deck = true);
            string keys = "1 player: " + Help.Controls(false, false) + "\nSplit screen: " + Help.Controls(false, true);
            if (!touch) Label(_panel, keys, 15, new Color(0.75f, 0.8f, 0.9f), new Vector2(0f, -283f), new Vector2(990f, 30f));

            Choice("BACK", false, new Vector2(-250f, touch ? -252f : -241f), new Vector2(260f, touch ? 64f : 50f), 28, Close);
            Choice(_picked != null ? "START" : "OK", true, new Vector2(190f, touch ? -252f : -241f), new Vector2(380f, touch ? 64f : 50f), 30, () =>
            {
                var picked = _picked;
                Close();
                picked?.Invoke(MapDefs.Selected);
            });
        }

        private int _page, _levels = -1;
        private bool _deck, _top;

        /// <summary>El ranking publico del modo elegido.</summary>
        private void Top()
        {
            int mode = (int)MatchSetup.Selected;
            Label(_panel, "TOP 20 · " + MatchSetup.Name(MatchSetup.Selected), 30, Color.white, new Vector2(0f, 258f), new Vector2(900f, 40f));
            var list = Label(_panel, "Loading...", 17, new Color(0.9f, 0.93f, 1f), new Vector2(0f, 6f), new Vector2(940f, 450f));
            Choice("DONE", true, new Vector2(0f, -256f), new Vector2(380f, 56f), 30, () => _top = false);
            StartCoroutine(Ranking.Top(mode, entries =>
            {
                if (list == null) return;
                if (entries == null) { list.text = "Could not reach the ranking. Try again later."; return; }
                if (entries.Length == 0) { list.text = "No scores yet. Be the first!"; return; }
                var text = new System.Text.StringBuilder();
                for (int i = 0; i < entries.Length; i++)
                {
                    Ranking.Entry e = entries[i];
                    text.Append(i + 1).Append(".   ").Append(e.name).Append("   ·   ").Append(e.kills).Append(" kills   ·   best streak ").Append(e.streak)
                        .Append("   ·   ").Append(e.won == 1 ? "WON" : "-").Append("   ·   ").Append(System.DateTimeOffset.FromUnixTimeSeconds(e.at).ToString("yyyy-MM-dd")).Append('\n');
                }
                list.text = text.ToString();
            }));
        }

        /// <summary>Armar el mazo: hasta ocho cartas; en la partida cada ronda ofrece tres de ellas.</summary>
        private void Deck()
        {
            int deck = Modes.Survivor.SavedDeck, count = 0;
            for (int i = 0; i < Modes.Survivor.Cards; i++) count += (deck >> i) & 1;
            Label(_panel, "YOUR DECK", 34, Color.white, new Vector2(0f, 255f), new Vector2(600f, 46f));
            string note = count == 0 ? "Empty deck: any card can show up" : count < Modes.Survivor.DeckMin ? $"{count}/{Modes.Survivor.DeckSize} · pick at least {Modes.Survivor.DeckMin}" : $"{count}/{Modes.Survivor.DeckSize} cards";
            Label(_panel, note, 20, new Color(1f, 0.82f, 0.5f), new Vector2(0f, 212f), new Vector2(900f, 28f));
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
            Choice("CLEAR", false, new Vector2(-250f, -252f), new Vector2(260f, 60f), 28, () => Modes.Survivor.SavedDeck = 0);
            Choice("DONE", true, new Vector2(190f, -252f), new Vector2(380f, 60f), 30, () =>
            {
                // Con menos del minimo no hay mazo que valga: queda vacio (salen todas).
                if (count > 0 && count < Modes.Survivor.DeckMin) Modes.Survivor.SavedDeck = 0;
                _deck = false;
            });
        }

        private void Pager(int pages)
        {
            Choice("<", false, new Vector2(-430f, -42f), new Vector2(96f, 130f), 40, () => _page = (_page + pages - 1) % pages);
            Choice(">", false, new Vector2(430f, -42f), new Vector2(96f, 130f), 40, () => _page = (_page + 1) % pages);
            Label(_panel, $"{_page + 1}/{pages}", 20, Color.white, new Vector2(430f, -130f), new Vector2(90f, 30f));
        }

        private void Choice(string text, bool chosen, Vector2 position, Vector2 size, int fontSize, Action onClick)
        {
            var button = Button(_panel, text, chosen ? Accent : Card, position, size);
            Label(button.transform, text, fontSize, Color.white, Vector2.zero, size);
            button.onClick.AddListener(() =>
            {
                onClick();
                if (this != null && _open == this) Fill();
            });
        }

        private void Thumb(string name, int map, bool chosen, Vector2 position, float width, Action onClick)
        {
            float picture = (width - 12f) * 9f / 16f;
            var card = Button(_panel, name, chosen ? Accent : Card, position, new Vector2(width, picture + 34f));
            var image = new GameObject("Thumb", typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(card.transform, false);
            image.raycastTarget = false;
            image.texture = MapCatalog.Is(map) ? MapCatalog.Picture(map) : Resources.Load<Texture2D>("Thumbs/map" + map);
            image.rectTransform.sizeDelta = new Vector2(width - 12f, picture);
            image.rectTransform.anchoredPosition = new Vector2(0f, 11f);
            TextFit.OneLine(Label(card.transform, name, 17, Color.white, new Vector2(0f, -picture / 2f - 4f), new Vector2(width, 26f)), name, 17);
            card.onClick.AddListener(() =>
            {
                onClick();
                Fill();
            });
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - _since) / 0.16f);
            if (_panel.localScale.x < 1f) _panel.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, t);
        }

        private void Close()
        {
            _open = null;
            Destroy(gameObject);
        }

        private static Image Box(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.color = color;
            image.rectTransform.SetParent(parent, false);
            return image;
        }

        private static Button Button(Transform parent, string name, Color color, Vector2 position, Vector2 size)
        {
            var image = Box(parent, name, color);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private Text Label(Transform parent, string value, int size, Color color, Vector2 position, Vector2 area)
        {
            var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = _font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.sizeDelta = area;
            text.rectTransform.anchoredPosition = position;
            return text;
        }
    }
}
