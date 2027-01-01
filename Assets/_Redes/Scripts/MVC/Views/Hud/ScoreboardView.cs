using System;
using System.Collections.Generic;
using Redes.Balance;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>
    /// La tabla del final, solo vista: las filas entran, los puntos se cuentan, las barras de nivel se llenan,
    /// cada uno se corre a su nuevo puesto y abajo corre la cuenta para la siguiente partida.
    /// </summary>
    public class ScoreboardView : MonoBehaviour
    {
        private class Row
        {
            public Standing Data;
            public RectTransform Root;
            public Text Points, Total, Level, Change;
            public RectTransform Fill;
            public Image Arrow;
            public float FromY, ToY;
            public bool Leveled, Ranked;
        }

        private class Spark { public Image Image; public Vector2 Speed; public float Life; }

        private const float RowHeight = 40f, Top = 150f, BarWidth = 130f, CountAt = 0.6f, CountSeconds = 1.2f, MoveAt = 2f;
        private static Sprite _triangle;

        private readonly List<Row> _rows = new List<Row>();
        private readonly Spark[] _sparks = new Spark[80];
        private Transform _back;
        private Text _countdown, _button;
        private RectTransform _clock;
        private Button _next;
        private float _age, _tickAt, _total = 1f;
        private int _nextSpark;
        private bool _pressed;
        private string _label;
        private const float ReadSeconds = 5f;   // los puntajes se ven al menos este rato

        public static ScoreboardView Create(Transform parent, string title, string record, List<Standing> table, Action next, Action menu, string label)
        {
            var go = new GameObject("Scoreboard", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            OrientedScaler.Add(scaler, new Vector2(620f, 1100f));
            var view = go.AddComponent<ScoreboardView>();
            view._label = label;
            view.Build(title, record, table, next, menu);
            view._rebuild = () => view.Build(title, record, table, next, menu);
            return view;
        }

        private Action _rebuild;
        private bool _tall;

        private void Build(string title, string record, List<Standing> table, Action next, Action menu)
        {
            _tall = Tall.Now;
            bool tall = _tall;
            var back = UiKit.Box(transform, new Color(0.04f, 0.05f, 0.1f, 1f), Vector2.zero, new Vector2(4000f, 3000f), "Back");
            back.raycastTarget = true;
            _back = back.transform;
            UiKit.Label(_back, title, tall ? 34 : 40, new Vector2(0f, tall ? 470f : 262f), new Vector2(tall ? 600f : 700f, 90f), title.StartsWith("¡") ? UiKit.Accent : Color.white);
            UiKit.Label(_back, record, 17, new Vector2(0f, tall ? 400f : 228f), new Vector2(tall ? 590f : 900f, 44f), UiKit.Soft);
            string[] head = { "PUESTO", "SOLDADO", "BAJAS", "MUERTES", "RACHA", "PUNTOS", "NIVEL", "PARTIDAS", "SESIÓN" };
            // En vertical entran puesto, nombre, bajas, puntos y nivel; lo demas queda fuera de la pantalla.
            float[] x = tall ? new[] { -265f, -140f, -20f, 3000f, 3000f, 65f, 210f, 3000f, 3000f } : new[] { -440f, -310f, -188f, -126f, -62f, 12f, 130f, 278f, 415f };
            for (int i = 0; i < head.Length; i++) UiKit.Label(_back, head[i], 14, new Vector2(x[i], tall ? 340f : 190f), new Vector2(120f, 20f), UiKit.Soft);

            // Como mucho ocho filas; la propia siempre entra.
            var shown = table.GetRange(0, Mathf.Min(8, table.Count));
            Standing mine = table.Find(s => s.Match.Local);
            if (mine != null && !shown.Contains(mine)) shown[shown.Count - 1] = mine;
            var before = new List<Standing>(shown);
            before.Sort((a, b) => (a.RankBefore == 0 ? a.RankNow : a.RankBefore).CompareTo(b.RankBefore == 0 ? b.RankNow : b.RankBefore));
            for (int i = 0; i < shown.Count; i++) {
                float top = tall ? 295f : Top, height = tall ? 58f : RowHeight;
                _rows.Add(MakeRow(shown[i], x, top - before.IndexOf(shown[i]) * height, top - i * height));
            }

            _countdown = UiKit.Label(_back, "", 18, new Vector2(0f, tall ? -215f : -188f), new Vector2(tall ? 590f : 700f, 26f), UiKit.Soft);
            UiKit.Box(_back, new Color(1f, 1f, 1f, 0.12f), new Vector2(0f, tall ? -250f : -208f), new Vector2(tall ? 540f : 600f, 10f), "Track");
            _clock = UiKit.Box(_back, UiKit.Accent, new Vector2(tall ? -270f : -300f, tall ? -250f : -208f), new Vector2(tall ? 540f : 600f, 10f), "Clock").rectTransform;
            _clock.pivot = new Vector2(0f, 0.5f);
            UiKit.TextButton(_back, "SALIR", false, tall ? new Vector2(0f, -510f) : new Vector2(-340f, -256f), tall ? new Vector2(340f, 70f) : new Vector2(170f, 64f), 26, menu);
            var host = Photon.HostNetworkService.Instance;
            if (host != null && host.IsHost)
                UiKit.TextButton(_back, "CAMBIAR MODO", false, tall ? new Vector2(0f, -425f) : new Vector2(-130f, -256f), tall ? new Vector2(470f, 70f) : new Vector2(220f, 64f), 24, Controllers.MenuController.ChangeMatch);
            _next = UiKit.TextButton(_back, _label, true, tall ? new Vector2(0f, -325f) : new Vector2(220f, -256f), tall ? new Vector2(560f, 90f) : new Vector2(440f, 64f), 32, () =>
            {
                if (_pressed || _age < ReadSeconds) return;
                _pressed = true;
                Burst(_next.GetComponent<RectTransform>().anchoredPosition, 30);
                next();
            });
            _button = _next.GetComponentInChildren<Text>();
        }

        private Row MakeRow(Standing s, float[] x, float fromY, float toY)
        {
            var box = UiKit.Box(_back, s.Match.Local ? new Color(1f, 0.75f, 0.2f, 0.24f) : new Color(1f, 1f, 1f, 0.07f), new Vector2(1200f, fromY), new Vector2(_tall ? 600f : 980f, RowHeight - 4f), "Row");
            var row = new Row { Data = s, Root = box.rectTransform, FromY = fromY, ToY = toY };
            Transform t = box.transform;
            Color side = s.Match.Side == 2 ? new Color(1f, 0.45f, 0.4f) : s.Match.Side == 1 ? new Color(0.45f, 0.75f, 1f) : Color.white;
            UiKit.Label(t, s.RankNow + "º", 22, new Vector2(x[0] - 16f, 0f), new Vector2(60f, 30f));
            row.Arrow = UiKit.Box(t, Color.clear, new Vector2(x[0] + 18f, 0f), new Vector2(14f, 14f), "Arrow");
            row.Arrow.sprite = Triangle();
            row.Change = UiKit.Label(t, "", 14, new Vector2(x[0] + 40f, 0f), new Vector2(34f, 20f));
            var name = UiKit.Label(t, s.Match.Local ? s.Match.Name + " (tú)" : s.Match.Name, 19, new Vector2(x[1], 0f), new Vector2(170f, 30f), side);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 11;
            name.resizeTextMaxSize = 19;
            UiKit.Label(t, s.Match.Kills.ToString(), 19, new Vector2(x[2], 0f), new Vector2(60f, 30f));
            UiKit.Label(t, s.Match.Deaths.ToString(), 19, new Vector2(x[3], 0f), new Vector2(60f, 30f));
            UiKit.Label(t, s.Match.Streak.ToString(), 19, new Vector2(x[4], 0f), new Vector2(60f, 30f));
            row.Points = UiKit.Label(t, "0", 22, new Vector2(x[5], 0f), new Vector2(90f, 30f), UiKit.Soft);
            row.Level = UiKit.Label(t, "NV " + s.LevelBefore, 15, new Vector2(x[6], 7f), new Vector2(160f, 18f));
            UiKit.Box(t, new Color(0f, 0f, 0f, 0.45f), new Vector2(x[6], -9f), new Vector2(BarWidth, 8f), "Track");
            row.Fill = UiKit.Box(t, new Color(0.3f, 0.9f, 0.5f), new Vector2(x[6] - BarWidth * 0.5f, -9f), new Vector2(BarWidth, 8f), "Fill").rectTransform;
            row.Fill.pivot = new Vector2(0f, 0.5f);
            row.Fill.localScale = new Vector3(s.FillBefore, 1f, 1f);
            // Como le fue en cada partida de la sesion: una barrita por partida, la ultima resaltada.
            int most = 1;
            foreach (int points in s.History) most = Mathf.Max(most, points);
            for (int i = 0; i < s.History.Length; i++)
            {
                float height = Mathf.Max(3f, 28f * s.History[i] / most);
                UiKit.Box(t, i == s.History.Length - 1 ? UiKit.Accent : new Color(1f, 1f, 1f, 0.35f),
                    new Vector2(x[7] - 48f + i * 13f, -14f + height * 0.5f), new Vector2(10f, height), "Bar");
            }
            row.Total = UiKit.Label(t, s.Before.ToString(), 19, new Vector2(x[8], 6f), new Vector2(120f, 24f));
            UiKit.Label(t, s.Wins + "/" + s.Matches + " ganadas", 11, new Vector2(x[8], -12f), new Vector2(120f, 16f), UiKit.Soft);
            return row;
        }

        public void Tick(float remaining, int ready, int people, bool advancing)
        {
            _total = Mathf.Max(_total, remaining);
            _clock.localScale = new Vector3(Mathf.Clamp01(remaining / _total), 1f, 1f);
            _countdown.text = advancing ? "¡A LA SIGUIENTE!" : $"Siguiente partida en {Mathf.CeilToInt(remaining)} s" + (people > 1 ? $"  ·  listos {ready}/{people}" : "");
            _button.text = advancing ? "CARGANDO..." : _pressed && people > 1 ? "ESPERANDO A LOS DEMÁS..." : _age < ReadSeconds ? $"{_label}  ({Mathf.CeilToInt(ReadSeconds - _age)})" : _label;
            _button.fontSize = _pressed && people > 1 ? 24 : 30;
        }

        private void Update()
        {
            if (Tall.Now != _tall)   // se giro el equipo: la tabla se arma de nuevo
            {
                foreach (Transform child in transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
                _rows.Clear();
                Array.Clear(_sparks, 0, _sparks.Length);
                _rebuild();
                return;
            }
            float delta = Time.unscaledDeltaTime;
            _age += delta;
            float count = Mathf.Clamp01((_age - CountAt) / CountSeconds), move = Mathf.SmoothStep(0f, 1f, (_age - MoveAt) / 0.7f);
            if (count > 0f && count < 1f && _age >= _tickAt) { _tickAt = _age + 0.09f; UiSounds.Play(Cue.Tick); }
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                Standing s = row.Data;
                float enter = Mathf.SmoothStep(0f, 1f, (_age - i * 0.07f) / 0.4f);
                row.Root.anchoredPosition = new Vector2((1f - enter) * 1200f, Mathf.Lerp(row.FromY, row.ToY, move));
                row.Points.text = Mathf.RoundToInt(s.Match.Points * count).ToString();
                row.Total.text = (s.Before + Mathf.RoundToInt(Mathf.Max(0, s.Match.Points) * count)).ToString();
                Level(row, count);
                if (!row.Ranked && _age >= MoveAt) Rank(row);
                if (row.Ranked) row.Arrow.rectTransform.localScale = Vector3.one * (1f + 0.35f * Mathf.Max(0f, 1f - (_age - MoveAt) * 2f));
            }
            _next.transform.localScale = Vector3.one * (_pressed ? 1f : 1f + 0.035f * Mathf.Sin(_age * 5f));
            for (int i = 0; i < _sparks.Length; i++)
            {
                Spark spark = _sparks[i];
                if (spark == null || spark.Life <= 0f) continue;
                spark.Life -= delta;
                spark.Speed.y -= 500f * delta;
                spark.Image.rectTransform.anchoredPosition += spark.Speed * delta;
                spark.Image.rectTransform.Rotate(0f, 0f, 400f * delta);
                Color c = spark.Image.color;
                c.a = Mathf.Clamp01(spark.Life * 2f);
                spark.Image.color = c;
                if (spark.Life <= 0f) spark.Image.enabled = false;
            }
        }

        /// <summary>La barra avanza con los puntos; si da la vuelta, sube el nivel con fuegos.</summary>
        private void Level(Row row, float count)
        {
            Standing s = row.Data;
            float from = s.LevelBefore + s.FillBefore, to = s.LevelNow + s.FillNow, now = Mathf.Lerp(from, to, count);
            int level = count >= 1f ? s.LevelNow : Mathf.FloorToInt(now);
            row.Fill.localScale = new Vector3(Mathf.Clamp01(count >= 1f ? s.FillNow : now - level), 1f, 1f);
            if (level > s.LevelBefore)
            {
                row.Level.text = "¡SUBE DE NIVEL! " + level;
                row.Level.color = new Color(1f, 0.85f, 0.2f);
                row.Level.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Abs(Mathf.Sin(_age * 6f)));
                if (row.Leveled) return;
                row.Leveled = true;
                Burst(row.Root.anchoredPosition + new Vector2(130f, 0f), 18);
                if (s.Match.Local) UiSounds.Play(Cue.LevelUp);
            }
            else row.Level.text = "NV " + level;
        }

        private void Rank(Row row)
        {
            row.Ranked = true;
            int climbed = row.Data.Climbed;
            if (climbed == 0) return;
            bool up = climbed > 0;
            Color color = up ? new Color(0.3f, 0.95f, 0.45f) : new Color(1f, 0.35f, 0.35f);
            row.Arrow.color = color;
            row.Arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, up ? 0f : 180f);
            row.Change.text = Mathf.Abs(climbed).ToString();
            row.Change.color = color;
            if (row.Data.Match.Local) UiSounds.Play(up ? Cue.RankUp : Cue.RankDown);
            if (up) Burst(new Vector2(_tall ? -265f : -440f, row.ToY), 10);
        }

        /// <summary>Papelitos; son siempre los mismos, se reciclan.</summary>
        private void Burst(Vector2 at, int count)
        {
            for (int n = 0; n < count; n++)
            {
                int i = _nextSpark++ % _sparks.Length;
                Spark spark = _sparks[i] ?? (_sparks[i] = new Spark { Image = UiKit.Box(_back, Color.white, at, new Vector2(8f, 8f), "Spark") });
                spark.Image.enabled = true;
                spark.Image.transform.SetAsLastSibling();
                spark.Image.color = Color.HSVToRGB(UnityEngine.Random.value, 0.65f, 1f);
                spark.Image.rectTransform.anchoredPosition = at;
                spark.Speed = new Vector2(UnityEngine.Random.Range(-190f, 190f), UnityEngine.Random.Range(60f, 300f));
                spark.Life = UnityEngine.Random.Range(0.5f, 1f);
            }
        }

        private static Sprite Triangle()
        {
            if (_triangle != null) return _triangle;
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    texture.SetPixel(x, y, Mathf.Abs(x - 7.5f) <= (15 - y) * 0.5f ? Color.white : Color.clear);
            texture.Apply();
            return _triangle = Sprite.Create(texture, new Rect(0f, 0f, 16f, 16f), new Vector2(0.5f, 0.5f));
        }
    }
}
