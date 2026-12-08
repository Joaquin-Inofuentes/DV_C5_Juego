namespace Redes.Core
{
    /// <summary>High level phases of the game flow, driven by the GameFlowController.</summary>
    public enum GamePhase
    {
        MainMenu = 0,
        Lobby = 1,
        SearchingSession = 2,
        WaitingForPlayers = 3,
        Playing = 4,
        Finished = 5
    }

    /// <summary>Networked state of a match. Gameplay only runs while the phase is Playing.</summary>
    public enum MatchPhase
    {
        WaitingForPlayers = 0,
        Countdown = 1,
        Playing = 2,
        Finished = 3
    }

    /// <summary>Outcome of a match from the point of view of one client.</summary>
    public enum MatchResult
    {
        None = 0,
        Win = 1,
        Lose = 2,
        Draw = 3
    }

    public enum PlayerTeam { None = 0, Red = 1, Blue = 2 }
}
