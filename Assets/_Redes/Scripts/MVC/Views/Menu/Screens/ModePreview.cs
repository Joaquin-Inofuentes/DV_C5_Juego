using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views.Screens
{
    /// <summary>Animacion corta de un modo: una tira de cuadros grabados del propio juego (Resources/Modes).</summary>
    public class ModePreview : MonoBehaviour
    {
        public const int Columns = 4, Rows = 3;
        private const float FramesPerSecond = 6f;

        private RawImage _image;

        public static void Add(Transform parent, int mode, Vector2 position, Vector2 size)
        {
            var go = new GameObject("Preview", typeof(RawImage));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = Resources.Load<Texture2D>("Modes/mode" + mode);
            image.color = image.texture != null ? Color.white : new Color(0f, 0f, 0f, 0.3f);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            go.AddComponent<ModePreview>()._image = image;
            go.GetComponent<ModePreview>().Update();
        }

        private void Update()
        {
            int frame = (int)(Time.unscaledTime * FramesPerSecond) % (Columns * Rows);
            _image.uvRect = new Rect((frame % Columns) / (float)Columns, 1f - (frame / Columns + 1f) / Rows, 1f / Columns, 1f / Rows);
        }
    }
}
