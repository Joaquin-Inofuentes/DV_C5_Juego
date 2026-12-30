using System;

namespace Redes.Balance
{
    /// <summary>Racha sin morir: cada 5 bajas sube un nivel de velocidad y cadencia, por un rato.</summary>
    public static class StreakRules
    {
        public const int Every = 5, MaxTier = 4;
        public const float Seconds = 12f;                 // cada baja renueva el tiempo
        public const float SpeedPerTier = 0.06f;

        public static int Tier(int spree) => Math.Min(MaxTier, spree / Every);
        public static float Bonus(int spree) => Tier(spree) * SpeedPerTier;
    }

    /// <summary>Puntaje de una partida: suman las bajas y la mejor racha, restan las muertes.</summary>
    public static class ScoreRules
    {
        public const int PerKill = 100, PerStreak = 25, PerDeath = 40, Victory = 250;

        public static int Points(int kills, int deaths, int bestStreak, bool won) =>
            Math.Max(0, kills * PerKill + bestStreak * PerStreak - deaths * PerDeath + (won ? Victory : 0));
    }
}
