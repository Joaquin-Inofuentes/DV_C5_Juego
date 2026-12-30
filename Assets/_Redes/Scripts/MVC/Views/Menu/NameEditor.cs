using System.Runtime.InteropServices;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>El cuadro para escribir el nombre es de la pagina: asi se abre el teclado en tablets y celulares.</summary>
    public static class NameEditor
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TabletEditName(string current);
#endif

        public static void Open(string current)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = false;   // que las teclas lleguen al cuadro
            TabletEditName(current);
#endif
        }
    }
}
