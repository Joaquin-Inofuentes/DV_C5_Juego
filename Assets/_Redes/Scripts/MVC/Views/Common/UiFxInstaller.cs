using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// Agrega los efectos a la UI existente sin tocar las vistas: botones con resorte y tamaño tactil minimo,
    /// pantallas con entrada animada y textos del HUD con golpe de escala.
    /// </summary>
    public static class UiFxInstaller
    {
        private const float MinButtonHeight = 96f;   // en la referencia 1920x1080 son ~44 px en una pantalla de 1024x600

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded += (scene, _) =>
            {
                foreach (var root in scene.GetRootGameObjects()) Install(root.transform);
            };
        }

        /// <summary>
        /// "Best Fit" pide un tamaño de letra distinto en cada intento y obliga a rehacer el atlas de la fuente
        /// una y otra vez (era el mayor costo en la tablet). Tamaño fijo y glifos precargados.
        /// </summary>
        public static void StabilizeText(Text text)
        {
            if (text.resizeTextForBestFit)
            {
                text.fontSize = Mathf.Min(text.fontSize, text.resizeTextMaxSize);
                text.resizeTextForBestFit = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;   // los textos largos bajan de renglon dentro de su panel
                text.verticalOverflow = VerticalWrapMode.Overflow;
            }
            FitInButton(text);
            if (text.font == null || !text.font.dynamic) return;
            var canvas = text.canvas;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            text.font.RequestCharactersInTexture(Glyphs, Mathf.Max(1, Mathf.RoundToInt(text.fontSize * scale)), text.fontStyle);
        }

        /// <summary>El rotulo de un boton se achica una sola vez hasta entrar en su ancho, con margen.</summary>
        private static void FitInButton(Text text)
        {
            var button = text.GetComponentInParent<Button>(true);
            if (button == null) return;
            float room = ((RectTransform)button.transform).rect.width * 0.86f - Mathf.Max(0f, text.rectTransform.offsetMin.x);   // offset: lugar del casillero
            if (room <= 0f) return;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            for (int i = 0; i < 4 && text.preferredWidth > room && text.fontSize > 14; i++)
                text.fontSize = Mathf.Max(14, Mathf.FloorToInt(text.fontSize * room / text.preferredWidth));
        }

        private const string Glyphs = " !'()+-./0123456789:?ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyzÁÉÍÓÚÑÜáéíóúñü¡¿";

        public static void Install(Transform root)
        {
            foreach (var text in root.GetComponentsInChildren<Text>(true)) StabilizeText(text);

            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.GetComponent<ButtonFx>() == null) button.gameObject.AddComponent<ButtonFx>();
                var rect = (RectTransform)button.transform;
                if (rect.anchorMin == rect.anchorMax && rect.GetComponentInParent<LayoutGroup>() == null)
                {
                    var size = rect.sizeDelta;
                    rect.sizeDelta = new Vector2(size.x, Mathf.Max(size.y, MinButtonHeight));   // el ancho no: hay botones pegados
                }
            }

            foreach (var view in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (view is MainMenuView) AddPanel(view.gameObject, 0.96f);
                if (view is ResultView || view is LoadingScreenView)
                    foreach (Transform child in view.transform)
                        if (child.GetComponentInChildren<Text>(true) != null) AddPanel(child.gameObject, 0.85f);
                if (view is GameHudView || view is MatchTimerView)
                    foreach (var text in view.GetComponentsInChildren<Text>(true))
                        if (text.GetComponent<TextPunchFx>() == null) text.gameObject.AddComponent<TextPunchFx>();
            }
        }

        private static void AddPanel(GameObject go, float from)
        {
            if (go.GetComponent<PanelFx>() == null) go.AddComponent<PanelFx>().FromScale = from;
        }
    }

    /// <summary>Todo boton que se toca suena y responde, tambien los que se crean despues de cargar la escena.</summary>
    public class ButtonClickSound : MonoBehaviour
    {
        private readonly System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> _hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("[Clicks]", typeof(ButtonClickSound)));

        private void Update()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || !Input.GetMouseButtonDown(0)) return;
            var pointer = new UnityEngine.EventSystems.PointerEventData(events) { position = Input.mousePosition };
            _hits.Clear();
            events.RaycastAll(pointer, _hits);
            var button = _hits.Count > 0 ? _hits[0].gameObject.GetComponentInParent<Button>() : null;
            if (button == null || !button.IsInteractable()) return;
            if (button.GetComponent<ButtonFx>() == null) button.gameObject.AddComponent<ButtonFx>().OnPointerDown(pointer);
            UiSounds.Play(Cue.Tick);
        }
    }
}
