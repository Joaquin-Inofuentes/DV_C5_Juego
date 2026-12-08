using System;
using System.Collections.Generic;
using Fusion;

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
        void Shutdown();

        event Action         OnHostStarted;
        event Action<int>    OnPlayerCountChanged;
        event Action         OnEnoughPlayersToStart;
        event Action<string> OnConnectionFailed;
        event Action<List<SessionInfo>> OnRoomListUpdated;
    }
}
