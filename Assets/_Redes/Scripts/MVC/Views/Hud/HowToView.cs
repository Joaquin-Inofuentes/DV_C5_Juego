using Redes.Core;
using Redes.Photon;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// Los primeros segundos de cada partida: el objetivo del modo en tres dibujos, sin frenar el juego.
    /// Las imagenes (StreamingAssets/img/HowTo/how0..8.png) se pueden reemplazar sin tocar codigo.
    /// </summary>
    public class HowToView : MonoBehaviour
    {
        private const float Seconds = 6f;
        private RawImage _image;

        [RuntimeInitializeOnLoadMethod]
        private static void Install()
        {
            var go = new GameObject("[HowTo]", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            OrientedScaler.Add(scaler, new Vector2(600f, 1100f));
            go.AddComponent<HowToView>();
        }

        private void Update()
        {
            var match = MatchNetworkController.Instance;
            bool show = match != null && match.Object != null && match.Object.IsValid && match.Phase == MatchPhase.Playing && match.Elapsed < Seconds && !SplitScreen.Split;
            if (!show)
            {
                if (_image != null) _image.gameObject.SetActive(false);
                return;
            }
            if (_image == null)
            {
                _image = new GameObject("Picture", typeof(RawImage)).GetComponent<RawImage>();
                _image.transform.SetParent(transform, false);
                _image.raycastTarget = false;
                var rect = _image.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
                rect.sizeDelta = new Vector2(480f, 108f);
                _image.uvRect = new Rect(0f, 0.23f, 1f, 0.77f);   // solo el dibujo: sin los rotulos de abajo
                rect.anchoredPosition = new Vector2(0f, -56f);
            }
            _image.rectTransform.anchoredPosition = new Vector2(0f, Tall.Now ? -300f : -96f);   // debajo del reloj, las fichas y el marcador
            _image.texture = RemoteArt.Get("HowTo/how" + (int)MatchSetup.Active + ".png");
            _image.gameObject.SetActive(_image.texture != null);
            _image.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Seconds - match.Elapsed) * 1.5f));
        }
    }
}
