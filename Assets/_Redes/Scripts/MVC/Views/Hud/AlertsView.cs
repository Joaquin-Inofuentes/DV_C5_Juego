using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>
    /// MVC - VIEW. Avisos grandes para las personas de este equipo: la pantalla de forcejeo cuando algo las atrapa
    /// (zombie, perro o tornado) y el cartel del modo bestia. Se sale apretando muchas veces un boton central (o F):
    /// con cada golpe crece y cuando esta lleno explota todo.
    /// </summary>
    public class AlertsView : MonoBehaviour
    {
        private class Panel
        {
            public RectTransform Root, Grab, Bomb, Fill;
            public RawImage Icon;
            public Image Flash;
            public Text Title, Help, Beast;
            public bool Grabbed, Beasting;
            public int Escape, Sounds, Taps;
            public float Punch, Boom = -1f;
            public readonly RectTransform[] Shards = new RectTransform[28];
        }

        private const float Track = 520f, BoomSeconds = 0.6f;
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
                EscapeTaps.Clear(slot);
                if (TouchSticks.Active && playing) TouchSticks.SetVisible(!grabbed);   // los sticks taparian el boton
                if (grabbed) { panel.Grab.gameObject.SetActive(true); Begin(panel, p); }
                else if (p != null && (p.Escape >= Zombies.MashNeeded || panel.Taps >= Zombies.MashNeeded)) Explode(panel, p);
                else panel.Grab.gameObject.SetActive(false);
            }
            Blast(panel);
            if (!grabbed) return;

            if (!TouchSticks.Active && Input.GetKeyDown(KeyCode.F) && slot == 0) { panel.Taps++; panel.Punch = 0.22f; }
            if (p.Escape > panel.Escape) UiSounds.Play(Struggle[panel.Sounds++ % Struggle.Length]);
            panel.Escape = p.Escape;
            float done = Mathf.Clamp01((float)Mathf.Max(p.Escape, panel.Taps) / Zombies.MashNeeded);
            panel.Fill.localScale = new Vector3(done, 1f, 1f);
            float t = Time.unscaledTime * 21f;
            panel.Icon.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t) * 16f, 110f + Mathf.Sin(t * 1.7f) * 12f);
            panel.Icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f) * 7f);
            // El boton crece con cada golpe y late: pide que lo sigan apretando.
            panel.Punch = Mathf.MoveTowards(panel.Punch, 0f, Time.unscaledDeltaTime * 2.5f);
            panel.Bomb.localScale = Vector3.one * (1f + done * 1.5f + panel.Punch + 0.04f * Mathf.Sin(Time.unscaledTime * 9f));
        }

        private void Press(Panel panel, int slot)
        {
            panel.Taps++;
            panel.Punch = 0.22f;
            EscapeTaps.Add(slot);
        }

        /// <summary>Lleno: estalla el boton, la pantalla y lo que haya alrededor.</summary>
        private void Explode(Panel panel, NetworkPlayer p)
        {
            panel.Boom = Time.unscaledTime;
            RedesLog.Info(RedesLog.MATCH, $"[FORCEJEO] explota con {panel.Taps} golpes (escape {p.Escape})");
            panel.Bomb.gameObject.SetActive(false);
            panel.Title.enabled = panel.Help.enabled = false;
            panel.Icon.enabled = false;
            panel.Flash.enabled = true;
            foreach (RectTransform shard in panel.Shards) { shard.gameObject.SetActive(true); shard.anchoredPosition = new Vector2(0f, -40f); }
            UiSounds.Play(Cue.Shot);
            MapDirector.Explode(p.transform.position, 4.5f);
        }

        private void Blast(Panel panel)
        {
            if (panel.Boom < 0f) return;
            float t = (Time.unscaledTime - panel.Boom) / BoomSeconds;
            if (t >= 1f || panel.Grabbed)
            {
                panel.Boom = -1f;
                foreach (RectTransform shard in panel.Shards) shard.gameObject.SetActive(false);
                panel.Flash.enabled = false;
                if (!panel.Grabbed) panel.Grab.gameObject.SetActive(false);
                return;
            }
            panel.Flash.color = new Color(1f, 0.85f, 0.4f, (1f - t) * 0.8f);
            for (int i = 0; i < panel.Shards.Length; i++)
            {
                float a = i * 2.39996f, far = (420f + (i % 5) * 110f) * (1f - (1f - t) * (1f - t));
                panel.Shards[i].anchoredPosition = new Vector2(Mathf.Cos(a) * far, -40f + Mathf.Sin(a) * far - 260f * t * t);
                panel.Shards[i].localRotation = Quaternion.Euler(0f, 0f, t * 720f + i * 31f);
                panel.Shards[i].localScale = Vector3.one * (1f - t * 0.6f);
            }
        }

        private void Begin(Panel panel, NetworkPlayer p)
        {
            panel.Escape = 0;
            panel.Taps = 0;
            panel.Punch = 0f;
            panel.Boom = -1f;
            panel.Flash.enabled = false;
            foreach (RectTransform shard in panel.Shards) shard.gameObject.SetActive(false);
            panel.Bomb.gameObject.SetActive(true);
            panel.Title.enabled = panel.Help.enabled = panel.Icon.enabled = true;
            string icon = "zombie", title = "¡TE ATRAPÓ!";
            if (p.HeldBy == Weather.Whirled) { icon = "tornado"; title = "¡EL TORNADO TE LLEVA!"; }
            else if (p.HeldBy <= Zombies.Slots && Enemies.All[_match.ZombieKinds[p.HeldBy - 1]].Trait == Trait.Bite) { icon = "dog"; title = "¡TE MUERDE UN PERRO!"; }
            panel.Icon.texture = Resources.Load<Texture2D>("Grab/" + icon);
            panel.Title.text = title;
            panel.Help.text = TouchSticks.Active ? "¡TOCA EL BOTÓN MUCHAS VECES!" : "¡CLIC EN EL BOTÓN O TECLA  F  MUCHAS VECES!";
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
                OrientedScaler.Add(scaler, new Vector2(720f, 1280f));
            }
            int slot = _panels[0] == null ? 0 : 1;
            var panel = new Panel { Root = Rect(_canvas.transform, "Player", Vector2.zero, Vector2.zero) };

            panel.Grab = Rect(panel.Root, "Grab", Vector2.zero, Vector2.zero);
            Box(panel.Grab, new Color(0.35f, 0f, 0f, 0.5f), Vector2.zero, new Vector2(4000f, 4000f));
            panel.Flash = Box(panel.Grab, Color.clear, Vector2.zero, new Vector2(4000f, 4000f));
            panel.Title = Label(panel.Grab, 44, new Vector2(0f, 300f), new Color(1f, 0.85f, 0.3f));
            panel.Icon = new GameObject("Icon", typeof(RawImage)).GetComponent<RawImage>();
            panel.Icon.transform.SetParent(panel.Grab, false);
            panel.Icon.rectTransform.sizeDelta = new Vector2(240f, 240f);
            panel.Icon.raycastTarget = false;
            Box(panel.Grab, new Color(0f, 0f, 0f, 0.6f), new Vector2(0f, 245f), new Vector2(Track, 22f));
            panel.Fill = Box(panel.Grab, new Color(0.4f, 1f, 0.4f), new Vector2(-Track / 2f, 245f), new Vector2(Track, 22f)).rectTransform;
            panel.Fill.pivot = new Vector2(0f, 0.5f);

            Image bomb = Box(panel.Grab, new Color(0.9f, 0.1f, 0.1f), new Vector2(0f, -130f), new Vector2(170f, 170f));
            bomb.sprite = Disc();
            bomb.raycastTarget = true;
            // Al apoyar el dedo, no al levantarlo: asi cuentan los toques rapidos.
            var press = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            press.callback.AddListener(_ => Press(panel, slot));
            bomb.gameObject.AddComponent<EventTrigger>().triggers.Add(press);
            Label(bomb.transform, 34, Vector2.zero, Color.white).text = "¡DALE!";
            panel.Bomb = bomb.rectTransform;
            panel.Help = Label(panel.Grab, 28, new Vector2(0f, -320f), Color.white);
            for (int i = 0; i < panel.Shards.Length; i++)
            {
                Image shard = Box(panel.Grab, i % 3 == 0 ? new Color(1f, 0.9f, 0.2f) : i % 3 == 1 ? new Color(1f, 0.45f, 0.1f) : new Color(0.9f, 0.1f, 0.1f), Vector2.zero, new Vector2(34f + i % 4 * 12f, 34f + i % 4 * 12f));
                panel.Shards[i] = shard.rectTransform;
                shard.gameObject.SetActive(false);
            }
            panel.Grab.gameObject.SetActive(false);

            panel.Beast = Label(panel.Root, 50, new Vector2(0f, 200f), new Color(1f, 0.55f, 0.05f));
            panel.Beast.text = "¡MODO BESTIA ACTIVADO!\n<size=28>el doble de velocidad y de daño</size>";
            panel.Beast.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3f, -3f);
            panel.Beast.enabled = false;
            return panel;
        }

        private static Sprite _disc;
        private static Sprite Disc()
        {
            if (_disc != null) return _disc;
            const int n = 128;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - 63.5f, y - 63.5f).magnitude;
                    byte tone = (byte)(d > 55f ? 140 : 255);
                    pixels[y * n + x] = new Color32(tone, tone, tone, (byte)(Mathf.Clamp01(63.5f - d) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return _disc = Sprite.Create(texture, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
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
