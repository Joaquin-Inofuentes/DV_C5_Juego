namespace Redes.Balance
{
    /// <summary>
    /// Modelo puro: cuenta cuantas veces se apreto cada boton (un apretar, no los cuadros que se mantuvo).
    /// </summary>
    public class CommandTally
    {
        private readonly int[] _presses = new int[32];
        private int _last;

        public void Sample(int buttons)
        {
            int down = buttons & ~_last;
            _last = buttons;
            for (int i = 0; down != 0; i++, down >>= 1)
                if ((down & 1) != 0) _presses[i]++;
        }

        public int Of(int button) => _presses[button];

        public void Clear()
        {
            System.Array.Clear(_presses, 0, _presses.Length);
            _last = 0;
        }
    }
}
