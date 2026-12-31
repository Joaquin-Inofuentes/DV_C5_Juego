using System;
using UnityEngine;

namespace Redes.Core
{
    /// <summary>
    /// Bus de sucesos del juego, con un canal por tipo. Quien juega publica lo que paso y no sabe quien escucha:
    /// metricas, ranking y lo que venga despues se suscriben aparte. Un oyente que falla no corta a los demas.
    /// </summary>
    public static class GameBus
    {
        private static class Channel<T>
        {
            public static Action<T> Handlers;
        }

        public static void On<T>(Action<T> handler) => Channel<T>.Handlers += handler;

        public static void Off<T>(Action<T> handler) => Channel<T>.Handlers -= handler;

        public static void Emit<T>(T message)
        {
            var handlers = Channel<T>.Handlers;
            if (handlers == null) return;
            // Con un solo oyente no hace falta copiar la lista (se publica en cada cuadro).
            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                try { handler(message); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
