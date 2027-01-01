using System.Collections.Generic;
using UnityEngine;

namespace Redes.Maps
{
    public enum MapHazard { None, Ice, Lava, Acid, Wind, Barrels, Geysers, Blizzard }

    public struct MapBlock
    {
        public float X, Z, W, D, H;
        public Color Color;
        public bool Round;
    }

    public class MapTheme
    {
        public string Name;
        public Color Floor, Detail, Wall, PropA, PropB;
        public MapHazard Hazard;
        public bool Round;   // los obstaculos son redondos (troncos, tanques, columnas)
    }

    /// <summary>
    /// 54 mapas armados por codigo: 9 ambientes por 6 trazados. La semilla es el numero del mapa, asi todos los equipos
    /// construyen exactamente el mismo sin mandar nada por la red.
    /// </summary>
    public static class MapCatalog
    {
        public const int First = 7, Themes = 9, Layouts = 6, Total = Themes * Layouts;
        public const int Last = First + Total - 1;

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        private static readonly MapTheme[] All =
        {
            new MapTheme { Name = "CEMENTERIO", Floor = Rgb(100, 142, 112), Detail = Rgb(100, 142, 112), Wall = Rgb(58, 58, 66), PropA = Rgb(150, 150, 160), PropB = Rgb(92, 74, 58), Hazard = MapHazard.None },
            new MapTheme { Name = "HOSPITAL", Floor = Rgb(196, 204, 200), Detail = Rgb(178, 190, 188), Wall = Rgb(110, 150, 146), PropA = Rgb(240, 240, 236), PropB = Rgb(90, 160, 190), Hazard = MapHazard.Acid },
            new MapTheme { Name = "MUELLES", Floor = Rgb(120, 112, 100), Detail = Rgb(106, 98, 88), Wall = Rgb(40, 70, 96), PropA = Rgb(180, 70, 50), PropB = Rgb(60, 110, 150), Hazard = MapHazard.Barrels },
            new MapTheme { Name = "BOSQUE", Floor = Rgb(158, 206, 118), Detail = Rgb(126, 200, 120), Wall = Rgb(60, 76, 44), PropA = Rgb(52, 110, 62), PropB = Rgb(122, 92, 62), Hazard = MapHazard.None, Round = true },
            new MapTheme { Name = "FÁBRICA", Floor = Rgb(94, 92, 94), Detail = Rgb(82, 80, 84), Wall = Rgb(120, 70, 42), PropA = Rgb(210, 165, 45), PropB = Rgb(110, 120, 132), Hazard = MapHazard.Geysers, Round = true },
            new MapTheme { Name = "CLOACAS", Floor = Rgb(70, 84, 74), Detail = Rgb(60, 72, 66), Wall = Rgb(48, 56, 50), PropA = Rgb(110, 124, 110), PropB = Rgb(150, 110, 70), Hazard = MapHazard.Acid, Round = true },
            new MapTheme { Name = "NEVADA", Floor = Rgb(216, 228, 238), Detail = Rgb(198, 214, 230), Wall = Rgb(120, 140, 168), PropA = Rgb(146, 190, 220), PropB = Rgb(120, 86, 60), Hazard = MapHazard.Blizzard },
            new MapTheme { Name = "REFINERÍA", Floor = Rgb(116, 98, 78), Detail = Rgb(104, 86, 68), Wall = Rgb(66, 46, 40), PropA = Rgb(190, 190, 176), PropB = Rgb(170, 60, 40), Hazard = MapHazard.Lava, Round = true },
            // Ambiente de luces: de noche, solo se ve bien donde cae la luz.
            new MapTheme { Name = "NOCHE DE FAROLES", Floor = Rgb(120, 128, 160), Detail = Rgb(88, 96, 140), Wall = Rgb(128, 98, 142), PropA = Rgb(194, 168, 240), PropB = Rgb(96, 190, 184), Hazard = MapHazard.None }
        };

        private static readonly string[] LayoutNames = { "PLAZA", "AVENIDAS", "CRUCE", "LABERINTO", "ANILLO", "AFUERAS" };

        public static bool Is(int id) => id >= First && id <= Last;
        public static bool IsNight(int id) => Is(id) && (id - First) / Layouts == 8;
        public static MapTheme Theme(int id) => All[(id - First) / Layouts % Themes];
        private static int Layout(int id) => (id - First) % Layouts;
        public static string Name(int id) => Theme(id).Name + " " + LayoutNames[Layout(id)];

        public static MapHazard HazardOf(int id) => Is(id) ? Theme(id).Hazard : MapHazard.None;

        /// <summary>Lugares que tienen que quedar libres: apariciones, centro de mando y puntos de los puzzles.</summary>
        private static readonly Vector2[] Keep =
        {
            new Vector2(-17f, -12f), new Vector2(17f, 12f), new Vector2(-17f, 12f), new Vector2(17f, -12f),
            new Vector2(-18.5f, 0f), new Vector2(18.5f, 0f), new Vector2(-6f, -13f), new Vector2(6f, 13f),
            new Vector2(-13f, 8f), new Vector2(13f, 9f), new Vector2(2f, -11f), new Vector2(13f, -8f), new Vector2(-13f, -8f), new Vector2(0f, 12f)
        };

        private static readonly Vector2[] WarKeep =
        {
            new Vector2(0f, -10f), new Vector2(0f, 0f), new Vector2(0f, 10f), new Vector2(-19.5f, 0f), new Vector2(19.5f, 0f),
            new Vector2(-14f, 0f), new Vector2(14f, 0f), new Vector2(14f, -5f), new Vector2(14f, 5f)
        };

        private static bool Fits(List<MapBlock> blocks, float x, float z, float w, float d, float gap)
        {
            bool war = Redes.Core.MatchSetup.War;   // en guerra se arma chico y se estira despues, igual que las bases
            if (Mathf.Abs(x) + w / 2f > (war ? 20.5f : MapDefs.HalfX - 1.5f) || Mathf.Abs(z) + d / 2f > (war ? 15.5f : MapDefs.HalfZ - 1.5f)) return false;
            foreach (Vector2 k in Keep)
                if (Mathf.Abs(k.x - x) < w / 2f + 1.6f && Mathf.Abs(k.y - z) < d / 2f + 1.6f) return false;
            // En la historia del RTS quedan libres los circulos a tomar, las bases y las torres.
            if (Redes.Core.MatchSetup.Active == Redes.Core.Mode.Rts && Redes.Core.MatchSetup.RtsLevel > 0)
                foreach (Vector2 k in WarKeep)
                    if (Mathf.Abs(k.x - x) < w / 2f + 2.4f && Mathf.Abs(k.y - z) < d / 2f + 2.4f) return false;
            foreach (MapBlock b in blocks)
                if (Mathf.Abs(b.X - x) < (b.W + w) / 2f + gap && Mathf.Abs(b.Z - z) < (b.D + d) / 2f + gap) return false;
            return true;
        }

        public static readonly Vector2[] Lanes =
        {
            new Vector2(-11f, 0f), new Vector2(11f, 0f), new Vector2(-5f, 5.5f), new Vector2(5f, -5.5f),
            new Vector2(-9f, -4.5f), new Vector2(9f, 4.5f), new Vector2(0f, -4f), new Vector2(0f, 4f), new Vector2(-15f, 5f), new Vector2(15f, -5f)
        };

        public static List<MapBlock> Blocks(int id)
        {
            var blocks = new List<MapBlock>();
            if (!Is(id)) return blocks;
            var random = new System.Random(id * 7919 + 13);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            MapTheme theme = Theme(id);

            bool war = Redes.Core.MatchSetup.War;
            float spreadX = war ? 1f : MapDefs.ScaleX, spreadZ = war ? 1f : MapDefs.ScaleZ;

            void Add(float x, float z, float w, float d, bool alt, float gap = 2.2f)
            {
                x *= spreadX;
                z *= spreadZ;
                if (!Fits(blocks, x, z, w, d, gap)) return;
                blocks.Add(new MapBlock { X = x, Z = z, W = w, D = d, H = Next(1.3f, 2.6f), Color = alt ? theme.PropB : theme.PropA, Round = theme.Round && Mathf.Abs(w - d) < 0.6f });
            }

            switch (Layout(id))
            {
                case 0:   // plaza: monumento y cuatro manzanas
                    float c = Next(3f, 5f);
                    Add(0f, 0f, c, c, false);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2) Add(sx * Next(8f, 11f), sz * Next(4f, 6f), Next(3f, 5f), Next(2f, 4f), true);
                    break;
                case 1:   // avenidas: hileras con huecos
                    for (int row = -1; row <= 1; row += 1)
                        for (float x = -14f; x <= 14f; x += 9.5f) Add(x + Next(-1.5f, 1.5f), row * 7f, Next(4f, 6.5f), 1.6f, row == 0);
                    break;
                case 2:   // cruce: muros en cruz abiertos en el medio
                    for (int s = -1; s <= 1; s += 2) { Add(s * 8f, 0f, Next(6f, 8f), 1.5f, false); Add(0f, s * 7f, 1.5f, Next(4f, 6f), false); }
                    for (int i = 0; i < 6; i++) Add(Next(-17f, 17f), Next(-12f, 12f), 2.2f, 2.2f, true);
                    break;
                case 3 when !war:   // laberinto de verdad: pasillos con vueltas y algunos atajos
                    Maze(blocks, random, theme);
                    break;
                case 3:
                    for (int gx = -3; gx <= 3; gx++)
                        for (int gz = -2; gz <= 2; gz++)
                        {
                            if (random.NextDouble() < 0.35) continue;
                            bool flat = random.NextDouble() < 0.5;
                            Add(gx * 5.6f, gz * 5.4f, flat ? 3.6f : 1.3f, flat ? 1.3f : 3.6f, (gx + gz) % 2 == 0, 1.5f);
                        }
                    break;
                case 4:   // anillo alrededor del centro
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * Mathf.PI / 5f + Next(0f, 0.2f);
                        Add(Mathf.Cos(a) * 10f, Mathf.Sin(a) * 7.5f, Next(2f, 3f), Next(2f, 3f), i % 2 == 0, 1.5f);
                    }
                    Add(0f, 0f, 2.5f, 2.5f, false);
                    break;
                default:   // afueras: cosas sueltas
                    for (int i = 0; i < 40 && blocks.Count < 14; i++) Add(Next(-18f, 18f), Next(-13f, 13f), Next(1.6f, 4f), Next(1.6f, 4f), i % 2 == 0, 2.6f);
                    break;
            }
            // Contra la horda se agregan tabiques que parten el campo en calles: mas caminos para rodear y huir.
            if (Redes.Core.MatchSetup.Zombies && Layout(id) != 3)
            {
                foreach (Vector2 at in Lanes)
                {
                    bool upright = Mathf.Abs(at.x) > Mathf.Abs(at.y);
                    Add(at.x, at.y, upright ? 1.1f : 3.8f, upright ? 3.8f : 1.1f, true, 2.4f);
                }
            }
            // En guerra el mapa es mas grande: los mismos obstaculos, separados, dejan mas caminos.
            if (war)
                for (int n = 0; n < blocks.Count; n++)
                {
                    MapBlock b = blocks[n];
                    b.X *= MapDefs.ScaleX; b.Z *= MapDefs.ScaleZ;
                    blocks[n] = b;
                }
            return blocks;
        }

        /// <summary>
        /// Laberinto por celdas: se excava un camino que las une a todas (asi nunca queda un rincon cerrado) y despues
        /// se sacan mas paredes para que haya atajos y los bots y la horda no se traben.
        /// </summary>
        private static void Maze(List<MapBlock> blocks, System.Random random, MapTheme theme)
        {
            const int cols = 6, rows = 4;
            float w = (MapDefs.HalfX - 2f) * 2f / cols, h = (MapDefs.HalfZ - 2f) * 2f / rows;
            var seen = new bool[cols, rows];
            var open = new HashSet<int>();   // pared abierta: celda * 2 (+0 derecha, +1 arriba)
            var path = new Stack<Vector2Int>();
            path.Push(Vector2Int.zero);
            seen[0, 0] = true;
            Vector2Int[] ways = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (path.Count > 0)
            {
                Vector2Int cell = path.Peek();
                var free = new List<Vector2Int>();
                foreach (Vector2Int way in ways)
                {
                    Vector2Int n = cell + way;
                    if (n.x >= 0 && n.x < cols && n.y >= 0 && n.y < rows && !seen[n.x, n.y]) free.Add(n);
                }
                if (free.Count == 0) { path.Pop(); continue; }
                Vector2Int next = free[random.Next(free.Count)], low = Vector2Int.Min(cell, next);
                open.Add((low.y * cols + low.x) * 2 + (cell.x == next.x ? 1 : 0));
                seen[next.x, next.y] = true;
                path.Push(next);
            }
            for (int x = 0; x < cols; x++)
                for (int y = 0; y < rows; y++)
                    for (int side = 0; side < 2; side++)
                    {
                        if (side == 0 ? x == cols - 1 : y == rows - 1) continue;
                        if (open.Contains((y * cols + x) * 2 + side) || random.NextDouble() < 0.3) continue;
                        float cx = -MapDefs.HalfX + 2f + w * (x + (side == 0 ? 1f : 0.5f)), cz = -MapDefs.HalfZ + 2f + h * (y + (side == 0 ? 0.5f : 1f));
                        // Un poco mas cortas que la celda: las esquinas quedan abiertas para doblar.
                        float bw = side == 0 ? 1.1f : w - 2.2f, bd = side == 0 ? h - 2.2f : 1.1f;
                        bool keep = false;
                        foreach (Vector2 k in Keep)
                            if (Mathf.Abs(k.x - cx) < bw / 2f + 1.6f && Mathf.Abs(k.y - cz) < bd / 2f + 1.6f) keep = true;
                        if (!keep) blocks.Add(new MapBlock { X = cx, Z = cz, W = bw, D = bd, H = 1.9f, Color = (x + y) % 2 == 0 ? theme.PropB : theme.PropA });
                    }
        }

        private static Color Soft(Color c) => Redes.Art.Pastel.Of(Redes.Art.Pastel.Nearest(c));

        private static readonly Dictionary<int, Texture2D> Pictures = new Dictionary<int, Texture2D>();

        /// <summary>Miniatura para el selector: el mapa visto desde arriba.</summary>
        public static Texture2D Picture(int id)
        {
            if (Pictures.TryGetValue(id, out Texture2D made) && made != null) return made;
            const int w = 96, h = 54;
            MapTheme theme = Theme(id);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = Soft(x < 3 || y < 3 || x >= w - 3 || y >= h - 3 ? theme.Wall : (x / 8 + y / 8) % 2 == 0 ? theme.Floor : theme.Detail);
            foreach (MapBlock b in Blocks(id))
            {
                int x0 = (int)((b.X - b.W / 2f + MapDefs.HalfX) / (MapDefs.HalfX * 2f) * w), x1 = (int)((b.X + b.W / 2f + MapDefs.HalfX) / (MapDefs.HalfX * 2f) * w);
                int y0 = (int)((b.Z - b.D / 2f + MapDefs.HalfZ) / (MapDefs.HalfZ * 2f) * h), y1 = (int)((b.Z + b.D / 2f + MapDefs.HalfZ) / (MapDefs.HalfZ * 2f) * h);
                for (int y = Mathf.Max(0, y0); y <= y1 && y < h; y++)
                    for (int x = Mathf.Max(0, x0); x <= x1 && x < w; x++) pixels[y * w + x] = Soft(y == y1 ? Color.Lerp(b.Color, Color.white, 0.3f) : b.Color);
            }
            var texture = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Point };
            texture.SetPixels(pixels);
            texture.Apply();
            return Pictures[id] = texture;
        }
    }
}
