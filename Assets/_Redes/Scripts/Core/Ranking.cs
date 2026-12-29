using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace Redes.Core
{
    /// <summary>Ranking publico: un Worker propio de Cloudflare con su base (ver Tools/scores-worker).</summary>
    public static class Ranking
    {
        private const string Url = "https://arenaduel-scores.mmojoaco.workers.dev";

        [Serializable] public class Entry { public string name; public int mode, kills, streak, won, seconds; public long at; }
        [Serializable] private class Board { public Entry[] top; }
        [Serializable] private class Score { public string name; public int mode, kills, streak, won, seconds; }

        /// <summary>Las partidas de prueba no se anotan.</summary>
        private static bool Testing => RedesLog.HasArgument("-verbose") || RedesLog.HasArgument("-auto");

        public static IEnumerator Send(string name, Mode mode, int kills, int streak, bool won, float seconds)
        {
            if (Testing || kills <= 0) yield break;
            var score = new Score { name = name, mode = (int)mode, kills = Mathf.Min(kills, 2000), streak = Mathf.Min(streak, kills), won = won ? 1 : 0, seconds = Mathf.Clamp(Mathf.RoundToInt(seconds), 0, 7200) };
            using var request = new UnityWebRequest(Url + "/score", "POST");
            request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(score)));
            request.downloadHandler = new DownloadHandlerBuffer();
            // Como texto plano el navegador no hace la consulta previa.
            request.SetRequestHeader("Content-Type", "text/plain");
            request.timeout = 10;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) RedesLog.Warn(RedesLog.MATCH, "Ranking: could not save the score: " + request.error);
            else RedesLog.Warn(RedesLog.MATCH, $"Ranking: saved {score.kills} kills for {score.name}");
        }

        /// <summary>done recibe null si no se pudo leer.</summary>
        public static IEnumerator Top(int mode, Action<Entry[]> done)
        {
            using var request = UnityWebRequest.Get(Url + "/top?mode=" + mode);
            request.timeout = 10;
            yield return request.SendWebRequest();
            done(request.result == UnityWebRequest.Result.Success ? JsonUtility.FromJson<Board>(request.downloadHandler.text)?.top : null);
        }
    }
}
