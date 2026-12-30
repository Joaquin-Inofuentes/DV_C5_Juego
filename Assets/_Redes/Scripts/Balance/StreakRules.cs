using System;

namespace Redes.Balance
{
    /// <summary>Racha sin morir: cada 5 bajas sube un nivel de velocidad y cadencia, por un rato.</summary>
    public static class StreakRules
    {
        public const int Every = 5, MaxTier = 4;
        public const float Seconds = 12f;                 // cada baja renueva el tiempo
        public const float SpeedPerTier = 0.06f;
        public const float RiseSeconds = 1.5f;            // el nivel nuevo entra de a poco
        public const float FadeSeconds = 4f;              // en los ultimos 4 s el bono se va apagando
        public const int ComboCap = 30;
        public const float ComboPerKill = 0.01f, FrenzyHaste = 0.25f, MaxHaste = 1.6f;

        public static int Tier(int spree) => Math.Min(MaxTier, Math.Max(0, spree) / Every);
        public static float Bonus(int spree) => Tier(spree) * SpeedPerTier;

        /// <summary>Racha despues de una baja: si se dejo pasar el tiempo, se empieza de nuevo.</summary>
        public static int AfterKill(int spree, bool expired) => (expired ? 0 : spree) + 1;

        /// <param name="remaining">Segundos que le quedan al reloj de la racha.</param>
        public static float Bonus(int spree, float remaining)
        {
            if (remaining <= 0f) return 0f;
            int tier = Tier(spree), before = Tier(spree - 1);
            float rise = Math.Min(1f, (Seconds - remaining) / RiseSeconds);
            float fade = Math.Min(1f, remaining / FadeSeconds);
            return (before + (tier - before) * rise) * SpeedPerTier * fade;
        }

        /// <summary>Velocidad y cadencia totales: combo + frenesi + racha, con tope.</summary>
        public static float Haste(int combo, bool frenzy, float spreeBonus) =>
            Math.Min(MaxHaste, 1f + Math.Min(combo, ComboCap) * ComboPerKill + (frenzy ? FrenzyHaste : 0f) + spreeBonus);
    }

    /// <summary>Puntaje de una partida: suman las bajas y la mejor racha, restan las muertes.</summary>
    public static class ScoreRules
    {
        public const int PerKill = 100, PerStreak = 25, PerDeath = 40, Victory = 250;

        public static int Points(int kills, int deaths, int bestStreak, bool won) =>
            Math.Max(0, kills * PerKill + bestStreak * PerStreak - deaths * PerDeath + (won ? Victory : 0));
    }
}
