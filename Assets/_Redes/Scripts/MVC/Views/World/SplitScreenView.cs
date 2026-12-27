using UnityEngine;
using UnityEngine.UI;
using Redes.Core;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>Pantalla partida: una camara y un marcador (nombre, vida, municion, destello de dano) por mitad.</summary>
    public class SplitScreenView : MonoBehaviour
    {
        private static readonly Color[] Team = { new Color(0.25f, 0.6f, 1f), new Color(1f, 0.35f, 0.25f) };
        private static SplitScreenView _instance;

        private class Half
        {
            public Camera Camera;
            public RectTransform Seat;
            public Text Result;
            public Image Flash;
            public NetworkPlayer Player;
            public int Health = int.MaxValue;
        }

        private readonly Half[] _halves = { new Half(), new Half() };
        private GameObject _hud, _divider;

        public static void SetPhase(GamePhase phase)
        {
            if (phase == GamePhase.Playing && _instance == null) _instance = new GameObject("[SplitScreen]").AddComponent<SplitScreenView>();
            if (_instance == null || _instance._hud == null) return;
            _instance._hud.SetActive(phase == GamePhase.Playing || phase == GamePhase.Finished);
            _instance._divider.SetActive(phase == GamePhase.Playing);   // en el resultado tacharia los botones
            foreach (Half half in _instance._halves)
            {
                if (phase == GamePhase.Playing) half.Result.text = "";
            }
        }

        /// <summary>Cada jugador lee su resultado desde su lado.</summary>
        public static void ShowResults(string first, string second)
        {
            if (_instance == null) return;
            _instance._halves[0].Result.text = first;
            _instance._halves[1].Result.text = second;
        }

        private static Rect Area(int slot) => SplitScreen.Stacked
            ? new Rect(0f, slot == 0 ? 0f : 0.5f, 1f, 0.5f)          // J1 abajo, J2 arriba
            : new Rect(slot == 0 ? 0f : 0.5f, 0f, 0.5f, 1f);         // J1 izquierda, J2 derecha

        private void Awake()
        {
            Camera main = Camera.main;
            _halves[0].Camera = main;
            _halves[1].Camera = new GameObject("Camera P2").AddComponent<Camera>();
            _halves[1].Camera.transform.SetParent(transform);
            _halves[1].Camera.CopyFrom(main);
            for (int i = 0; i < 2; i++) _halves[i].Camera.rect = Area(i);

            BuildHud();

            var overlay = FindAnyObjectByType<Redes.Controllers.EntityDisplayController>();
            if (overlay != null) overlay.enabled = false;   // sus barras se proyectan con una sola camara
            var cursor = FindAnyObjectByType<CustomCursorView>();
            if (cursor != null)
            {
                if (cursor.GetComponent<Canvas>() == null) cursor.gameObject.SetActive(false);
                else cursor.enabled = false;
            }
        }

        private void BuildHud()
        {
            _hud = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
            _hud.transform.SetParent(transform);
            var canvas = _hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = _hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.matchWidthOrHeight = 0.5f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < 2; i++)
            {
                Rect area = Area(i);
                var root = Box(_hud.transform, "P" + (i + 1), area.min, area.max, Color.clear);
                _halves[i].Flash = Box(root, "Flash", Vector2.zero, Vector2.one, new Color(1f, 0f, 0f, 0f)).GetComponent<Image>();

                var seat = Box(root, "Seat", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.clear);
                seat.localEulerAngles = new Vector3(0f, 0f, SplitScreen.Facing(i));
                _halves[i].Seat = seat;
                _halves[i].Result = Label(seat, font, "", new Vector2(0f, 0f), new Vector2(1f, 0f), 48, Team[i], TextAnchor.MiddleCenter);
                _halves[i].Result.rectTransform.offsetMax = new Vector2(0f, 110f);
                _halves[i].Result.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);

            }

            var line = Box(_hud.transform, "Divider",
                SplitScreen.Stacked ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0f),
                SplitScreen.Stacked ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 1f), Color.white);
            _divider = line.gameObject;
            var under = _divider.AddComponent<Canvas>();   // la linea pasa por debajo del reloj y del marcador
            under.overrideSorting = true;
            under.sortingOrder = -1;
            line.sizeDelta = SplitScreen.Stacked ? new Vector2(0f, 4f) : new Vector2(4f, 0f);
        }

        private static RectTransform Box(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Text Label(Transform parent, Font font, string value, Vector2 min, Vector2 max, int size, Color color, TextAnchor anchor)
        {
            var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rect = text.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return text;
        }

        private void LateUpdate()
        {
            var players = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                if (!p.IsBot && p.Seat < 2) _halves[p.Seat].Player = p;
            }

            Vector3 shake = CameraShake.Offset;
            Vector2 screen = ((RectTransform)_hud.transform).rect.size;
            for (int i = 0; i < _halves.Length; i++)
            {
                Half half = _halves[i];
                Vector2 size = Vector2.Scale(screen, Area(i).size);
                half.Seat.sizeDelta = Mathf.Abs(SplitScreen.Facing(i)) == 90f ? new Vector2(size.y, size.x) : size;   // girado 90 se intercambian

                NetworkPlayer p = half.Player;
                if (p == null || p.Object == null || !p.Object.IsValid || half.Camera == null) continue;

                half.Camera.transform.position = p.transform.position + new Vector3(0f, 15f, -10f) + shake;
                half.Camera.transform.rotation = Quaternion.Euler(60f, 0f, 0f) * Quaternion.Euler(0f, 0f, -SplitScreen.Facing(i));

                int health = p.Health.CurrentHealth;
                if (health < half.Health && half.Health != int.MaxValue) half.Flash.color = new Color(1f, 0f, 0f, 0.4f);
                half.Health = health;
                if (half.Flash.color.a > 0f) half.Flash.color = new Color(1f, 0f, 0f, Mathf.Max(0f, half.Flash.color.a - Time.unscaledDeltaTime));

            }
        }
    }
}
