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
            public static Action<T>[] Handlers = Array.Empty<Action<T>>();
        }

        public static void On<T>(Action<T> handler)
        {
            var old = Channel<T>.Handlers;
            var next = new Action<T>[old.Length + 1];
            old.CopyTo(next, 0);
            next[old.Length] = handler;
            Channel<T>.Handlers = next;
        }

        public static void Off<T>(Action<T> handler)
        {
            var old = Channel<T>.Handlers;
            int at = Array.LastIndexOf(old, handler);
            if (at < 0) return;
            var next = new Action<T>[old.Length - 1];
            Array.Copy(old, next, at);
            Array.Copy(old, at + 1, next, at, old.Length - at - 1);
            Channel<T>.Handlers = next;
        }

        public static void Emit<T>(T message)
        {
            // La lista no se modifica en el lugar: si alguien se suscribe durante el aviso, entra en el siguiente.
            foreach (Action<T> handler in Channel<T>.Handlers)
            {
                try { handler(message); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
