using System.Collections.Generic;
using Redes.Balance;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>
    /// MVC controller del final de partida: junta los numeros de los soldados, los suma a la tabla de la sesion
    /// (Balance/Ladder), anota el record de la mision y le da a la vista lo que tiene que mostrar.
    /// </summary>
    public class EndScreenController : MonoBehaviour
    {
        private static readonly Ladder Session = new Ladder();

        private ScoreboardView _view;
        private ResultView _result;
        private float _since;

        [RuntimeInitializeOnLoadMethod]
        private static void Install()
        {
            var go = new GameObject("[EndScreen]");
            DontDestroyOnLoad(go);
            go.AddComponent<EndScreenController>();
        }

        private void Update()
        {
            var match = MatchNetworkController.Instance;
            bool finished = match != null && match.Object != null && match.Object.IsValid && match.Phase == MatchPhase.Finished;
            if (!finished)
            {
                if (_view != null) Destroy(_view.gameObject);
                _view = null;
                _since = 0f;
                return;
            }
            if (_view == null)
            {
                if (_result == null) _result = FindAnyObjectByType<ResultView>();
                if (_result == null || !_result.IsShowing) return;
                _since += Time.unscaledDeltaTime;
                if (_since < 1.2f) return;   // deja llegar los ultimos numeros y leer si se gano
                Open();
            }
            int people = 0;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++) if (all[i] != null && !all[i].IsBot) people++;
            _view.Tick(match.NextRemaining, match.ReadyForRematchCount, SplitScreen.Enabled ? 1 : Mathf.Max(1, people), match.Advancing);
        }

        private void Open()
        {
            var result = MatchNetworkController.Result;
            var lines = new List<MatchLine>();
            var bots = new List<bool>();
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                bool won = !result.draw && (result.team != PlayerTeam.None ? MatchSetup.TeamOf(p.Seat) == result.team : p.Seat == result.seat);
                lines.Add(new MatchLine
                {
                    Name = p.Nickname, Kills = p.Kills, Deaths = p.Deaths, Streak = p.BestStreak, Won = won,
                    Local = !p.IsBot && p.Object.HasInputAuthority,
                    Side = p.Team == PlayerTeam.Blue ? 1 : p.Team == PlayerTeam.Red ? 2 : 0,
                    Points = ScoreRules.Points(p.Kills, p.Deaths, p.BestStreak, won)
                });
                bots.Add(p.IsBot);
            }
            List<Standing> table = Session.Add(Ladder.Counted(lines, bots));

            Standing mine = table.Find(s => s.Match.Local);
            if (mine != null) GameBus.Emit(new LevelShown(mine.LevelNow));
            string title = result.draw ? "EMPATE" : mine == null || SplitScreen.Split ? "RESULTADOS" : mine.Match.Won ? "¡GANASTE!" : "PERDISTE";
            _view = ScoreboardView.Create(transform, title, mine == null ? "" : Record(mine.Match.Points), table,
                () => { UiSounds.Play(Cue.Go); _result.TriggerRetry(); }, () => _result.TriggerLobby());
        }

        /// <summary>Record de esta mision: modo + mapa o nivel.</summary>
        private static string Record(int points)
        {
            Mode mode = MatchSetup.Active;
            int place = mode == Mode.Campaign ? MatchNetworkController.Result.level : mode == Mode.Rts ? MatchSetup.RtsLevel : MapDefs.UsesPicker(mode) ? (int)MapDefs.Active : 0;
            string key = $"record_{(int)mode}_{place}";
            int best = PlayerPrefs.GetInt(key, 0);
            if (points <= best) return $"Récord en esta misión: {best}  ·  hoy: {points}";
            PlayerPrefs.SetInt(key, points);
            PlayerPrefs.Save();
            return $"¡NUEVO RÉCORD EN ESTA MISIÓN! {points}";
        }
    }
}
