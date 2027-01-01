// Ejecuta el modelo real de Assets/_Redes/Scripts/Balance con entradas inventadas y escribe los CSV y WAV
// que dibuja plot.py. Con --check comprueba las V de Docs/GRAFICAS_PROPUESTA.md.
// Uso: Sim [--check] [carpeta de salida]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Redes.Balance;

internal static class Sim
{
    private const float Step = 0.5f;          // igual que DifficultyDirector
    private const float BotsHalf = 90f;       // mitad de una partida de 3 minutos

    private sealed class Row { public float T, Team, Smooth, Adjust, Health, Speed, Damage, Count, Wave, Spawn, Bots; public int Downs; }

    private static readonly Dictionary<string, List<Row>> Runs = new Dictionary<string, List<Row>>();
    private static string _out = ".";
    private static int _failed;

    private static int Main(string[] args)
    {
        bool check = args.Contains("--check");
        _out = args.FirstOrDefault(a => !a.StartsWith("--")) ?? ".";
        Directory.CreateDirectory(_out);

        Run("medio", 900f, 240f, t => 0.70f);
        Run("fuerte", 900f, 240f, t => 1.00f);
        Run("debil", 900f, 240f, t => 0.10f);
        Run("bots_medio", 180f, BotsHalf, t => 0.70f);
        Run("bots_fuerte", 180f, BotsHalf, t => 1.00f);
        Run("bots_debil", 180f, BotsHalf, t => 0.10f);
        Run("escalon", 200f, 240f, t => t < 40f ? 0.70f : t < 140f ? 1.00f : 0.10f);
        Run("partido", 600f, 240f, Match, t => t == 190f || t == 205f || t == 225f ? 1 : 0);

        Csv("ritmo", "s,pace", Enumerable.Range(0, 801).Select(i => Line(i / 10f, DifficultyModel.Pace(i / 10f))));
        Csv("objetivo", "health,d0,d1,d2", Enumerable.Range(0, 101).Select(i =>
            Line(i / 100f, DifficultyModel.Target(i / 100f, 0f), DifficultyModel.Target(i / 100f, 1f), DifficultyModel.Target(i / 100f, 2f))));
        Csv("racha", "spree,bonus", Enumerable.Range(0, 26).Select(s => Line(s, StreakRules.Bonus(s))));
        List<float[]> timeline = StreakTimeline();
        Csv("racha_tiempo", "t,spree,bonus,kill", timeline.Select(r => Line(r)));
        Csv("voces", "n,entry_db,sum_db,raw_db", Enumerable.Range(0, 12).Select(n => Line(n, Db(AudioRules.EntryGain(n)), SumDb(n + 1), Power(n + 1))));
        Constants();

        Wav("fail", SoundShapes.Fail(22050));
        Wav("punch", SoundShapes.Punch(22050));
        Wav("spree", SoundShapes.Spree(22050));
        Wav("tick", SoundShapes.Tick(22050));
        Wav("levelup", SoundShapes.LevelUp(22050));
        Wav("rankup", SoundShapes.RankUp(22050));
        Wav("rankdown", SoundShapes.RankDown(22050));
        Wav("go", SoundShapes.Go(22050));

        if (!check) return 0;
        Checks(timeline);
        Console.WriteLine(_failed == 0 ? "Modelo: todas las comprobaciones OK" : "Modelo: " + _failed + " comprobaciones FALLAN");
        return _failed == 0 ? 0 : 1;
    }

    // Escenarios

    private static float Match(float t)
    {
        if (t < 150f) return 0.95f - 0.10f * ((t % 20f) / 20f);
        if (t < 210f) return Math.Max(0.15f, 0.90f - (t - 150f) * 0.0125f);
        if (t < 250f) return 0.15f;
        return Math.Min(0.90f, 0.15f + (t - 250f) * 0.006f);
    }

    private static void Run(string name, float seconds, float half, Func<float, float> health, Func<float, int> downs = null)
    {
        var model = new DifficultyModel();
        model.Reset(half);
        var rows = new List<Row> { Snapshot(model, 0f, health(0f), 0) };   // t = 0, antes del primer Step
        for (int i = 1; i * Step <= seconds; i++)
        {
            float t = i * Step, h = health(t);
            int fallen = downs == null ? 0 : downs(t);
            model.Step(Step, t, h, fallen);
            rows.Add(Snapshot(model, t, h, fallen));
        }
        Runs[name] = rows;
        Csv(name, "t,team,smooth,adjust,health,speed,damage,count,wave,spawn,bots,downs", rows.Select(r =>
            Line(r.T, r.Team, r.Smooth, r.Adjust, r.Health, r.Speed, r.Damage, r.Count, r.Wave, r.Spawn, r.Bots, r.Downs)));
    }

    private static Row Snapshot(DifficultyModel m, float t, float team, int downs) => new Row
    {
        T = t, Team = team, Smooth = m.TeamHealth < 0f ? team : m.TeamHealth, Adjust = m.Adjust, Health = m.EnemyHealth,
        Speed = m.EnemySpeed, Damage = m.EnemyDamage, Count = m.EnemyCount, Wave = m.WaveSize, Spawn = MeanSpawn(m), Bots = m.BotSkill, Downs = downs
    };

    /// <summary>Ritmo de aparicion medio de un ciclo de oleada, con los topes del juego.</summary>
    private static float MeanSpawn(DifficultyModel m)
    {
        double sum = 0;
        const int n = 400;
        for (int i = 0; i < n; i++) sum += m.SpawnRate((i + 0.5f) * DifficultyModel.WaveSeconds / n);
        return (float)(sum / n);
    }

    /// <summary>Bajas cada 2 s de 0 a 38 (20), nada hasta 56, y 5 mas de 56 a 64. Filas: t, racha, bono, baja.</summary>
    private static List<float[]> StreakTimeline()
    {
        var rows = new List<float[]>();
        int spree = 0, last = -1, window = (int)Math.Round(StreakRules.Seconds * 10f);
        for (int i = 0; i <= 800; i++)
        {
            bool kill = i % 20 == 0 && (i <= 380 || (i >= 560 && i <= 640));
            if (kill)
            {
                spree = StreakRules.AfterKill(spree, last < 0 || i - last >= window);
                last = i;
            }
            float remaining = last < 0 ? 0f : Math.Max(0, window - (i - last)) / 10f;
            rows.Add(new[] { i / 10f, spree, StreakRules.Bonus(spree, remaining), kill ? 1f : 0f });
        }
        return rows;
    }

    private static float Db(float gain) => (float)(20.0 * Math.Log10(gain));
    private static float Power(double sum) => (float)(10.0 * Math.Log10(sum));
    private static float SumDb(int sounds) => Power(Enumerable.Range(0, sounds).Sum(k => Math.Pow(AudioRules.EntryGain(k), 2)));

    private static void Constants()
    {
        var values = new (string, float)[]
        {
            ("comfort_low", DifficultyModel.ComfortLow), ("comfort_high", DifficultyModel.ComfortHigh),
            ("lowest", DifficultyModel.Lowest), ("highest", DifficultyModel.Highest), ("grace", DifficultyModel.GraceSeconds),
            ("wave", DifficultyModel.WaveSeconds), ("build", DifficultyModel.BuildSeconds), ("peak", DifficultyModel.PeakSeconds),
            ("streak_every", StreakRules.Every), ("streak_seconds", StreakRules.Seconds), ("rise", StreakRules.RiseSeconds),
            ("fade", StreakRules.FadeSeconds), ("speed_per_tier", StreakRules.SpeedPerTier), ("max_tier", StreakRules.MaxTier),
            ("combo_haste", StreakRules.ComboCap * StreakRules.ComboPerKill), ("frenzy_haste", StreakRules.FrenzyHaste),
            ("max_haste", StreakRules.MaxHaste), ("same_clip_gap", AudioRules.SameClipGap)
        };
        Csv("constantes", "name,value", values.Select(v => v.Item1 + "," + F(v.Item2)));
    }

    // Salida

    private static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
    private static string Line(params float[] values) => string.Join(",", values.Select(F));
    private static void Csv(string name, string header, IEnumerable<string> lines) =>
        File.WriteAllLines(Path.Combine(_out, name + ".csv"), new[] { header }.Concat(lines));

    private static void Wav(string name, float[] samples)
    {
        const int rate = 22050;
        using (var w = new BinaryWriter(File.Create(Path.Combine(_out, name + ".wav"))))
        {
            w.Write("RIFF".ToCharArray()); w.Write(36 + samples.Length * 2); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(samples.Length * 2);
            foreach (float s in samples) w.Write((short)Math.Round(Math.Max(-1f, Math.Min(1f, s)) * 32767f));
        }
    }

    // Comprobaciones: describen el diseno actual (mas exigente que la propuesta original, a pedido de quien juega).

    private static void Check(string id, bool ok, string detail)
    {
        if (!ok) _failed++;
        Console.WriteLine((ok ? "OK    " : "FALLA ") + id + "  " + detail);
    }

    private static bool Near(float a, float b, float tolerance = 0.001f) => Math.Abs(a - b) <= tolerance;
    private static bool Within(float v, float min, float max) => v >= min - 0.001f && v <= max + 0.001f;
    private static Row At(string run, float t) => Runs[run].First(r => Near(r.T, t));
    private static float First(string run, float from, Func<Row, bool> when) =>
        Runs[run].Where(r => r.T >= from && when(r)).Select(r => r.T).DefaultIfEmpty(-1f).First();
    private static IEnumerable<(Row a, Row b)> Steps(string run) => Runs[run].Zip(Runs[run].Skip(1), (a, b) => (a, b));
    private static string S(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    private static void Checks(List<float[]> timeline)
    {
        // Grafica 1
        float p60 = DifficultyModel.Progress(60f, 240f), p240 = DifficultyModel.Progress(240f, 240f);
        bool rising = Enumerable.Range(1, 3600).All(t => DifficultyModel.Progress(t, 240f) > DifficultyModel.Progress(t - 1, 240f) && DifficultyModel.Progress(t, 240f) < 1f);
        Check("V1.1", p60 <= 0.07f && Near(p240, 0.5f) && rising, "P(60)=" + S(p60) + " P(240)=" + S(p240) + " creciente y < 1: " + rising);
        Row m = At("medio", 600f);
        Check("V1.2", Near(m.Health, 1.52f, 0.01f) && Near(m.Speed, 1.17f, 0.01f) && Near(m.Damage, 0.74f, 0.01f) && Near(m.Count, 1.69f, 0.01f),
            "t=600 vida=" + S(m.Health) + " vel=" + S(m.Speed) + " dano=" + S(m.Damage) + " cantidad=" + S(m.Count));
        var all = Runs["medio"].Concat(Runs["fuerte"]).Concat(Runs["debil"]).ToList();
        Check("V1.3", all.All(r => r.Damage <= 1.4f && r.Health <= 2.1f && r.Count <= 2.6f && r.Speed <= 1.3f),
            "max dano=" + S(all.Max(r => r.Damage)) + " vida=" + S(all.Max(r => r.Health)) + " cantidad=" + S(all.Max(r => r.Count)) + " vel=" + S(all.Max(r => r.Speed)));
        Check("V1.4", Steps("medio").All(s => s.b.Health >= s.a.Health - 1e-6f && s.b.Speed >= s.a.Speed - 1e-6f && s.b.Count >= s.a.Count - 1e-6f && s.b.Damage <= s.a.Damage + 1e-6f),
            "medio: vida, velocidad y cantidad no bajan; dano no sube");
        Row f = At("fuerte", 15f);
        Check("V1.5", Within(f.Health, 0.99f, 1.1f) && Within(f.Damage, 0.99f, 1.1f) && Within(f.Count, 0.99f, 1.1f),
            "fuerte t=15 vida=" + S(f.Health) + " dano=" + S(f.Damage) + " cantidad=" + S(f.Count));
        var bots = Runs["bots_medio"].Concat(Runs["bots_fuerte"]).Concat(Runs["bots_debil"]).ToList();
        Check("V1.6", Near(At("bots_medio", 0f).Bots, 0.85f, 0.005f) && Near(At("bots_medio", 180f).Bots, 1.09f, 0.01f) && bots.All(r => Within(r.Bots, 0.55f, 1.65f)),
            "bots t=0 " + S(At("bots_medio", 0f).Bots) + " t=180 " + S(At("bots_medio", 180f).Bots) + " rango " + S(bots.Min(r => r.Bots)) + "-" + S(bots.Max(r => r.Bots)));

        // Grafica 2
        var early = Runs["escalon"].Where(r => r.T <= 40f).ToList();
        Check("V2.1", early.All(r => Near(r.Adjust, 1f)), "ajuste hasta t=40 entre " + S(early.Min(r => r.Adjust)) + " y " + S(early.Max(r => r.Adjust)));
        float up = First("escalon", 0f, r => r.Adjust >= 1.149f), down = First("escalon", 140f, r => r.Adjust <= 0.72f);
        Check("V2.2", Within(up, 45f, 66f), "primer ajuste >= 1,149 en t=" + up);
        Check("V2.3", Within(down, 150f, 158f), "primer ajuste <= 0,72 tras t=140 en t=" + down);
        var steps = Runs.Keys.SelectMany(Steps).ToList();
        float rise = steps.Max(s => s.b.Adjust - s.a.Adjust), fall = steps.Max(s => s.a.Adjust - s.b.Adjust);
        Check("V2.4", rise <= DifficultyModel.HardenPerSecond * Step + 0.0001f && fall <= DifficultyModel.EasePerSecond * Step + 0.0001f
            && Runs.Values.SelectMany(r => r).All(r => Within(r.Adjust, DifficultyModel.Lowest, DifficultyModel.Highest)),
            "mayor subida " + rise.ToString("0.0000", CultureInfo.InvariantCulture) + " mayor bajada " + fall.ToString("0.0000", CultureInfo.InvariantCulture));
        Check("V2.5", At("fuerte", 30f).Adjust <= 1.2f && At("fuerte", 62f).Adjust >= 1.2f,
            "fuerte t=30 " + S(At("fuerte", 30f).Adjust) + " t=62 " + S(At("fuerte", 62f).Adjust));

        // Grafica 3
        var game = Runs["partido"];
        float opening = game.Where(r => r.T < 150f).Max(r => r.Adjust);
        Check("V3.1", At("partido", 30f).Adjust <= 1.1f && opening <= 1.4f, "t=30 " + S(At("partido", 30f).Adjust) + " maximo antes de 150 " + S(opening));
        var sunk = game.Where(r => r.T >= 215f && r.T <= 250f).ToList();
        Check("V3.2", sunk.All(r => r.Adjust <= 0.72f), "maximo entre 215 y 250: " + S(sunk.Max(r => r.Adjust)));
        float back = First("partido", 250.5f, r => r.Adjust >= 0.999f);
        Check("V3.3", Within(back, 355f, 370f), "vuelve a 1,00 en t=" + back);
        Check("V3.4", game.All(r => r.Damage <= 1.4f) && sunk.All(r => r.Damage <= 0.62f),
            "dano maximo " + S(game.Max(r => r.Damage)) + ", entre 215 y 250 " + S(sunk.Max(r => r.Damage)));
        Row end = At("partido", 600f);
        Check("V3.5", Near(end.Health, 1.92f, 0.03f) && Near(end.Count, 2.32f, 0.03f) && Near(end.Damage, 1.02f, 0.03f),
            "t=600 vida=" + S(end.Health) + " cantidad=" + S(end.Count) + " dano=" + S(end.Damage));

        // Grafica 4
        double mean = Enumerable.Range(0, 4000).Average(i => (double)DifficultyModel.Pace(i / 100f));
        Check("V4.1", Math.Abs(mean - 1.0) <= 0.002, "media del ciclo " + mean.ToString("0.0000", CultureInfo.InvariantCulture));
        Func<float, float> pace = DifficultyModel.Pace;
        Check("V4.2", Near(pace(0f), 0.9f) && pace(23.99f) >= 1.29f && Near(pace(26f), 1.6f) && Near(pace(30f), 0.6f) && Near(pace(40f), pace(0f)),
            "0:" + S(pace(0f)) + " 23,99:" + S(pace(23.99f)) + " 26:" + S(pace(26f)) + " 30:" + S(pace(30f)) + " 40:" + S(pace(40f)));
        // Extremos del ajuste y del tiempo: equipo intacto o hundido, al principio y muy tarde.
        float low = float.MaxValue, high = float.MinValue;
        foreach (float health in new[] { 0f, 0.1f, 0.7f, 1f })
        {
            var model = new DifficultyModel();
            for (int i = 1; i <= 7200; i++)
            {
                model.Step(Step, i * Step, health, 0);
                if (i % 20 != 0) continue;
                for (int s = 0; s < 160; s++) { float rate = model.SpawnRate(s * 0.5f); low = Math.Min(low, rate); high = Math.Max(high, rate); }
            }
        }
        Check("V4.3", Within(low, 0.4f, 3f) && Within(high, 0.4f, 3f), "SpawnRate entre " + S(low) + " y " + S(high));

        // Grafica 5
        Func<float, float, float> target = (h, d) => DifficultyModel.Target(h, d);
        Check("V5.1", Enumerable.Range(60, 21).All(h => Near(target(h / 100f, 0f), 1f)), "Target(0,60..0,80; 0) = 1");
        Check("V5.2", Near(target(1f, 0f), 1.15f) && Near(target(0.1f, 0f), 0.70f) && Near(target(0f, 0f), 0.64f) && Near(target(1f, 2f), 0.85f)
            && DifficultyModel.Target(1f, 0f, 20f) > 1.5f,
            "(1;0)=" + S(target(1f, 0f)) + " (0,1;0)=" + S(target(0.1f, 0f)) + " (0;0)=" + S(target(0f, 0f)) + " (1;2)=" + S(target(1f, 2f)) + " (1;0;20 bajas/min)=" + S(DifficultyModel.Target(1f, 0f, 20f)));
        Check("V5.3", Enumerable.Range(0, 100).All(h => Enumerable.Range(0, 5).All(d =>
            target((h + 1) / 100f, d) >= target(h / 100f, d) - 1e-6f && target(h / 100f, d + 1) <= target(h / 100f, d) + 1e-6f)), "monotona en vida y caidos");

        // Grafica 6
        float[] expected = { 0f, 0.06f, 0.12f, 0.18f, 0.24f, 0.24f };
        int[] sprees = { 4, 5, 10, 15, 20, 25 };
        Check("V6.1", sprees.Select((s, i) => Near(StreakRules.Bonus(s), expected[i])).All(x => x), string.Join(" ", sprees.Select(s => S(StreakRules.Bonus(s)))));
        Check("V6.2", Near(StreakRules.Bonus(5, 12f), 0f) && Near(StreakRules.Bonus(5, 11.25f), 0.03f) && Near(StreakRules.Bonus(5, 10.5f), 0.06f) && Near(StreakRules.Bonus(6, 12f), 0.06f),
            "entrada del nivel en 1,5 s");
        Check("V6.3", Near(StreakRules.Bonus(20, 4f), 0.24f) && Near(StreakRules.Bonus(20, 2f), 0.12f) && Near(StreakRules.Bonus(20, 0f), 0f), "salida en los ultimos 4 s");
        Check("V6.4", StreakRules.AfterKill(20, true) == 1 && StreakRules.AfterKill(20, false) == 21, "AfterKill");
        float top = timeline.Max(r => r[2]), jump = 0f;
        for (int i = 1; i < timeline.Count; i++) if (timeline[i][3] == 0f) jump = Math.Max(jump, Math.Abs(timeline[i][2] - timeline[i - 1][2]));
        bool empty = timeline.Where(r => r[0] >= 50f && r[0] <= 64f).All(r => Near(r[2], 0f));
        bool small = timeline.Where(r => r[0] >= 64.5f && r[0] <= 75.5f).All(r => r[2] > 0f && r[2] <= 0.061f);
        Check("V6.5", Near(top, 0.24f) && empty && small && jump <= 0.0061f,
            "maximo " + S(top) + ", 0 entre 50 y 64: " + empty + ", (0; 0,06] entre 64,5 y 75,5: " + small + ", mayor cambio sin baja " + jump.ToString("0.0000", CultureInfo.InvariantCulture));
        Check("V6.6", Near(StreakRules.Haste(30, true, 0.24f), 1.6f) && Near(StreakRules.Haste(0, false, 0f), 1f) && Near(StreakRules.Haste(10, false, 0.06f), 1.16f),
            "Haste con tope");

        // Grafica 7 (V7.3 necesita audio.csv: la comprueba medir_audio.py)
        float entry = Db(AudioRules.EntryGain(11));
        Check("V7.1", Near(AudioRules.EntryGain(0), 1f) && Near(entry, -5.74f, 0.02f) && Enumerable.Range(0, 100).All(n => AudioRules.EntryGain(n + 1) <= AudioRules.EntryGain(n)),
            "EntryGain(11) = " + S(entry) + " dB");
        float sum = SumDb(12), raw = Power(12);
        Check("V7.2", Near(sum, 7.74f, 0.05f) && Near(raw, 10.79f, 0.02f), "12 sonidos: " + S(sum) + " dB; sin atenuar " + S(raw) + " dB");
    }
}
