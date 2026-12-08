using System;
using Redes.Core;

namespace Redes.Models
{
    /// <summary>MVC model for the overall game flow. Plain C#, no Unity or Fusion dependencies.</summary>
    public class GameStateModel
    {
        public GamePhase Phase { get; private set; } = GamePhase.MainMenu;
        public int ConnectedPlayers { get; private set; }

        public event Action<GamePhase> OnPhaseChanged;
        public event Action<int> OnPlayersChanged;

        public void SetPhase(GamePhase phase)
        {
            if (Phase == phase) return;
            Phase = phase;
            OnPhaseChanged?.Invoke(phase);
        }

        public void SetPlayers(int count)
        {
            ConnectedPlayers = count;
            OnPlayersChanged?.Invoke(count);
        }
    }
}
