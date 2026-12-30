using UnityEngine;

namespace Redes.Art
{
    /// <summary>
    /// La tira de colores (trimsheet) pastel que usa todo el juego: 8 x 4 muestras, cada una con un degradado de
    /// arriba (claro) a abajo (sombra) y un filo de luz. La primera es blanco liso, para las mallas sin UV.
    /// </summary>
    public static class Pastel
    {
        private const int Cols = 8, Rows = 6, CellW = 32, CellH = 64;

        public const int White = 0, Cream = 1, Sand = 2, Tan = 3, Cocoa = 4, Bark = 5, Slate = 6, Navy = 7,
                         Coral = 8, Berry = 9, Peach = 10, Orange = 11, Butter = 12, Lemon = 13, Lime = 14, Leaf = 15,
                         Mint = 16, Teal = 17, Sky = 18, Blue = 19, Periwinkle = 20, Lavender = 21, Pink = 22, Rose = 23,
                         Snow = 24, Ice = 25, Pebble = 26, Stone = 27, Grass = 28, Moss = 29, Plum = 30, Ink = 31,
                         // Pisos: oscuros y apagados, ningun soldado ni objeto usa estos tonos.
                         DeepGreen = 32, DeepTeal = 33, DeepBlue = 34, DeepPlum = 35, DeepBrown = 36, DeepGrey = 37, DeepOlive = 38, DeepSteel = 39,
                         // Solo para soldados: saturados, para que se distingan de cualquier piso.
                         TeamRed = 40, TeamBlue = 41;

        private static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        // Colores de fabrica. Definen que papel cumple cada muestra: Nearest siempre compara contra estos.
        private static readonly Color32[] Defaults =
        {
            C(255,255,255), C(255,240,214), C(240,214,170), C(212,170,128), C(166,122,104), C(128,94,88), C(120,128,160), C(88,96,140),
            C(246,104,112), C(214,82,108), C(255,188,160), C(255,162,100), C(255,214,112), C(255,240,140), C(186,228,120), C(126,200,120),
            C(158,232,200), C(96,190,184), C(140,208,250), C(92,150,242), C(150,164,240), C(194,168,240), C(255,176,214), C(236,128,170),
            C(236,246,255), C(196,226,246), C(206,208,222), C(164,168,192), C(158,206,118), C(100,142,112), C(128,98,142), C(72,70,104),
            C(32,54,44), C(26,50,60), C(30,37,64), C(48,32,56), C(58,40,36), C(42,44,54), C(54,54,34), C(44,60,80),
            C(255,42,42), C(20,140,255)
        };

        private const int FirstGround = DeepGreen;

        // ------------------------------------------------ reemplazo de la paleta, sin tocar codigo

        /// <summary>Tira propia (8 x 6, la muestra 0 abajo a la izquierda). Si existe, se usa en lugar de la generada.</summary>
        public const string TextureResource = "Skins/PastelTrim";
        /// <summary>Tabla de texto con lineas "Nombre=#RRGGBB" para cambiar muestras sueltas.</summary>
        public const string TableResource = "Skins/PastelColors";

        // En el mismo orden que las constantes (se escriben a mano: la compilacion web puede recortar la reflexion).
        private static readonly string[] Names =
        {
            "White", "Cream", "Sand", "Tan", "Cocoa", "Bark", "Slate", "Navy",
            "Coral", "Berry", "Peach", "Orange", "Butter", "Lemon", "Lime", "Leaf",
            "Mint", "Teal", "Sky", "Blue", "Periwinkle", "Lavender", "Pink", "Rose",
            "Snow", "Ice", "Pebble", "Stone", "Grass", "Moss", "Plum", "Ink",
            "DeepGreen", "DeepTeal", "DeepBlue", "DeepPlum", "DeepBrown", "DeepGrey", "DeepOlive", "DeepSteel",
            "TeamRed", "TeamBlue"
        };

        private static Color32[] _swatches;
        /// <summary>Los colores vigentes: los de fabrica mas lo que reemplacen la tira o la tabla de Resources.</summary>
        private static Color32[] Swatches
        {
            get
            {
                if (_swatches != null) return _swatches;
                _swatches = (Color32[])Defaults.Clone();
                var art = Resources.Load<Texture2D>(TextureResource);
                if (art != null && art.isReadable)
                    for (int i = 0; i < _swatches.Length; i++)
                    {
                        Vector2 uv = Uv(i, 0.5f);
                        _swatches[i] = art.GetPixelBilinear(uv.x, uv.y);
                    }
                else if (art != null) Debug.LogWarning("PastelTrim sin Read/Write: miniaturas y ciudad usan los colores de fabrica.");
                var table = Resources.Load<TextAsset>(TableResource);
                if (table != null) Read(table.text, _swatches);
                return _swatches;
            }
        }

        private static void Read(string table, Color32[] into)
        {
            foreach (string line in table.Split('\n'))
            {
                string[] pair = line.Split('=');
                if (pair.Length != 2 || pair[0].TrimStart().StartsWith("//")) continue;
                int swatch = System.Array.IndexOf(Names, pair[0].Trim());
                if (swatch >= 0 && ColorUtility.TryParseHtmlString(pair[1].Trim(), out Color color)) into[swatch] = color;
                else Debug.LogWarning("PastelColors: linea ignorada: " + line.Trim());
            }
        }

        /// <summary>El tono de piso que mas se parece al color del ambiente.</summary>
        public static int Ground(Color theme)
        {
            Color.RGBToHSV(theme, out float hue, out float saturation, out float value);
            if (saturation < 0.12f) return value > 0.6f ? DeepSteel : DeepGrey;
            if (hue < 0.045f || hue > 0.9f) return DeepPlum;
            if (hue < 0.12f) return DeepBrown;
            if (hue < 0.2f) return DeepOlive;
            if (hue < 0.42f) return DeepGreen;
            if (hue < 0.55f) return DeepTeal;
            return hue < 0.72f ? DeepBlue : DeepPlum;
        }

        public static Color Of(int swatch) => Swatches[swatch];

        /// <summary>El pastel que mas se parece a un color cualquiera.</summary>
        public static int Nearest(Color color)
        {
            int best = 0;
            float score = float.MaxValue;
            for (int i = 0; i < FirstGround; i++)
            {
                Color s = Defaults[i];
                float r = color.r - s.r, g = color.g - s.g, b = color.b - s.b;
                float luma = 0.3f * r + 0.59f * g + 0.11f * b;
                float d = 2f * r * r + 3f * g * g + 2f * b * b + 2f * luma * luma;
                if (d < score) { score = d; best = i; }
            }
            return best;
        }

        /// <summary>UV dentro de la muestra; t va de 0 (abajo, sombra) a 1 (arriba, luz).</summary>
        public static Vector2 Uv(int swatch, float t)
        {
            float v = (swatch / Cols + Mathf.Lerp(0.08f, 0.94f, t)) / Rows;
            return new Vector2((swatch % Cols + 0.5f) / Cols, v);
        }

        private static Texture2D _sheet;
        public static Texture2D Sheet
        {
            get
            {
                if (_sheet != null) return _sheet;
                _sheet = Resources.Load<Texture2D>(TextureResource);
                if (_sheet != null) { _sheet.wrapMode = TextureWrapMode.Clamp; return _sheet; }
                _sheet = new Texture2D(Cols * CellW, Rows * CellH, TextureFormat.RGB24, false)
                    { name = "PastelTrim", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var pixels = new Color32[Cols * CellW * Rows * CellH];
                for (int i = 0; i < Swatches.Length; i++)
                    for (int y = 0; y < CellH; y++)
                    {
                        float t = y / (CellH - 1f);
                        Color c = Swatches[i];
                        if (i != White)
                        {
                            // Sombra abajo levemente azulada (no gris), luz calida arriba y un filo claro.
                            c = t < 0.5f ? Color.Lerp(c * new Color(0.76f, 0.73f, 0.86f), c, t * 2f) : Color.Lerp(c, new Color(1f, 0.98f, 0.93f), (t - 0.5f) * 0.36f);
                            if (y >= CellH - 8 && y < CellH - 4) c = Color.Lerp(c, Color.white, 0.3f);
                        }
                        for (int x = 0; x < CellW; x++)
                            pixels[(i / Cols * CellH + y) * Cols * CellW + i % Cols * CellW + x] = c;
                    }
                _sheet.SetPixels32(pixels);
                _sheet.Apply(false, false);
                return _sheet;
            }
        }

        /// <summary>Tabla de 16x16x16 que lleva cualquier color de textura a su pastel (la usa el sombreador de la ciudad).</summary>
        public static Texture2D Lut()
        {
            const int N = 16;
            var lut = new Texture2D(N * N, N, TextureFormat.RGB24, false) { name = "PastelLut", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[N * N * N];
            for (int b = 0; b < N; b++)
                for (int g = 0; g < N; g++)
                    for (int r = 0; r < N; r++)
                    {
                        var c = new Color(r / 15f, g / 15f, b / 15f);
                        // Se aclaran los oscuros: el asfalto y las cajas quedan a tono, no negros.
                        var lifted = new Color(Mathf.Pow(c.r, 0.62f), Mathf.Pow(c.g, 0.62f), Mathf.Pow(c.b, 0.62f));
                        float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                        // Lo casi gris (asfalto, cemento) va a los grises azulados, no a marrones.
                        Color p = max - min < 0.1f ? Swatches[c.grayscale < 0.16f ? Navy : c.grayscale < 0.34f ? Slate : c.grayscale < 0.55f ? Stone : c.grayscale < 0.8f ? Pebble : Snow]
                                                   : (Color)Swatches[Nearest(lifted)];
                        // Conserva parte de la luz original: las texturas no pierden su dibujo.
                        float shade = Mathf.Lerp(1f, 0.55f + 0.7f * lifted.grayscale, max - min < 0.1f ? 0.25f : 0.5f);
                        pixels[g * N * N + b * N + r] = p * Mathf.Min(shade, 1.08f);
                    }
            lut.SetPixels32(pixels);
            lut.Apply(false, true);
            return lut;
        }
    }
}
