namespace Redes.Core
{
    /// <summary>Que hay que hacer y con que teclas: se muestra al preparar la partida y en la cuenta regresiva.</summary>
    public static class Help
    {
        public static string Goal(Mode mode, int level)
        {
            switch (mode)
            {
                case Mode.Solo: return "Everyone for themselves: reach the kill target first.";
                case Mode.Teams: return "BLUE vs RED: every kill scores for your team.";
                case Mode.Flags: return "BLUE vs RED: bring the enemy flag to your base, 3 times.";
                case Mode.Moba: return "Push with your creeps, break a tower and destroy the enemy base.";
                case Mode.Rts: return "Stand on the circles to earn gold, then buy SOLDIERS and TANKS.";
                case Mode.Escort: return "BLUE escorts the limo, RED stops it.";
                case Mode.Survival: return "Survive the waves. Stand next to a fallen partner to revive.";
                default:
                    switch (Modes.Campaign.At(level).Goal)
                    {
                        case Modes.Goal.Hold: return "Stay alive until the timer ends.";
                        case Modes.Goal.Nests: return "Destroy 9 nests, three at a time.";
                        case Modes.Goal.Samples: return "Stand on each green spot to take 9 samples, three at a time.";
                        case Modes.Goal.Hunt: return "Hunt down the big ones.";
                        case Modes.Goal.Boss: return "Take down patient zero.";
                        default: return "Clear the street of zombies.";
                    }
            }
        }

        public static string Controls(bool touch, bool split)
        {
            if (touch) return "Left stick: move   ·   Right stick: aim and shoot";
            return split ? "P1: WASD + SPACE to shoot   ·   P2: ARROWS + ENTER to shoot"
                : "WASD: move   ·   Mouse: aim and shoot   ·   R: reload   ·   CTRL: crouch   ·   SPACE: teleport";
        }
    }
}
