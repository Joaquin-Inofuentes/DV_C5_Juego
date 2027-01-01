using System.Collections.Generic;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// La cara de cada personaje que habla, dibujada por codigo. Para usar otra (mods): un sprite en
    /// Resources/Portraits con el nombre del personaje.
    /// </summary>
    public static class Portraits
    {
        private const int Size = 128;
        private static readonly Dictionary<string, Sprite> Made = new Dictionary<string, Sprite>();

        private enum Wear { Nothing, Helmet, Beret, Cap, Headset, Hood }

        private readonly struct Look
        {
            public readonly Color Skin, Hair, Clothes, Gear, Back;
            public readonly Wear Wear;
            public readonly bool Glasses, Long, Beard;

            public Look(int skin, int hair, int clothes, int gear, int back, Wear wear, bool glasses = false, bool longHair = false, bool beard = false)
            {
                Skin = Rgb(skin); Hair = Rgb(hair); Clothes = Rgb(clothes); Gear = Rgb(gear); Back = Rgb(back);
                Wear = wear; Glasses = glasses; Long = longHair; Beard = beard;
            }

            private static Color Rgb(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        }

        private static readonly Dictionary<string, Look> Cast = new Dictionary<string, Look>
        {
            { "SARGENTO VEGA", new Look(0xc68863, 0x3a2a20, 0x4f6b3a, 0x3d5230, 0x7a3b2e, Wear.Helmet, beard: true) },
            { "CABO LUNA", new Look(0xf1c7a1, 0x8a4b22, 0x4f6b3a, 0x2f5d8a, 0x2b4a63, Wear.Cap, longHair: true) },
            { "DRA. IBARRA", new Look(0xe0ac84, 0x1d1a22, 0xeef2f4, 0x2aa39a, 0x1f6f6a, Wear.Nothing, glasses: true, longHair: true) },
            { "SOFÍA", new Look(0xf6d2b0, 0xd9a441, 0xd86a8a, 0xd86a8a, 0x6d4b9c, Wear.Nothing, longHair: true) },
            { "MORA", new Look(0x8d5a3b, 0x16120f, 0x33507a, 0x222a36, 0x2d5a3d, Wear.Headset) },
            { "CENTRAL", new Look(0xd9b99b, 0x707782, 0x2c3340, 0xd9a441, 0x1c2433, Wear.Headset, glasses: true) },
        };

        public static Sprite Of(string who)
        {
            if (string.IsNullOrEmpty(who)) return null;
            if (Made.TryGetValue(who, out Sprite sprite) && sprite != null) return sprite;
            sprite = Resources.Load<Sprite>("Portraits/" + who);
            if (sprite == null) sprite = Draw(Cast.TryGetValue(who, out Look look) ? look : Stranger(who));
            return Made[who] = sprite;
        }

        /// <summary>Quien no esta en el reparto recibe siempre la misma cara, sacada de su nombre.</summary>
        private static Look Stranger(string who)
        {
            int seed = 0;
            foreach (char ch in who) seed = seed * 31 + ch;
            var random = new System.Random(seed);
            int[] skins = { 0xf1c7a1, 0xc68863, 0x8d5a3b, 0xe0ac84 }, hairs = { 0x16120f, 0x3a2a20, 0x8a4b22, 0x9aa0a8 }, clothes = { 0x4f6b3a, 0x33507a, 0x6a3f4f, 0x555a62 };
            int coat = clothes[random.Next(4)];
            return new Look(skins[random.Next(4)], hairs[random.Next(4)], coat, coat, 0x303848, (Wear)random.Next(6), random.Next(4) == 0, random.Next(2) == 0, random.Next(3) == 0);
        }

        private static Sprite Draw(Look look)
        {
            var pixels = new Color[Size * Size];
            Color ink = new Color(0.08f, 0.08f, 0.1f);
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++)
                {
                    float x = (px + 0.5f) / Size * 2f - 1f, y = (py + 0.5f) / Size * 2f - 1f;
                    Color c = Color.Lerp(look.Back * 0.6f, look.Back * 1.25f, (y + 1f) / 2f);
                    bool Oval(float cx, float cy, float rx, float ry) { float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy <= 1f; }
                    if (look.Long && Oval(0f, -0.05f, 0.6f, 0.68f)) c = look.Hair;
                    if (look.Wear == Wear.Hood && Oval(0f, 0.08f, 0.68f, 0.74f)) c = look.Gear;
                    if (Oval(0f, -1.05f, 0.82f, 0.62f)) c = look.Clothes;                               // hombros
                    if (Mathf.Abs(x) < 0.17f && y < -0.3f && y > -0.62f) c = look.Skin * 0.85f;          // cuello
                    if (Oval(0f, 0.02f, 0.45f, 0.53f)) c = look.Skin;                                     // cara
                    if (look.Beard && Oval(0f, -0.26f, 0.37f, 0.27f) && y < -0.18f) c = look.Hair;
                    if (Oval(0f, 0.3f, 0.48f, 0.34f) && y > 0.3f + 0.06f * Mathf.Sin(x * 9f)) c = look.Hair; // flequillo
                    if (Oval(-0.17f, 0.05f, 0.065f, 0.085f) || Oval(0.17f, 0.05f, 0.065f, 0.085f)) c = ink;
                    if (Mathf.Abs(Mathf.Abs(x) - 0.17f) < 0.11f && Mathf.Abs(y - 0.19f - (Mathf.Abs(x) - 0.17f) * 0.15f) < 0.025f) c = ink; // cejas
                    if (Mathf.Abs(x) < 0.14f && Mathf.Abs(y + 0.25f - x * x) < 0.028f) c = ink;           // boca
                    if (look.Glasses)
                        for (int s = -1; s <= 1; s += 2)
                        {
                            if (Oval(s * 0.17f, 0.05f, 0.155f, 0.14f) && !Oval(s * 0.17f, 0.05f, 0.12f, 0.105f)) c = ink;
                            if (Mathf.Abs(x) < 0.03f && Mathf.Abs(y - 0.07f) < 0.018f) c = ink;
                        }
                    switch (look.Wear)
                    {
                        case Wear.Helmet:
                            if (Oval(0f, 0.3f, 0.56f, 0.46f) && y > 0.28f) c = look.Gear;
                            if (Mathf.Abs(x) < 0.6f && Mathf.Abs(y - 0.29f) < 0.05f) c = look.Gear * 0.7f;
                            break;
                        case Wear.Cap:
                            if (Oval(0f, 0.36f, 0.48f, 0.34f) && y > 0.34f) c = look.Gear;
                            if (x > -0.05f && x < 0.66f && Mathf.Abs(y - 0.36f) < 0.045f) c = look.Gear * 0.75f;
                            break;
                        case Wear.Beret:
                            if (Oval(0.08f, 0.47f, 0.55f, 0.2f)) c = look.Gear;
                            break;
                        case Wear.Headset:
                            if (Oval(0f, 0.08f, 0.58f, 0.62f) && !Oval(0f, 0.08f, 0.5f, 0.55f) && y > 0.08f) c = look.Gear;
                            if (Oval(-0.5f, 0.02f, 0.13f, 0.18f) || Oval(0.5f, 0.02f, 0.13f, 0.18f)) c = look.Gear;
                            if (x > -0.52f && x < -0.14f && Mathf.Abs(y + 0.33f + x * 0.35f - 0.14f * 0.35f) < 0.03f) c = ink;
                            break;
                    }
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) > 0.94f) c = new Color(0.95f, 0.75f, 0.25f);   // marco
                    c.a = 1f;
                    pixels[py * Size + px] = c;
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }
    }
}
