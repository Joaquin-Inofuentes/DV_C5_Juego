using System;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Redes.Services
{
    /// <summary>Datos del aparato que da la pagina (tipo, sistema, navegador, pantalla, idioma, zona). Nada que identifique.</summary>
    [Serializable]
    public class DeviceInfo
    {
        public string plataforma = "editor", sistema = "", navegador = "", idioma = "", zona = "";
        public int ancho, alto;
        public bool tactil;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string TabletDeviceInfo();
#else
        private static string TabletDeviceInfo() => "";
#endif

        private static DeviceInfo _current;

        public static DeviceInfo Current
        {
            get
            {
                if (_current != null) return _current;
                string json = TabletDeviceInfo();
                _current = string.IsNullOrEmpty(json) ? new DeviceInfo() : JsonUtility.FromJson<DeviceInfo>(json);
                return _current;
            }
        }
    }
}
