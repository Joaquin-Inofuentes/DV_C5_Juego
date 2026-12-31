using System;
using System.Threading.Tasks;
using Redes.Core;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;

namespace Redes.Services
{
    /// <summary>
    /// Arranca Unity Gaming Services una sola vez, con jugador anonimo. Con -nube=pruebas en la direccion usa el
    /// entorno de pruebas; las partidas automaticas sin ese argumento no envian nada.
    /// </summary>
    public static class UnityCloud
    {
        private static Task<bool> _ready;

        public static string Environment => RedesLog.ReadArgument("-nube") == "pruebas" ? "pruebas" : "production";

        public static bool Enabled => RedesLog.ReadArgument("-nube") != null || (!RedesLog.HasArgument("-verbose") && !RedesLog.HasArgument("-auto"));

        public static Task<bool> Ready()
        {
            // Si fallo (sin red), la proxima vez se intenta de nuevo.
            if (_ready == null || (_ready.IsCompleted && !_ready.Result)) _ready = Start();
            return _ready;
        }

        private static async Task<bool> Start()
        {
            if (!Enabled) return false;
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync(new InitializationOptions().SetEnvironmentName(Environment));
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                RedesLog.Warn(RedesLog.MATCH, "[NUBE] conectado a Unity (" + Environment + ")");
                return true;
            }
            catch (Exception e)
            {
                RedesLog.Warn(RedesLog.MATCH, "[NUBE] no se pudo conectar con Unity: " + e.Message);
                return false;
            }
        }
    }
}
