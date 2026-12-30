using System.Collections.Generic;
using Redes.Balance;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// Al terminar: bajas, muertes, racha y puntos de todos, quien va ganando en la sesion y el record de la mision.
    /// Es solo vista: los numeros salen de los soldados y las reglas de Balance/ScoreRules.
    /// </summary>
    public class ScoreboardView : MonoBehaviour
    {
        private struct Row { public string Name; public int Kills, Deaths, Streak, Points; public bool Won, Local; public Color Team; }

        private class Tally { public int Wins, Points; }

        private static readonly Dictionary<string, Tally> Session = new Dictionary<string, Tally>();

        private GameObject _root;
        private ResultView _result;
        private float _since;
        private bool _shown;

        [RuntimeInitializeOnLoadMethod]
        private static void Install()
        {
            var go = new GameObject("[Scoreboard]");
            DontDestroyOnLoad(go);
            go.AddComponent<ScoreboardView>();
        }

        private void Update()
        {
            var match = MatchNetworkController.Instance;
            bool finished = match != null && match.Object != null && match.Object.IsValid && match.Phase == MatchPhase.Finished;
            if (finished && _result == null) _result = FindAnyObjectByType<ResultView>();
            if (!finished || _result == null || !_result.IsShowing)
            {
                if (_root != null) Destroy(_root);
                _shown = false;
                _since = 0f;
                return;
            }
            if (_shown) return;
            _since += Time.unscaledDeltaTime;
            if (_since < 1.2f) return;   // deja llegar los ultimos numeros y leer si se gano
            _shown = true;
            Show();
        }

        private static List<Row> Collect()
        {
            var rows = new List<Row>();
            var result = MatchNetworkController.Result;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                bool won = !result.draw && (result.team != PlayerTeam.None ? MatchSetup.TeamOf(p.Seat) == result.team : p.Seat == result.seat);
                rows.Add(new Row
                {
                    Name = !p.IsBot && p.Object.HasInputAuthority && !SplitScreen.Split ? "TÚ" : p.Nickname, Kills = p.Kills, Deaths = p.Deaths, Streak = p.BestStreak, Won = won, Local = !p.IsBot && p.Object.HasInputAuthority,
                    Points = ScoreRules.Points(p.Kills, p.Deaths, p.BestStreak, won),
                    Team = p.Team == PlayerTeam.Red ? new Color(1f, 0.45f, 0.4f) : p.Team == PlayerTeam.Blue ? new Color(0.45f, 0.75f, 1f) : Color.white
                });
            }
            rows.Sort((a, b) => b.Points.CompareTo(a.Points));
            return rows;
        }

        private void Show()
        {
            List<Row> rows = Collect();
            string record = "";
            foreach (Row row in rows)
            {
                if (!Session.TryGetValue(row.Name, out Tally tally)) Session[row.Name] = tally = new Tally();
                tally.Points += row.Points;
                if (row.Won) tally.Wins++;
                if (!row.Local || record != "") continue;
                // Record de esta mision: modo + mapa (o nivel).
                Mode mode = MatchSetup.Active;
                int place = mode == Mode.Campaign ? MatchNetworkController.Result.level : mode == Mode.Rts ? MatchSetup.RtsLevel : MapDefs.UsesPicker(mode) ? (int)MapDefs.Active : 0;
                string key = $"record_{(int)mode}_{place}";
                int best = PlayerPrefs.GetInt(key, 0);
                if (row.Points > best)
                {
                    PlayerPrefs.SetInt(key, row.Points);
                    PlayerPrefs.Save();
                    record = $"¡NUEVO RÉCORD EN ESTA MISIÓN! {row.Points}";
                }
                else record = $"Récord en esta misión: {best}  ·  tú: {row.Points}";
            }

            _root = new GameObject("Scoreboard", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _root.transform.SetParent(transform, false);
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1024f, 600f);

            var back = UiKit.Box(_root.transform, new Color(0.04f, 0.05f, 0.1f, 0.96f), Vector2.zero, new Vector2(4000f, 3000f), "Back");
            back.raycastTarget = true;
            UiKit.Label(back.transform, "PUNTAJES", 34, new Vector2(0f, 262f), new Vector2(600f, 44f));
            UiKit.Label(back.transform, record, 18, new Vector2(0f, 228f), new Vector2(900f, 26f), UiKit.Soft);
            float[] x = { -330f, -130f, -30f, 70f, 180f, 330f };
            string[] head = { "SOLDADO", "BAJAS", "MUERTES", "RACHA", "PUNTOS", "SESIÓN (ganadas · puntos)" };
            for (int c = 0; c < head.Length; c++) UiKit.Label(back.transform, head[c], 15, new Vector2(x[c], 196f), new Vector2(c == 5 ? 260f : 200f, 22f), UiKit.Soft);

            string leader = "";
            int most = -1;
            for (int r = 0; r < rows.Count && r < 8; r++)
            {
                Row row = rows[r];
                float y = 158f - r * 44f;
                UiKit.Box(back.transform, row.Local ? new Color(1f, 0.75f, 0.2f, 0.22f) : new Color(1f, 1f, 1f, r % 2 == 0 ? 0.07f : 0.03f), new Vector2(0f, y), new Vector2(940f, 40f), "Row");
                Tally tally = Session[row.Name];
                string[] cells = { (r + 1) + ". " + row.Name + (row.Won ? "  ★" : ""), row.Kills.ToString(), row.Deaths.ToString(), row.Streak.ToString(), row.Points.ToString(), tally.Wins + " · " + tally.Points };
                for (int c = 0; c < cells.Length; c++) UiKit.Label(back.transform, cells[c], 19, new Vector2(x[c], y), new Vector2(c == 0 ? 280f : 200f, 36f), c == 0 ? row.Team : Color.white);
            }
            foreach (var entry in Session)
                if (entry.Value.Points > most) { most = entry.Value.Points; leader = entry.Key; }
            if (leader != "") UiKit.Label(back.transform, "Va ganando la sesión: " + leader, 20, new Vector2(0f, -208f), new Vector2(900f, 30f), UiKit.Soft);
            UiKit.TextButton(back.transform, "SEGUIR", true, new Vector2(0f, -256f), new Vector2(300f, 62f), 28, () => back.gameObject.SetActive(false));
        }
    }
}
