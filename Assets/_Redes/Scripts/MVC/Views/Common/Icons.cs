using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    public enum Icon
    {
        Flag, House, Hand, Down, Up, Medkit, Turret, Mine, Trap, Coin, Eye, Bolt, Heart, Skull, Clock, Check, Knife,
        Pill, Syringe, Target, Can, Star, Soldier, Door, Moon, Fist, Car, Drop
    }

    /// <summary>
    /// Los iconos del juego, dibujados por codigo en blanco (se tinen al usarlos). Para cambiarlos sin tocar codigo
    /// (mods): poner un sprite con el mismo nombre en Resources/Icons.
    /// </summary>
    public static class Icons
    {
        private const int Size = 64, Over = 3;
        private static readonly Dictionary<Icon, Sprite> Made = new Dictionary<Icon, Sprite>();

        private delegate bool Shape(Vector2 p);   // en una grilla de 32 x 32, con la y hacia arriba

        public static Sprite Of(Icon icon)
        {
            if (Made.TryGetValue(icon, out Sprite sprite) && sprite != null) return sprite;
            sprite = Resources.Load<Sprite>("Icons/" + icon);
            if (sprite == null) sprite = Draw(Shapes(icon));
            return Made[icon] = sprite;
        }

        /// <summary>Un icono listo para poner en un lienzo.</summary>
        public static Image Make(Transform parent, Icon icon, Color color, float size)
        {
            var image = new GameObject(icon.ToString(), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = Of(icon);
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        private static Sprite Draw(Shape shape)
        {
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int inside = 0;
                    for (int i = 0; i < Over; i++)
                        for (int j = 0; j < Over; j++)
                            if (shape(new Vector2((x + (i + 0.5f) / Over) * 32f / Size, (y + (j + 0.5f) / Over) * 32f / Size))) inside++;
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(inside * 255 / (Over * Over)));
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        // ---------------------------------------------------------------- figuras

        private static Shape Box(float x, float y, float w, float h) => p => p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;
        private static Shape Disc(float x, float y, float r) => p => (p - new Vector2(x, y)).sqrMagnitude <= r * r;
        private static Shape Ring(float x, float y, float r, float t) => p => { float d = (p - new Vector2(x, y)).magnitude; return d <= r && d >= r - t; };
        private static Shape Any(params Shape[] all) => p => { foreach (Shape s in all) if (s(p)) return true; return false; };
        private static Shape Cut(Shape from, Shape hole) => p => from(p) && !hole(p);

        private static Shape Poly(params float[] xy) => p =>
        {
            bool inside = false;
            for (int i = 0, j = xy.Length - 2; i < xy.Length; j = i, i += 2)
                if (xy[i + 1] > p.y != xy[j + 1] > p.y && p.x < (xy[j] - xy[i]) * (p.y - xy[i + 1]) / (xy[j + 1] - xy[i + 1]) + xy[i]) inside = !inside;
            return inside;
        };

        private static Shape Line(float ax, float ay, float bx, float by, float t) => p =>
        {
            Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by) - a;
            float k = Mathf.Clamp01(Vector2.Dot(p - a, b) / Mathf.Max(0.001f, b.sqrMagnitude));
            return (p - a - b * k).sqrMagnitude <= t * t / 4f;
        };

        private static Shape Shapes(Icon icon)
        {
            switch (icon)
            {
                case Icon.Flag: return Any(Box(6, 2, 3, 28), Poly(9, 29, 29, 26, 22, 21, 29, 15, 9, 15), Box(3, 2, 9, 3));
                case Icon.House: return Cut(Any(Poly(2, 16, 16, 30, 30, 16), Box(6, 2, 20, 16)), Box(13, 2, 6, 9));
                case Icon.Hand: return Any(Box(9, 4, 15, 13), Box(9, 14, 3, 12), Box(13, 14, 3, 15), Box(17, 14, 3, 14), Box(21, 14, 3, 11), Line(9, 10, 4, 18, 4));
                case Icon.Down: return Any(Box(11, 14, 10, 17), Poly(3, 16, 29, 16, 16, 2));
                case Icon.Up: return Any(Box(11, 1, 10, 17), Poly(3, 16, 29, 16, 16, 30));
                case Icon.Medkit: return Cut(Any(Box(3, 4, 26, 21), Box(11, 25, 10, 4)), Any(Box(13.5f, 8, 5, 13), Box(9.5f, 12, 13, 5)));
                case Icon.Turret: return Any(Disc(13, 19, 7), Box(15, 18, 15, 4), Box(11, 8, 4, 8), Line(13, 10, 5, 2, 3), Line(13, 10, 21, 2, 3), Line(13, 10, 13, 2, 3));
                case Icon.Mine: return Any(Disc(16, 14, 9), Box(14, 22, 4, 6), Line(16, 14, 4, 26, 2.5f), Line(16, 14, 28, 26, 2.5f), Line(16, 14, 3, 12, 2.5f), Line(16, 14, 29, 12, 2.5f), Box(5, 2, 22, 4));
                case Icon.Trap: return Any(Box(3, 12, 26, 4), Poly(4, 16, 7, 27, 10, 16), Poly(11, 16, 14, 27, 17, 16), Poly(18, 16, 21, 27, 24, 16), Poly(24, 16, 27, 25, 29, 16), Poly(7, 12, 10, 3, 13, 12), Poly(19, 12, 22, 3, 25, 12));
                case Icon.Coin: return Any(Ring(16, 16, 14, 4), Box(13.5f, 9, 5, 14));
                case Icon.Eye: return Any(Cut(p => (p - new Vector2(16, 6)).sqrMagnitude < 340 && (p - new Vector2(16, 26)).sqrMagnitude < 340, Disc(16, 16, 6.5f)), Disc(16, 16, 3.5f), Line(4, 3, 28, 29, 3.5f));
                case Icon.Bolt: return Poly(19, 31, 6, 14, 14, 14, 11, 1, 26, 19, 17, 19);
                case Icon.Heart: return Any(Disc(10, 20, 8), Disc(22, 20, 8), Poly(2.6f, 17, 29.4f, 17, 16, 3));
                case Icon.Skull: return Cut(Any(Disc(16, 19, 12), Box(10, 3, 12, 10)), Any(Disc(11, 18, 3.5f), Disc(21, 18, 3.5f), Box(13, 3, 1.5f, 6), Box(17.5f, 3, 1.5f, 6)));
                case Icon.Clock: return Any(Ring(16, 16, 14, 3.5f), Box(14.5f, 15, 3, 10), Box(15, 14.5f, 9, 3));
                case Icon.Check: return Any(Line(5, 17, 13, 8, 6), Line(13, 8, 27, 24, 6));
                case Icon.Knife: return Any(Poly(29, 30, 11, 16, 16, 11, 27, 20), Line(8, 16, 17, 7, 3), Line(11, 11, 4, 4, 5));
                case Icon.Pill: return Cut(Line(9, 9, 23, 23, 13), Line(12, 20, 20, 12, 2));
                case Icon.Syringe: return Any(Line(9, 9, 21, 21, 8), Line(21, 21, 29, 29, 2), Line(9, 9, 4, 4, 2.5f), Line(2, 8, 8, 2, 3), Line(16, 27, 27, 16, 2.5f));
                case Icon.Target: return Any(Ring(16, 16, 12, 3), Box(14.5f, 22, 3, 9), Box(14.5f, 1, 3, 9), Box(1, 14.5f, 9, 3), Box(22, 14.5f, 9, 3), Disc(16, 16, 2.5f));
                case Icon.Can: return Any(Cut(Box(6, 3, 18, 22), Any(Line(9, 7, 21, 19, 2.5f), Line(21, 7, 9, 19, 2.5f))), Box(9, 25, 9, 4), Line(20, 25, 27, 29, 3));
                case Icon.Star: return Poly(16, 31, 20, 20, 31, 20, 22, 13, 26, 2, 16, 9, 6, 2, 10, 13, 1, 20, 12, 20);
                case Icon.Soldier: return Any(Disc(16, 21, 8), Box(5, 19, 22, 3), Poly(4, 2, 8, 13, 24, 13, 28, 2));
                case Icon.Door: return Any(Cut(Box(6, 2, 20, 28), Box(9, 2, 14, 25)), Disc(20, 14, 2));
                case Icon.Moon: return Cut(Disc(15, 16, 13), Disc(22, 20, 11));
                case Icon.Fist: return Any(Box(7, 8, 19, 14), Disc(10, 22, 3.5f), Disc(15, 23, 3.5f), Disc(20, 23, 3.5f), Disc(24.5f, 21, 3), Box(10, 2, 12, 7));
                case Icon.Car: return Cut(Any(Box(2, 9, 28, 9), Poly(8, 18, 11, 26, 22, 26, 26, 18), Disc(9, 9, 4.5f), Disc(23, 9, 4.5f)), Any(Disc(9, 9, 2), Disc(23, 9, 2)));
                default: return Any(Disc(16, 11, 9), Poly(7.6f, 14, 16, 30, 24.4f, 14));
            }
        }
    }
}
