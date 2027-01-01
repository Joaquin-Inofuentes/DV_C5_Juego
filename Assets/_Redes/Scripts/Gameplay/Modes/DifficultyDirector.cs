using Redes.Balance;
using Redes.Core;
using Redes.Player;
using UnityEngine;

namespace Redes.Modes
{
    /// <summary>
    /// Controlador de la dificultad: en el anfitrion mira la vida del equipo de las personas y mueve el modelo.
    /// Si hay personas en los dos bandos no ajusta nada: seria hacer trampa.
    /// </summary>
    public static class DifficultyDirector
    {
        private static readonly DifficultyModel Model = new DifficultyModel();
        private static float _next, _log;
        private static float _last = float.MaxValue;
        private static int _alive, _killed = -1;
        private static PlayerTeam _people = PlayerTeam.None;
        private static bool _neutral = true;

        /// <summary>Se entera del resultado por el bus y ajusta con cuanto empieza la partida siguiente.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen() => GameBus.On<MatchEnded>(Remember);

        private static void Remember(MatchEnded e)
        {
            if (!e.Draw) PlayerPrefs.SetFloat("dda", DifficultyModel.Inherit(PlayerPrefs.GetFloat("dda", 1f), e.Won, e.Numbers.Deaths));
        }

        public static float EnemyHealth => _neutral ? 1f : Model.EnemyHealth;
        public static float EnemySpeed => _neutral ? 1f : Model.EnemySpeed;
        public static float EnemyDamage => _neutral ? 1f : Model.EnemyDamage;
        public static float EnemyCount => _neutral ? 1f : Model.EnemyCount;
        public static float WaveSize => _neutral ? 1f : Model.WaveSize;
        public static float SpawnRate(float sinceWave) => _neutral ? 1f : Model.SpawnRate(sinceWave);
        /// <summary>Habilidad de un bot: solo cambia la de los que pelean contra las personas.</summary>
        public static float BotSkill(PlayerTeam team) => _neutral || (team != PlayerTeam.None && team == _people) ? 1f : Model.BotSkill;

        public static void Tick(float elapsed)
        {
            if (elapsed < _last) { Model.Reset(Mathf.Clamp(MatchSetup.Seconds * 0.5f, 90f, 240f), PlayerPrefs.GetFloat("dda", 1f)); _next = _log = 0f; _alive = 0; _killed = -1; _neutral = true; }
            _last = elapsed;
            if (elapsed < _next) return;
            float delta = 0.5f;
            _next = elapsed + delta;

            var all = PlayerRegistry.All;
            _people = PlayerTeam.None;
            bool blue = false, red = false;
            int people = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (p == null || p.Object == null || !p.Object.IsValid || p.IsBot) continue;
                people++;
                blue |= p.Team == PlayerTeam.Blue;
                red |= p.Team == PlayerTeam.Red;
                _people = p.Team;
            }
            _neutral = people == 0 || (blue && red) || (_people == PlayerTeam.None && people > 1);
            if (_neutral) return;

            float health = 0f;
            int counted = 0, alive = 0, kills = 0;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Object != null && all[i].Object.IsValid && !all[i].IsBot) kills += all[i].Kills;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                if (_people == PlayerTeam.None ? p.IsBot : p.Team != _people) continue;
                counted++;
                if (!p.Health.IsAlive) continue;
                alive++;
                health += p.Health.CurrentHealth / (float)Mathf.Max(1, p.Health.MaxHealth);
            }
            if (counted == 0) return;
            Model.Step(delta, elapsed, health / counted, Mathf.Max(0, _alive - alive), _killed < 0 ? 0 : Mathf.Max(0, kills - _killed), people);
            _alive = alive;
            _killed = kills;
            if (elapsed >= _log && elapsed > 20f && elapsed < MatchSetup.Seconds - 1f) PlayerPrefs.SetFloat("dda", Mathf.Lerp(1f, Model.Adjust, 0.8f));

            if (elapsed >= _log)
            {
                _log = elapsed + 5f;
                RedesLog.Warn(RedesLog.MATCH, System.FormattableString.Invariant(
                    $"[DDA] t={elapsed:0} team={health / counted:0.00} suave={Model.TeamHealth:0.00} adj={Model.Adjust:0.00} hp={Model.EnemyHealth:0.00} speed={Model.EnemySpeed:0.00} dmg={Model.EnemyDamage:0.00} count={Model.EnemyCount:0.00} bots={Model.BotSkill:0.00}"));
            }
        }
    }
}
