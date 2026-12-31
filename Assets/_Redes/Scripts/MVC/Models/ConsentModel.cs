using Redes.Core;
using UnityEngine;

namespace Redes.Models
{
    /// <summary>Permiso para guardar datos de uso: sin responder, si o no. Queda en el aparato.</summary>
    public static class ConsentModel
    {
        private const string Key = "datosUso";

        public static bool Answered => PlayerPrefs.GetInt(Key, 0) != 0;
        public static bool Allowed => PlayerPrefs.GetInt(Key, 0) == 1;

        public static void Set(bool allowed)
        {
            PlayerPrefs.SetInt(Key, allowed ? 1 : 2);
            PlayerPrefs.Save();
            GameBus.Emit(new ConsentChanged(allowed));
        }
    }
}
