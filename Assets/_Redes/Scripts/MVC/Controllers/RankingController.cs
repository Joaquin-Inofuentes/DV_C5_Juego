using System;
using Redes.Core;
using Redes.Services;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>Escucha los finales de partida y los anota; las pantallas le piden la tabla.</summary>
    public static class RankingController
    {
        private static IScoreService _scores;

        [RuntimeInitializeOnLoadMethod]
        private static void Install()
        {
            _scores = new UnityScoreService();
            GameBus.On<MatchEnded>(OnEnded);
        }

        private static void OnEnded(MatchEnded match)
        {
            var n = match.Numbers;
            if (n.Kills <= 0) return;
            _scores.Submit((int)n.Mode, new ScoreEntry { Name = n.PlayerName, Kills = n.Kills, Streak = Mathf.Min(n.Streak, n.Kills), Won = match.Won && !match.Draw });
        }

        public static void Top(int mode, Action<ScoreEntry[]> done) => _scores.Top(mode, done);
    }
}
