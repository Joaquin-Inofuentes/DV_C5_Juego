namespace Redes.Views
{
    /// <summary>Unico puente de las vistas con la pagina: avisos, fiesta, marca de baja y vibracion. Fuera del navegador no hace nada.</summary>
    public static class TabletPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletToast(string text);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletParty(int won);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletKill(int count);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletVibrate(int milliseconds);
#else
        private static void TabletToast(string text) { }
        private static void TabletParty(int won) { }
        private static void TabletKill(int count) { }
        private static void TabletVibrate(int milliseconds) { }
#endif
        public static void Toast(string text) => TabletToast(text);
        public static void Party(bool won) => TabletParty(won ? 1 : 0);
        public static void Kill(int count) => TabletKill(count);
        public static void Vibrate(int milliseconds) => TabletVibrate(milliseconds);
    }
}
