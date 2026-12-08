namespace Redes.Core
{
    /// <summary>
    /// Read-only view of the current match phase for gameplay systems. The networked MatchNetworkController
    /// publishes the replicated phase here on every peer, so players freeze and unfreeze together.
    /// </summary>
    public static class MatchRules
    {
        public static MatchPhase Phase { get; private set; } = MatchPhase.WaitingForPlayers;

        public static bool IsPlaying => Phase == MatchPhase.Playing;

        public static void Publish(MatchPhase phase)
        {
            Phase = phase;
        }
    }
}
