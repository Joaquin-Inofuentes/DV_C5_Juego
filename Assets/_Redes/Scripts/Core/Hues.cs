using UnityEngine;

namespace Redes.Core
{
    /// <summary>El color propio de cada persona: se elige al entrar, pinta brazos y cabeza y le da nombre.</summary>
    public static class Hues
    {
        public static readonly string[] Names = { "AMARILLO", "AZUL", "ROJO", "VERDE", "VIOLETA", "CELESTE", "NARANJA", "BLANCO" };
        private static readonly Color[] Colors =
        {
            new Color(1f, 0.92f, 0f), new Color(0.05f, 0.3f, 1f), new Color(1f, 0.04f, 0.02f), new Color(0.05f, 0.85f, 0.1f),
            new Color(0.75f, 0.1f, 1f), new Color(0f, 0.95f, 1f), new Color(1f, 0.45f, 0f), new Color(0.97f, 0.97f, 0.97f)
        };

        public static int Count => Names.Length;
        public static Color Of(int index) => Colors[((index % Count) + Count) % Count];

        /// <summary>El elegido en este equipo (0..7).</summary>
        public static int Saved
        {
            get
            {
                if (int.TryParse(RedesLog.ReadArgument("-color") ?? "", out int forced)) return Mathf.Clamp(forced, 0, Count - 1);
                return Mathf.Clamp(PlayerPrefs.GetInt("hue", 0), 0, Count - 1);
            }
            set { PlayerPrefs.SetInt("hue", value); PlayerPrefs.Save(); }
        }

        public static bool IsName(string value) => System.Array.IndexOf(Names, value) >= 0;
    }
}
