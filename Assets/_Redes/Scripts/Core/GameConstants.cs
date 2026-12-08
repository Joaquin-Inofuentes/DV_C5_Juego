namespace Redes.Core
{
    /// <summary>Single source of truth for the tuning values shared across systems.</summary>
    public static class GameConstants
    {
        // Session
        public const int MIN_PLAYERS_TO_START = 2;
        public const int MAX_PLAYERS = 2;
        public const string DEFAULT_ROOM_NAME = "RedesRoom";

        // Match timing (seconds)
        public const float COUNTDOWN_SECONDS = 3f;
        public const float MATCH_SECONDS = 60f;

        // Destructible props
        public const int PROP_HEALTH = 50;
        public const float MIN_SPAWN_SEPARATION = 14f;
        public const float BULLET_SPEED = 42f;

        // Combat
        public const float DEFAULT_MOVE_SPEED = 5f;
        public const int DEFAULT_MAX_HEALTH = 100;
        public const int DEFAULT_BULLET_DAMAGE = 25;

        // Ammo and reload mechanic
        public const int DEFAULT_MAGAZINE_SIZE = 6;
        public const float DEFAULT_RELOAD_TIME = 1.5f;

        // Teleport mechanic (world units, seconds)
        public const float TELEPORT_RANGE = 8f;
        public const float TELEPORT_COOLDOWN = 2f;

        // Crouch mechanic (fraction of the standing height)
        public const float CROUCH_SCALE_Y = 0.5f;
    }
}
