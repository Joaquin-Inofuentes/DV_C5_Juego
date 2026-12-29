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
                case Mode.Rts: return Modes.Story.At(level) != null ? Modes.Story.At(level).Brief : "Stand on the circles to earn gold, then buy SOLDIERS and TANKS.";
                case Mode.Escort: return "BLUE escorts the limo, RED stops it.";
                case Mode.Versus: return "BLUE survives 4 minutes; RED plays the infected. Sides swap on rematch.";
                case Mode.Survival: return "Survive the waves. Revive partners and free anyone who gets grabbed.";
                default:
                    switch (Modes.Campaign.At(level).Goal)
                    {
                        case Modes.Goal.Hold: return "Stay alive until the timer ends.";
                        case Modes.Goal.Nests: return "Destroy 9 nests, three at a time.";
                        case Modes.Goal.Samples: return "Stand on each green spot to take 9 samples, three at a time.";
                        case Modes.Goal.Hunt: return "Hunt down the big ones.";
                        case Modes.Goal.Boss: return "Take down the boss. Shielded foes: hit them from behind.";
                        case Modes.Goal.Plates: return "Stand on every plate at the same time.";
                        case Modes.Goal.Code: return "Step on the consoles in the colour order shown.";
                        case Modes.Goal.Carry: return "Carry the fuel to the generator. Cover whoever carries.";
                        case Modes.Goal.Escape: return "Hold out, then everyone gets to the zone together.";
                        default: return "Clear the street of zombies.";
                    }
            }
        }

        public static string Controls(bool touch, bool split)
        {
            if (!touch && !split && MatchSetup.Zombies)
                return "WASD + mouse · E item · Q throw · F hit · G mark · 1-5 cards/shop";
            if (touch) return "Left stick: move   ·   Right stick: aim and shoot";
            return split ? "P1: WASD + SPACE to shoot   ·   P2: ARROWS + ENTER to shoot"
                : "WASD: move   ·   Mouse: aim and shoot   ·   R: reload   ·   CTRL: crouch   ·   SPACE: teleport";
        }
    }
}
