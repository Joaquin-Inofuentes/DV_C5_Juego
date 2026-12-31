using UnityEngine;

namespace Redes.Photon
{
    /// <summary>
    /// Toques para soltarse que pide la pantalla de forcejeo (boton o deslizador). El juego cuenta pulsaciones, no
    /// botones mantenidos. La red puede consultar la entrada varias veces y quedarse solo con una, asi que cada toque
    /// se mantiene apretado un instante (y al menos un cuadro) y despues suelto otro tanto.
    /// </summary>
    public static class EscapeTaps
    {
        private const float Hold = 0.06f;
        private static readonly int[] Pending = new int[2], Frame = new int[2];
        private static readonly float[] Until = new float[2];
        private static readonly bool[] Down = new bool[2];

        public static void Add(int slot) => Pending[slot] = System.Math.Min(8, Pending[slot] + 1);
        public static void Clear(int slot) { Pending[slot] = 0; Down[slot] = false; Until[slot] = 0f; }

        public static bool Consume(int slot)
        {
            if (Time.frameCount == Frame[slot] || Time.unscaledTime < Until[slot]) return Down[slot];
            if (!Down[slot] && Pending[slot] == 0) return false;
            Down[slot] = !Down[slot];
            if (Down[slot]) Pending[slot]--;
            Frame[slot] = Time.frameCount;
            Until[slot] = Time.unscaledTime + Hold;
            return Down[slot];
        }
    }
}
