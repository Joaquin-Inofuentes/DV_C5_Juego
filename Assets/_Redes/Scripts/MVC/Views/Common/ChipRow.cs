using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    public readonly struct Chip
    {
        public readonly Icon Icon;
        public readonly string Value;
        public readonly Color Color;
        public Chip(Icon icon, string value = "", Color? color = null) { Icon = icon; Value = value; Color = color ?? Color.white; }
    }

    /// <summary>Una fila de fichas "icono + numero": asi el juego informa sin frases.</summary>
    public class ChipRow : MonoBehaviour
    {
        private sealed class Cell { public GameObject Root; public Image Plate, Picture; public Text Value; }
        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<Chip> _shown = new List<Chip>();
        private float _size;
        private Vector2 _anchor;

        public RectTransform Rect => (RectTransform)transform;

        public static ChipRow Make(Transform parent, string name, float size, Vector2 anchor, Vector2 position)
        {
            var row = new GameObject(name, typeof(RectTransform)).AddComponent<ChipRow>();
            row.transform.SetParent(parent, false);
            row._size = size;
            row.Place(anchor, position);
            return row;
        }

        public void Place(Vector2 anchor, Vector2 position)
        {
            if (anchor != _anchor || Rect.anchoredPosition != position) { _anchor = anchor; _shown.Clear(); }
            Rect.anchorMin = Rect.anchorMax = Rect.pivot = anchor;
            Rect.anchoredPosition = position;
        }

        public void Show(IReadOnlyList<Chip> chips)
        {
            if (Same(chips)) return;
            _shown.Clear();
            for (int i = 0; i < chips.Count; i++) _shown.Add(chips[i]);
            while (_cells.Count < chips.Count) _cells.Add(Build());

            float x = 0f;
            for (int i = 0; i < _cells.Count; i++)
            {
                Cell cell = _cells[i];
                cell.Root.SetActive(i < chips.Count);
                if (i >= chips.Count) continue;
                Chip chip = chips[i];
                cell.Picture.sprite = Icons.Of(chip.Icon);
                cell.Picture.color = chip.Color;
                cell.Value.text = chip.Value;
                cell.Value.color = chip.Color;
                float width = _size + 8f + (string.IsNullOrEmpty(chip.Value) ? 0f : cell.Value.preferredWidth + 6f);
                var rect = (RectTransform)cell.Root.transform;
                rect.sizeDelta = new Vector2(width, _size + 6f);
                rect.anchoredPosition = new Vector2(x, 0f);
                x += width + 5f;
            }
            Rect.sizeDelta = new Vector2(Mathf.Max(0f, x - 5f), _size + 6f);
        }

        private bool Same(IReadOnlyList<Chip> chips)
        {
            if (chips.Count != _shown.Count) return false;
            for (int i = 0; i < chips.Count; i++)
                if (chips[i].Icon != _shown[i].Icon || chips[i].Value != _shown[i].Value || chips[i].Color != _shown[i].Color) return false;
            return true;
        }

        private Cell Build()
        {
            var cell = new Cell { Root = new GameObject("Chip", typeof(Image)) };
            cell.Plate = cell.Root.GetComponent<Image>();
            cell.Plate.color = new Color(0f, 0f, 0f, 0.55f);
            cell.Plate.raycastTarget = false;
            var rect = cell.Plate.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            cell.Picture = Icons.Make(rect, Icon.Star, Color.white, _size - 2f);
            var picture = cell.Picture.rectTransform;
            picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(0f, 0.5f);
            picture.anchoredPosition = new Vector2(4f, 0f);
            cell.Value = new GameObject("Value", typeof(Text)).GetComponent<Text>();
            cell.Value.transform.SetParent(rect, false);
            cell.Value.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            cell.Value.fontSize = Mathf.RoundToInt(_size * 0.78f);
            cell.Value.fontStyle = FontStyle.Bold;
            cell.Value.alignment = TextAnchor.MiddleLeft;
            cell.Value.raycastTarget = false;
            cell.Value.horizontalOverflow = HorizontalWrapMode.Overflow;
            cell.Value.verticalOverflow = VerticalWrapMode.Overflow;
            var value = cell.Value.rectTransform;
            value.anchorMin = value.anchorMax = value.pivot = new Vector2(0f, 0.5f);
            value.sizeDelta = new Vector2(10f, _size);
            value.anchoredPosition = new Vector2(_size + 6f, 0f);
            return cell;
        }
    }
}
