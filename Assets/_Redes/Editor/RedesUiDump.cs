using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.EditorTools
{
    /// <summary>Writes the Canvas hierarchy (rects, sprites, texts, buttons) to the log for auditing the UI.</summary>
    public static class RedesUiDump
    {
        public static void Dump()
        {
            EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity", OpenSceneMode.Single);
            var sb = new StringBuilder("[REDES][TEST] UIDUMP\n");
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var scaler = canvas.GetComponent<CanvasScaler>();
                sb.AppendLine($"CANVAS {canvas.name} mode={canvas.renderMode} scaler={(scaler ? scaler.uiScaleMode + " ref=" + scaler.referenceResolution + " match=" + scaler.matchWidthOrHeight : "none")}");
                Walk(canvas.transform, 1, sb);
            }
            Debug.Log(sb.ToString());
        }

        private static void Walk(Transform t, int depth, StringBuilder sb)
        {
            foreach (Transform child in t)
            {
                var rect = child as RectTransform;
                var line = new StringBuilder(new string(' ', depth * 2));
                line.Append(child.name).Append(child.gameObject.activeSelf ? "" : " (off)");
                if (rect != null) line.Append($" a=({rect.anchorMin.x:F2},{rect.anchorMin.y:F2})-({rect.anchorMax.x:F2},{rect.anchorMax.y:F2}) pos=({rect.anchoredPosition.x:F0},{rect.anchoredPosition.y:F0}) size=({rect.rect.width:F0}x{rect.rect.height:F0})");
                var img = child.GetComponent<Image>();
                if (img) line.Append($" IMG[{(img.sprite ? img.sprite.name : "none")} {img.type} {img.color}]");
                var raw = child.GetComponent<RawImage>();
                if (raw) line.Append($" RAW[{(raw.texture ? raw.texture.name : "none")}]");
                var txt = child.GetComponent<Text>();
                if (txt) line.Append($" TXT[\"{txt.text.Replace("\n", "|")}\" {txt.fontSize} best={txt.resizeTextForBestFit} {txt.color}]");
                var btn = child.GetComponent<Button>();
                if (btn) line.Append($" BTN[{btn.transition}]");
                if (child.GetComponent<InputField>()) line.Append(" INPUT");
                sb.AppendLine(line.ToString());
                Walk(child, depth + 1, sb);
            }
        }
    }
}
