using Redes.Core;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// Escena de la campana: camara propia que recorre el mapa, franjas de cine y dialogos que se escriben solos.
    /// Un toque completa la linea o pasa a la siguiente; "SALTAR" la cierra.
    /// </summary>
    public class CinematicView : MonoBehaviour
    {
        private const float CharactersPerSecond = 38f, HoldSeconds = 2.6f, Bar = 70f;
        private static CinematicView _current;

        public static bool Busy => _current != null;

        private Line[] _lines;
        private Vector3 _center;
        private Camera _camera;
        private Text _who, _text;
        private Image _face;
        private RectTransform _top, _bottom;
        private GameObject _box;
        private int _index = -1;
        private float _lineStart, _start;

        public static void Play(Line[] lines, Vector3 center)
        {
            Stop();
            _current = new GameObject("[Cinematic]").AddComponent<CinematicView>();
            _current._lines = lines;
            _current._center = center;
            _current.Build();
        }

        public static void Stop()
        {
            if (_current == null) return;
            var closing = _current;
            _current = null;
            Destroy(closing.gameObject);
            var match = MatchNetworkController.Instance;
            bool fighting = match != null && match.Object != null && match.Object.IsValid && match.Phase != MatchPhase.Finished;
            if (!fighting) return;
            TouchSticks.SetVisible(true);
            FindAnyObjectByType<GameHudView>(FindObjectsInactive.Include)?.SetVisible(true);
        }

        private void Build()
        {
            TouchSticks.SetVisible(false);
            FindAnyObjectByType<GameHudView>(FindObjectsInactive.Include)?.SetVisible(false);
            _camera = gameObject.AddComponent<Camera>();
            _camera.depth = 20f;
            _camera.fieldOfView = 45f;
            _camera.farClipPlane = 70f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.05f, 0.06f, 0.09f);

            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            OrientedScaler.Add(scaler, new Vector2(600f, 1000f));
            var root = canvasObject.transform;

            var touch = Box(root, "Tap", Vector2.zero, Vector2.one, Color.clear);
            touch.gameObject.AddComponent<Button>().onClick.AddListener(Tap);
            _top = Box(root, "TopBar", new Vector2(0f, 1f), Vector2.one, Color.black).rectTransform;
            _bottom = Box(root, "BottomBar", Vector2.zero, new Vector2(1f, 0f), Color.black).rectTransform;

            var panel = Box(root, "Dialog", new Vector2(0.08f, 0f), new Vector2(0.92f, 0f), new Color(0.05f, 0.07f, 0.12f, 0.92f));
            panel.rectTransform.offsetMin = new Vector2(0f, 24f);
            panel.rectTransform.offsetMax = new Vector2(0f, 192f);
            panel.raycastTarget = false;
            _box = panel.gameObject;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _who = Label(panel.transform, font, 24, new Color(1f, 0.62f, 0.2f), TextAnchor.UpperLeft, new Vector2(22f, 0f), new Vector2(-22f, -12f));
            _text = Label(panel.transform, font, 28, Color.white, TextAnchor.UpperLeft, new Vector2(22f, 10f), new Vector2(-22f, -48f));

            // Quien habla se ve: su retrato a la izquierda del dialogo.
            _face = Box(panel.transform, "Face", Vector2.zero, Vector2.zero, Color.white);
            _face.rectTransform.pivot = Vector2.zero;
            _face.rectTransform.sizeDelta = new Vector2(126f, 126f);
            _face.rectTransform.anchoredPosition = new Vector2(8f, 8f);
            _face.raycastTarget = false;

            var skip = Box(root, "Skip", Vector2.one, Vector2.one, new Color(0.2f, 0.25f, 0.36f, 0.95f));
            skip.rectTransform.pivot = Vector2.one;
            skip.rectTransform.sizeDelta = new Vector2(150f, 52f);
            skip.rectTransform.anchoredPosition = new Vector2(-14f, -10f);
            skip.gameObject.AddComponent<Button>().onClick.AddListener(Stop);
            Label(skip.transform, font, 24, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero).text = "SALTAR";

            var voices = Box(root, "Voices", Vector2.one, Vector2.one, new Color(0.2f, 0.25f, 0.36f, 0.95f));
            voices.rectTransform.pivot = Vector2.one;
            voices.rectTransform.sizeDelta = new Vector2(190f, 52f);
            voices.rectTransform.anchoredPosition = new Vector2(-176f, -10f);
            Text voiceLabel = Label(voices.transform, font, 24, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            voiceLabel.text = Voices.On ? "VOCES: SÍ" : "VOCES: NO";
            voices.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                Voices.On = !Voices.On;
                voiceLabel.text = Voices.On ? "VOCES: SÍ" : "VOCES: NO";
                if (Voices.On && _index >= 0 && _index < _lines.Length) Voices.Speak(_lines[_index]);
            });

            _start = Time.unscaledTime;
            Next();
        }

        private void Tap()
        {
            string full = _lines[_index].Text;
            if (_text.text.Length < full.Length) _lineStart = -100f;
            else Next();
        }

        private void Next()
        {
            if (++_index >= _lines.Length) { Stop(); return; }
            _who.text = _lines[_index].Who;
            _text.text = "";
            // Sin nombre = cartel de titulo, centrado.
            bool title = _lines[_index].Who.Length == 0;
            _text.alignment = title ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft;
            _text.rectTransform.offsetMax = new Vector2(-22f, title ? -10f : -48f);
            _text.fontSize = title ? 36 : 26;
            _face.enabled = !title;
            if (!title) _face.sprite = Portraits.Of(_lines[_index].Who);
            float left = title ? 22f : 148f;
            _who.rectTransform.offsetMin = new Vector2(left, 0f);
            _text.rectTransform.offsetMin = new Vector2(left, 10f);
            _lineStart = Time.unscaledTime;
            Voices.Speak(_lines[_index]);
        }

        private void Update()
        {
            if (Redes.Photon.PlayerInputSource.Auto && RedesLog.ReadArgument("-nocine") != null && Time.unscaledTime - _start > 2f) { Stop(); return; }
            if (_index < 0 || _index >= _lines.Length) return;
            // Con la pantalla de carga encima (o la ventana afuera) la historia espera: no corre ni suena.
            if (AudioGateView.Blocked) { _start += Time.unscaledDeltaTime; _lineStart += Time.unscaledDeltaTime; return; }
            float bars = Mathf.Clamp01((Time.unscaledTime - _start) * 2f) * Bar;
            _top.offsetMin = new Vector2(0f, -bars);
            _bottom.offsetMax = new Vector2(0f, bars * 0.5f);

            string full = _lines[_index].Text;
            int shown = Mathf.Clamp(Mathf.FloorToInt((Time.unscaledTime - _lineStart) * CharactersPerSecond), 0, full.Length);
            if (_text.text.Length != shown) _text.text = full.Substring(0, shown);
            else if (shown == full.Length && !Voices.Speaking && Time.unscaledTime - _lineStart > full.Length / CharactersPerSecond + (Voices.On ? 0.6f : HoldSeconds)) Next();
        }

        /// <summary>Cada linea es un plano distinto: gira alrededor del mapa y se acerca un poco.</summary>
        private void LateUpdate()
        {
            if (_index < 0) return;
            float t = Mathf.Max(0f, Time.unscaledTime - Mathf.Max(_start, _lineStart));
            float angle = _index * 70f + t * 5f;
            float distance = (_index % 2 == 0 ? 30f : 22f) - t * 0.6f, height = _index % 2 == 0 ? 17f : 9f;
            Vector3 focus = _center + Quaternion.Euler(0f, _index * 130f, 0f) * new Vector3(_index == 0 ? 0f : 6f, 1.5f, 0f);
            _camera.transform.position = focus + Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, height, -distance);
            _camera.transform.LookAt(focus);
        }

        private void OnDestroy()
        {
            if (_current == this) _current = null;
            Voices.Stop();
        }

        private static Image Box(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.color = color;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return image;
        }

        private static Text Label(Transform parent, Font font, int size, Color color, TextAnchor anchor, Vector2 min, Vector2 max)
        {
            var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = min;
            rect.offsetMax = max;
            return text;
        }
    }

    /// <summary>Radio en plena pelea: un cartel arriba que no tapa los controles ni frena el juego.</summary>
    public class RadioView : MonoBehaviour
    {
        private static RadioView _current;
        private float _until;

        public static void Say(Line line)
        {
            if (_current != null) Destroy(_current.gameObject);
            _current = new GameObject("[Radio]", typeof(Canvas), typeof(CanvasScaler)).AddComponent<RadioView>();
            _current.Build(line);
        }

        private void Build(Line line)
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            OrientedScaler.Add(scaler, new Vector2(680f, 1100f));

            var panel = new GameObject("Panel", typeof(Image)).GetComponent<Image>();
            panel.color = new Color(0.05f, 0.07f, 0.12f, 0.85f);
            panel.raycastTarget = false;
            var rect = panel.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            // En vertical va debajo de los botones, el reloj y las fichas; entero dentro de la pantalla.
            rect.sizeDelta = new Vector2(Tall.Now ? 600f : 640f, 84f);
            rect.anchoredPosition = Tall.Now ? new Vector2(0f, -200f) : new Vector2(-40f, -8f);

            var text = new GameObject("Text", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(rect, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 20;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.text = $"<color=#ff9e33>{line.Who}:</color> {line.Text}";
            var face = new GameObject("Face", typeof(Image)).GetComponent<Image>();
            face.transform.SetParent(rect, false);
            face.sprite = Portraits.Of(line.Who);
            face.raycastTarget = false;
            face.rectTransform.anchorMin = face.rectTransform.anchorMax = face.rectTransform.pivot = new Vector2(0f, 0.5f);
            face.rectTransform.sizeDelta = new Vector2(68f, 68f);
            face.rectTransform.anchoredPosition = new Vector2(3f, 0f);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(80f, 4f);
            text.rectTransform.offsetMax = new Vector2(-14f, -4f);
            _until = Time.unscaledTime + Mathf.Max(5f, Voices.Speak(line) + 1f);
        }

        private void Update()
        {
            var match = MatchNetworkController.Instance;
            if (Time.unscaledTime > _until || match == null || match.Object == null || !match.Object.IsValid || match.Phase != MatchPhase.Playing)
                Destroy(gameObject);
        }
    }
}
