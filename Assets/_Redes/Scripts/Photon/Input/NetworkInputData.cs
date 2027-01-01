using Fusion;
using UnityEngine;

namespace Redes.Photon
{
    /// <summary>One sample of the local player's input, sent to the host every tick.</summary>
    public struct NetworkInputData : INetworkInput
    {
        public Vector2 Move;
        /// <summary>World position (x, z) the player is aiming at.</summary>
        public Vector2 AimDirection;
        public NetworkButtons Buttons;
    }

    public enum InputButton
    {
        Fire = 0,
        Reload = 1,
        Crouch = 2,
        Teleport = 3,
        /// <summary>Gatillo apretado (sin pulsos), para armas automaticas.</summary>
        Trigger = 4,
        /// <summary>Mando del RTS: comprar tropa, comprar blindado y cambiar la orden.</summary>
        BuySoldier = 5,
        BuyTank = 6,
        Order = 7,
        /// <summary>Supervivientes: usar el objeto, lanzar, empujar y marcar.</summary>
        Use = 8,
        Throw = 9,
        Shove = 10,
        Ping = 11,
        /// <summary>Tienda del refugio: otra pagina y listo para salir.</summary>
        More = 12,
        Ready = 13,
        /// <summary>No es un boton: avisa que se apunta con el dedo, para ayudar mas.</summary>
        Touch = 14
    }
}
