using System;

namespace Redes.Balance
{
    /// <summary>Que tan duro pegan los enemigos, el respiro con poca vida y el modo bestia.</summary>
    public static class CombatRules
    {
        public const float EnemyScale = 1.9f;    // los enemigos pegan casi el doble
        public const float BotBullet = 0.8f;     // balas de la IA contra personas (antes la mitad)
        public const float MercyBelow = 0.35f;   // con menos de un tercio de vida...
        public const float MercyScale = 0.4f;    // ...pegan menos de la mitad: se vive al limite

        public const int BeastKills = 5;
        public const float BeastWindow = 5f, BeastSeconds = 7f, BeastFactor = 2f;

        public static bool LastStand(int health, int max) => health <= max * MercyBelow;

        /// <summary>Dano de un enemigo que no es una persona, segun cuanta vida queda.</summary>
        public static int Enemy(int amount, int health, int max)
        {
            if (amount <= 0) return 0;
            float hit = amount * EnemyScale;
            if (LastStand(health, max)) hit *= MercyScale;
            return Math.Max(1, (int)Math.Round(hit));
        }
    }

    /// <summary>Cinco bajas dentro de cinco segundos.</summary>
    public class KillBurst
    {
        private readonly float[] _times = new float[CombatRules.BeastKills];
        private int _count;

        public bool Add(float time)
        {
            _times[_count++ % _times.Length] = time;
            if (_count < _times.Length || time - _times[_count % _times.Length] > CombatRules.BeastWindow) return false;
            _count = 0;
            return true;
        }

        public void Reset() => _count = 0;
    }
}
