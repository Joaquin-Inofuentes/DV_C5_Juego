using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>
    /// MVC - VIEW. Avisos grandes para las personas de este equipo: la pantalla de forcejeo cuando algo las atrapa
    /// (zombie, perro o tornado) y el cartel del modo bestia. En PC se sale con el boton o F; en tactil, moviendo un
    /// deslizador de lado a lado.
    /// </summary>
    public class AlertsView : MonoBehaviour
    {
        private class Panel
        {
            public RectTransform Root, Grab, Knob, Fill;
            public RawImage Icon;
            public Text Title, Help, Beast;
            public bool Grabbed, Beasting;
            public int Escape, Side = -1, Sounds;
        }

        private const float Track = 520f;
        private static readonly Cue[] Struggle = { Cue.Punch, Cue.Stab, Cue.Punch, Cue.Agh };

        private readonly Panel[] _panels = new Panel[2];
        private MatchNetworkController _match;
        private Canvas _canvas;

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            bool playing = _match != null && _match.Object != null && _match.Object.IsValid && _match.Phase == MatchPhase.Playing;
            var seen = new NetworkPlayer[2];
            var all = PlayerRegistry.All;
            for (int i = 0; playing && i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || p.Object == null || !p.Object.IsValid || p.IsBot || !p.Object.HasInputAuthority || !p.Health.IsAlive) continue;
                seen[SplitScreen.Split ? SplitScreen.Slot(p.Object.InputAuthority, p.Runner) : 0] = p;
            }
            for (int slot = 0; slot < 2; slot++) Show(slot, seen[slot], playing);
        }

        private void Show(int slot, NetworkPlayer p, bool playing)
        {
            bool grabbed = p != null && (p.HeldBy > 0 || p.HeldBy == Weather.Whirled);
            bool beast = p != null && p.Beast;
            Panel panel = _panels[slot];
            if (panel == null)
            {
                if (!grabbed && !beast) return;
                panel = _panels[slot] = Build();
            }
            Place(panel, slot);

            if (beast && !panel.Beasting) UiSounds.Spree();
            panel.Beasting = beast;
            panel.Beast.enabled = beast;
            if (beast) panel.Beast.transform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 12f));

            if (grabbed != panel.Grabbed)
            {
                panel.Grabbed = grabbed;
                panel.Grab.gameObject.SetActive(grabbed);
                EscapeTaps.Clear(slot);
                if (TouchSticks.Active && playing) TouchSticks.SetVisible(!grabbed);   // los sticks taparian el deslizador
                if (grabbed) Begin(panel, p);
                else if (p != null && panel.Escape > 0) UiSounds.Play(Cue.Shot);        // el tiro final
            }
            if (!grabbed) return;

            if (p.Escape > panel.Escape) UiSounds.Play(Struggle[panel.Sounds++ % Struggle.Length]);
            panel.Escape = p.Escape;
            float done = Mathf.Clamp01((float)p.Escape / Zombies.MashNeeded);
            panel.Fill.localScale = new Vector3(done, 1f, 1f);
            float t = Time.unscaledTime * 21f;
            panel.Icon.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t) * 16f, 90f + Mathf.Sin(t * 1.7f) * 12f);
            panel.Icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f) * 7f);
            if (TouchSticks.Active) Slide(panel, slot);
        }

        private void Begin(Panel panel, NetworkPlayer p)
        {
            panel.Escape = 0;
            panel.Side = -1;
            panel.Knob.anchoredPosition = new Vector2(-Track / 2f, panel.Knob.anchoredPosition.y);
            string icon = "zombie", title = "¡TE ATRAPÓ!";
            if (p.HeldBy == Weather.Whirled) { icon = "tornado"; title = "¡EL TORNADO TE LLEVA!"; }
            else if (p.HeldBy <= Zombies.Slots && Enemies.All[_match.ZombieKinds[p.HeldBy - 1]].Trait == Trait.Bite) { icon = "dog"; title = "¡TE MUERDE UN PERRO!"; }
            panel.Icon.texture = Resources.Load<Texture2D>("Grab/" + icon);
            panel.Title.text = title;
            panel.Help.text = TouchSticks.Active ? "DESLIZA DE LADO A LADO, RÁPIDO" : "APRIETA EL BOTÓN O LA TECLA  F  MUCHAS VECES";
        }

        /// <summary>Cada vez que el dedo llega al extremo contrario cuenta como un golpe.</summary>
        private void Slide(Panel panel, int slot)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Vector2 at = Input.GetTouch(i).position;
                if (SplitScreen.Split && (at.x < Screen.width / 2f ? 0 : 1) != slot) continue;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)panel.Knob.parent, at, null, out Vector2 local)) continue;
                Move(panel, slot, local.x);
                return;
            }
            if (Input.touchCount == 0 && Input.GetMouseButton(0)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)panel.Knob.parent, Input.mousePosition, null, out Vector2 mouse)) Move(panel, slot, mouse.x);
        }

        private void Move(Panel panel, int slot, float x)
        {
            x = Mathf.Clamp(x, -Track / 2f, Track / 2f);
            panel.Knob.anchoredPosition = new Vector2(x, panel.Knob.anchoredPosition.y);
            int side = x > Track * 0.3f ? 1 : x < -Track * 0.3f ? -1 : 0;
            if (side == 0 || side == panel.Side) return;
            panel.Side = side;
            EscapeTaps.Add(slot);
        }

        private void Place(Panel panel, int slot)
        {
            bool split = SplitScreen.Split;
            float width = ((RectTransform)_canvas.transform).rect.width;
            panel.Root.anchoredPosition = new Vector2(split ? (slot == 0 ? -width / 4f : width / 4f) : 0f, 0f);
            panel.Root.localScale = Vector3.one * (split ? 0.65f : 1f);
            panel.Root.localRotation = Quaternion.Euler(0f, 0f, split ? SplitScreen.Facing(slot) : 0f);
        }

        private Panel Build()
        {
            if (_canvas == null)
            {
                _canvas = new GameObject("Alerts", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
                _canvas.transform.SetParent(transform, false);
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 25;
                var scaler = _canvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                scaler.referenceResolution = new Vector2(1280f, 720f);
            }
            int slot = _panels[0] == null ? 0 : 1;
            var panel = new Panel { Root = Rect(_canvas.transform, "Player", Vector2.zero, Vector2.zero) };

            panel.Grab = Rect(panel.Root, "Grab", Vector2.zero, Vector2.zero);
            Box(panel.Grab, new Color(0.35f, 0f, 0f, 0.55f), Vector2.zero, new Vector2(760f, 640f)).raycastTarget = true;
            panel.Title = Label(panel.Grab, 46, new Vector2(0f, 280f), new Color(1f, 0.85f, 0.3f));
            panel.Icon = new GameObject("Icon", typeof(RawImage)).GetComponent<RawImage>();
            panel.Icon.transform.SetParent(panel.Grab, false);
            panel.Icon.rectTransform.sizeDelta = new Vector2(320f, 320f);
            panel.Icon.raycastTarget = false;
            Box(panel.Grab, new Color(0f, 0f, 0f, 0.6f), new Vector2(0f, -100f), new Vector2(Track, 22f));
            panel.Fill = Box(panel.Grab, new Color(0.4f, 1f, 0.4f), new Vector2(-Track / 2f, -100f), new Vector2(Track, 22f)).rectTransform;
            panel.Fill.pivot = new Vector2(0f, 0.5f);
            panel.Help = Label(panel.Grab, 26, new Vector2(0f, -240f), Color.white);

            if (TouchSticks.Active)
            {
                RectTransform track = Rect(panel.Grab, "Slider", new Vector2(0f, -170f), Vector2.zero);
                Box(track, new Color(1f, 1f, 1f, 0.3f), Vector2.zero, new Vector2(Track + 110f, 70f));
                Image knob = Box(track, new Color(1f, 0.2f, 0.15f), new Vector2(-Track / 2f, 0f), new Vector2(110f, 110f));
                Label(knob.transform, 44, Vector2.zero, Color.white).text = "< >";
                panel.Knob = knob.rectTransform;
            }
            else
            {
                panel.Knob = Rect(panel.Grab, "NoSlider", Vector2.zero, Vector2.zero);
                Image button = Box(panel.Grab, new Color(0.88f, 0.1f, 0.1f), new Vector2(0f, -165f), new Vector2(420f, 90f));
                button.raycastTarget = true;
                button.gameObject.AddComponent<Button>().onClick.AddListener(() => EscapeTaps.Add(slot));
                Label(button.transform, 42, Vector2.zero, Color.white).text = "¡SUÉLTATE!  (F)";
            }
            panel.Grab.gameObject.SetActive(false);

            panel.Beast = Label(panel.Root, 50, new Vector2(0f, 200f), new Color(1f, 0.55f, 0.05f));
            panel.Beast.text = "¡MODO BESTIA ACTIVADO!\n<size=28>el doble de velocidad y de daño</size>";
            panel.Beast.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3f, -3f);
            panel.Beast.enabled = false;
            return panel;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 at, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Box(Transform parent, Color color, Vector2 at, Vector2 size)
        {
            Image image = Rect(parent, "Box", at, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(Transform parent, int size, Vector2 at, Color color)
        {
            Text text = Rect(parent, "Text", at, new Vector2(900f, 130f)).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }
    }
}
