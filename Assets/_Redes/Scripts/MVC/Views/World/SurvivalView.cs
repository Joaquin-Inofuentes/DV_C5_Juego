using System.Text;
using Redes.Core;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>
    /// Lo que solo ven los supervivientes: su equipo, las cartas, el orden del codigo, el aviso de que lo agarraron,
    /// la ceguera y la oscuridad. Tambien pone el texto de los botones tactiles.
    /// </summary>
    public class SurvivalView : MonoBehaviour
    {
        private MatchNetworkController _match;
        private Text _gear, _center, _code;
        private Image _blind;
        private RawImage _dark;
        private float _next;
        private readonly int[] _three = new int[3];
        private readonly StringBuilder _text = new StringBuilder(), _labels = new StringBuilder();
        private static Texture2D _hole;
        private static readonly string[] ColorNames = { "<color=#4a80ff>AZUL</color>", "<color=#ff4a3a>ROJO</color>", "<color=#40e060>VERDE</color>", "<color=#ffd030>AMARILLO</color>" };

        public void Bind(MatchNetworkController match)
        {
            _match = match;
            var canvas = new GameObject("Survival HUD", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            _dark = new GameObject("Dark", typeof(RawImage)).GetComponent<RawImage>();
            _dark.transform.SetParent(canvas.transform, false);
            _dark.texture = Hole();
            _dark.raycastTarget = false;
            _dark.enabled = false;

            _blind = new GameObject("Blind", typeof(Image)).GetComponent<Image>();
            _blind.transform.SetParent(canvas.transform, false);
            _blind.rectTransform.anchorMin = Vector2.zero;
            _blind.rectTransform.anchorMax = Vector2.one;
            _blind.rectTransform.offsetMin = _blind.rectTransform.offsetMax = Vector2.zero;
            _blind.color = new Color(0.45f, 0.55f, 0.15f, 0.82f);
            _blind.raycastTarget = false;
            _blind.enabled = false;

            _gear = Label(canvas.transform, 22, new Vector2(0f, 1f), new Vector2(14f, -100f), new Vector2(520f, 110f), TextAnchor.UpperLeft);
            _code = Label(canvas.transform, 28, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(760f, 80f), TextAnchor.UpperCenter);
            _center = Label(canvas.transform, 26, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(1000f, 170f), TextAnchor.MiddleCenter);
        }

        private static Text Label(Transform parent, int size, Vector2 anchor, Vector2 position, Vector2 area, TextAnchor align)
        {
            var text = new GameObject("Text", typeof(Text), typeof(Outline)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = align;
            text.raycastTarget = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = area;
            return text;
        }

        /// <summary>Negro con un agujero suave en el centro.</summary>
        private static Texture2D Hole()
        {
            if (_hole != null) return _hole;
            const int n = 128;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f, y - n / 2f).magnitude / (n / 2f);
                    pixels[y * n + x] = new Color32(0, 0, 4, (byte)(Mathf.Clamp01((d - 0.14f) / 0.2f) * 238f));
                }
            _hole = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _hole.SetPixels32(pixels);
            _hole.Apply();
            return _hole;
        }

        private void LateUpdate()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            NetworkPlayer me = PlayerRegistry.Local;
            bool playing = _match.Phase == MatchPhase.Playing && me != null && me.Object != null && me.Object.IsValid;

            bool dark = playing && _match.Rule == (int)Rule.Fog && !SplitScreen.Split && Camera.main != null;
            _dark.enabled = dark;
            if (dark)
            {
                var rect = _dark.rectTransform;
                rect.anchorMin = rect.anchorMax = Camera.main.WorldToViewportPoint(me.transform.position + Vector3.up);
                float side = Mathf.Max(((RectTransform)rect.parent).rect.width, ((RectTransform)rect.parent).rect.height) * 2.6f;
                rect.sizeDelta = new Vector2(side, side);
                rect.anchoredPosition = Vector2.zero;
            }
            _blind.enabled = playing && !SplitScreen.Split && me.Blinded;

            bool touch = TouchSticks.Active;
            _gear.rectTransform.anchoredPosition = new Vector2(14f, touch ? -175f : -100f);
            _gear.fontSize = touch ? 30 : 22;
            _center.rectTransform.anchoredPosition = new Vector2(0f, touch ? 140f : -150f);
            _center.fontSize = touch ? 32 : 26;
            Bites(playing);
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.15f;
            if (!playing)
            {
                _gear.text = _center.text = _code.text = "";
                return;
            }
            if (me.Infected > 0)
            {
                bool ready = me.AbilityTimer.ExpiredOrNotRunning(me.Runner);
                _gear.text = "<color=#ff7060>INFECTADO: " + Enemies.All[me.Infected].Name + "</color>\n" + (ready ? Versus.Ability(me.Infected) + " LISTO" : Versus.Ability(me.Infected) + "...");
                _center.text = me.Health.IsAlive ? "" : "Volverás como otro infectado";
                _code.text = TouchSticks.Active ? "Stick derecho: " + Versus.Ability(me.Infected) : "Clic: " + Versus.Ability(me.Infected) + "  ·  las garras son automáticas";
                TouchSticks.Labels("");
                return;
            }
            bool picking = me.PickedRound < _match.CardRound;
            Gear(me);
            Center(me, picking);
            Code();
            Buttons(me, picking);
        }

        private readonly bool[] _bitten = new bool[2];
        private readonly int[] _escape = new int[2];

        /// <summary>La pantalla del mordisco, para cada persona de este equipo que tenga un perro encima.</summary>
        private void Bites(bool playing)
        {
            var seen = new bool[2];
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; playing && i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || p.Object == null || p.IsBot || !p.Object.HasInputAuthority || p.HeldBy <= 0 || !p.Health.IsAlive) continue;
                int holder = p.HeldBy - 1;
                if (holder >= Modes.Zombies.Slots || Modes.Enemies.All[_match.ZombieKinds[holder]].Trait != Modes.Trait.Bite) continue;
                int slot = SplitScreen.Split ? SplitScreen.Slot(p.Object.InputAuthority, p.Runner) : 0;
                seen[slot] = true;
                // Cada sacudon que cuenta suena a punetazo.
                if (p.Escape > _escape[slot]) UiSounds.Punch();
                _escape[slot] = p.Escape;
                TouchSticks.Bite(slot, Mathf.Max(0, Modes.Zombies.MashNeeded - p.Escape));
            }
            for (int slot = 0; slot < 2; slot++)
            {
                if (_bitten[slot] && !seen[slot]) TouchSticks.Bite(slot, -1);
                if (!seen[slot]) _escape[slot] = 0;
                _bitten[slot] = seen[slot];
            }
        }

        private void Gear(NetworkPlayer me)
        {
            _text.Clear();
            var item = (Item)me.Carried;
            var thing = (Throwable)me.Thrown;
            _text.Append("<color=#ffd040>$ ").Append(me.Coins).Append("</color>   ").Append(MeleeWeapons.Of(me).Name).Append("\nOBJETO: ").Append(item == Item.None ? "-" : Survivor.Name(item));
            _text.Append("\nLANZAR: ").Append(thing == Throwable.None ? "-" : Survivor.Name(thing));
            if (me.ModBits != 0) _text.Append("\n<color=#80d0ff>").Append(Mods.List(me)).Append("</color>");
            if (me.Downs > 0) _text.Append("\n<color=#ff8070>TRAUMA ").Append(me.Downs).Append("/3</color>");
            if (_match.Rule > 0) _text.Append("\n<color=#d0a0ff>").Append(Zombies.RuleNames[_match.Rule]).Append("</color>");
            _gear.text = _text.ToString();
        }

        private void Center(NetworkPlayer me, bool picking)
        {
            if (me.HeldBy > 0 && me.HeldBy <= Modes.Zombies.Slots && Modes.Enemies.All[_match.ZombieKinds[me.HeldBy - 1]].Trait == Modes.Trait.Bite)
                _center.text = "";   // la pantalla del mordisco ya explica que hacer
            else if (me.HeldBy != 0)
                _center.text = "<color=#ff6050>¡ATRAPADO!</color>\n" + (TouchSticks.Active ? "Toca " + MeleeWeapons.Of(me).Name + " para forcejear — tu equipo puede soltarte" : "Pulsa F para forcejear — tu equipo puede soltarte");
            else if (picking)
            {
                Survivor.Offer(_match.CardRound, me, _three);
                _text.Clear().Append("ELIGE UNA CARTA").Append(TouchSticks.Active ? "" : "  (teclas 1, 2, 3)");
                for (int i = 0; i < 3 && !TouchSticks.Active; i++) _text.Append("\n").Append(i + 1).Append(" · ").Append(Survivor.Name((Card)_three[i]));
                _center.text = _text.ToString();
            }
            else if (_match.Refuge && !(TouchSticks.Active && _match.Elapsed < 6f)) Store(me);   /* en telefono, despues de la ayuda inicial */
            else _center.text = me.Carrying ? "LLEVAS COMBUSTIBLE — no puedes disparar" : "";
        }

        private bool Inside(NetworkPlayer me) => _match.Refuge && Vector3.Distance(me.transform.position, _match.RefugeSpot) < Zombies.RefugeRadius + 1f;

        private void Store(NetworkPlayer me)
        {
            _text.Clear().Append("<color=#50ff90>REFUGIO  ").Append(Mathf.CeilToInt(_match.RefugeLeft)).Append("s</color>");
            if (!Inside(me)) _text.Append("\nVe a la zona verde para comprar y curarte");
            else
                for (int i = 0; i < Shop.PageSize && !TouchSticks.Active; i++)
                {
                    Good good = Shop.At(me.ShopPage, i);
                    int price = Shop.Price(good, me);
                    _text.Append("\n").Append(i + 1).Append(" · ").Append(Shop.Name(good, me)).Append(price < 0 ? "  (ya lo tienes)" : "  $" + price);
                }
            _text.Append("\n").Append(TouchSticks.Active ? (me.Ready ? "Esperando al equipo…" : "Toca LISTO para salir") : "4: más objetos · 5: " + (me.Ready ? "esperando al equipo…" : "listo"));
            _center.text = _text.ToString();
        }

        private void Code()
        {
            _code.text = "";
            if (MatchSetup.Active != Mode.Campaign || Campaign.At(_match.Level).Goal != Goal.Code) return;
            _text.Clear().Append("ORDEN:");
            for (int k = 0; k < 4; k++)
                _text.Append(k < _match.PuzzleStep ? "  ✓" : "  " + ColorNames[Zombies.CodeColor(_match.PuzzleSeed, k)]);
            _code.text = _text.ToString();
        }

        private void Buttons(NetworkPlayer me, bool picking)
        {
            if (picking)
            {
                Survivor.Offer(_match.CardRound, me, _three);
                TouchSticks.Labels($"1:{Short(_three[0])}|2:{Short(_three[1])}|4:{Short(_three[2])}|32:{MeleeWeapons.Of(me).Name}|512:@teleport");
                return;
            }
            if (Inside(me))
            {
                _labels.Clear();
                for (int i = 0; i < Shop.PageSize; i++)
                {
                    Good good = Shop.At(me.ShopPage, i);
                    int price = Shop.Price(good, me);
                    _labels.Append(1 << i).Append(':').Append(Shop.Name(good, me)).Append(price < 0 ? "" : "\n$" + price).Append('|');
                }
                TouchSticks.Labels(_labels.Append("128:MÁS|256:LISTO|32:" + MeleeWeapons.Of(me).Name + "|512:@teleport").ToString());
                return;
            }
            var item = (Item)me.Carried;
            var thing = (Throwable)me.Thrown;
            TouchSticks.Labels((item == Item.None ? "" : $"8:{Survivor.Name(item)}|") + (thing == Throwable.None ? "" : $"16:{Survivor.Name(thing)}|") +
                "32:" + MeleeWeapons.Of(me).Name + "|512:@teleport|64:MARCAR" + (_match.Refuge ? "|256:LISTO" : ""));
        }

        private static string Short(int card)
        {
            string text = Survivor.Name((Card)card);
            return text.Replace(": ", "\n");
        }

        private void OnDestroy() => TouchSticks.Labels("");
    }
}
