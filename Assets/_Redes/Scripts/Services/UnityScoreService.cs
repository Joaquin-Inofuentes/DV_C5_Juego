using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Redes.Core;
using Unity.Services.Leaderboards;

namespace Redes.Services
{
    /// <summary>Ranking en Unity Leaderboards: una tabla general y una por modo, con el mejor de cada jugador.</summary>
    public class UnityScoreService : IScoreService
    {
        private class Extra
        {
            public string name;
            public int streak, won;
            public long at;   // la lista de Unity no trae la fecha
        }

        private static string Board(int mode) => mode < 0 ? "general" : "modo_" + mode;

        public async void Submit(int mode, ScoreEntry entry)
        {
            if (!await UnityCloud.Ready()) return;
            // La racha desempata sin cambiar las bajas que se muestran.
            double score = entry.Kills + Math.Min(entry.Streak, 9999) / 10000.0;
            var options = new AddPlayerScoreOptions { Metadata = new Extra { name = entry.Name, streak = entry.Streak, won = entry.Won ? 1 : 0, at = DateTimeOffset.UtcNow.ToUnixTimeSeconds() } };
            try
            {
                await LeaderboardsService.Instance.AddPlayerScoreAsync(Board(mode), score, options);
                await LeaderboardsService.Instance.AddPlayerScoreAsync(Board(-1), score, options);
                RedesLog.Warn(RedesLog.MATCH, $"[NUBE] puntaje guardado: {entry.Kills} bajas de {entry.Name}");
            }
            catch (Exception e) { RedesLog.Warn(RedesLog.MATCH, "[NUBE] no se guardo el puntaje: " + e.Message); }
        }

        public async void Top(int mode, Action<ScoreEntry[]> done)
        {
            if (!await UnityCloud.Ready()) { done(null); return; }
            try
            {
                var page = await LeaderboardsService.Instance.GetScoresAsync(Board(mode), new GetScoresOptions { Limit = 20, IncludeMetadata = true });
                var list = new List<ScoreEntry>();
                foreach (var row in page.Results)
                {
                    Extra extra = null;
                    try { extra = JsonConvert.DeserializeObject<Extra>(row.Metadata ?? ""); }
                    catch (JsonException) { }
                    list.Add(new ScoreEntry
                    {
                        Name = extra?.name ?? "Soldado", Streak = extra?.streak ?? 0, Won = extra?.won == 1,
                        Kills = (int)row.Score, At = DateTimeOffset.FromUnixTimeSeconds(extra?.at ?? 0).UtcDateTime
                    });
                }
                done(list.ToArray());
            }
            catch (Exception e)
            {
                RedesLog.Warn(RedesLog.MATCH, "[NUBE] no se pudo leer el ranking: " + e.Message);
                done(null);
            }
        }
    }
}
