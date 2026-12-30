using System;
using System.Collections.Generic;
using Redes.Core;

namespace Redes.Photon
{
    /// <summary>
    /// Network service abstraction. Controllers depend on this interface instead of on Photon Fusion directly.
    /// </summary>
    public interface INetworkService
    {
        bool IsRunning { get; }
        int ConnectedPlayers { get; }

        void StartAsHost(string sessionName);
        void StartAsClient(string sessionName);
        void StartSplit();
        /// <summary>El dueno de la sala ya eligio: carga la partida.</summary>
        void Launch();
        bool IsHost { get; }
        bool Configured { get; }
        List<RoomInfo> Rooms { get; }
        void Shutdown();

        event Action         OnHostStarted;
        event Action<int>    OnPlayerCountChanged;
        event Action<string> OnConnectionFailed;
        event Action<List<RoomInfo>> OnRoomListUpdated;
    }
}
