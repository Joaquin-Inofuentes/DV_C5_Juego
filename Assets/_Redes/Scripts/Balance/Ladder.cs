using System;
using System.Collections.Generic;

namespace Redes.Balance
{
    /// <summary>Lo que una persona (o bot) hizo en una partida.</summary>
    public struct MatchLine
    {
        public string Name;
        public int Kills, Deaths, Streak, Points;
        public bool Won, Local;
        public int Side;   // 0 sin equipo, 1 azul, 2 rojo
    }

    /// <summary>Como quedo en la sesion despues de sumar esa partida.</summary>
    public class Standing
    {
        public MatchLine Match;
        public int Total, Before, Wins, Matches;
        public int RankNow, RankBefore;      // 1 = primero; RankBefore 0 = recien llega
        public int LevelNow, LevelBefore;
        public float FillBefore, FillNow;    // avance dentro del nivel, 0..1
        public int[] History;                // puntos de las ultimas partidas
        public bool LevelUp => LevelNow > LevelBefore;
        public int Climbed => RankBefore == 0 ? 0 : RankBefore - RankNow;   // positivo sube, negativo baja
    }

    /// <summary>
    /// La tabla de la sesion (modelo puro, sin Unity): puntos acumulados, niveles y puestos. Quien cuenta para
    /// la tabla lo decide <see cref="Counted"/>: los bots solo cuando hay una sola persona.
    /// </summary>
    public class Ladder
    {
        public const int FirstLevel = 300, LevelStep = 150, HistoryLength = 8;

        private class Record { public int Total, Wins; public readonly List<int> History = new List<int>(); public int Matches; }
        private readonly Dictionary<string, Record> _records = new Dictionary<string, Record>();

        public static List<MatchLine> Counted(IReadOnlyList<MatchLine> all, IReadOnlyList<bool> isBot)
        {
            int people = 0;
            for (int i = 0; i < all.Count; i++) if (!isBot[i]) people++;
            var list = new List<MatchLine>();
            for (int i = 0; i < all.Count; i++) if (people < 2 || !isBot[i]) list.Add(all[i]);
            return list;
        }

        /// <summary>Puntos que pide pasar del nivel dado al siguiente.</summary>
        public static int Needed(int level) => FirstLevel + LevelStep * (level - 1);

        public static int Level(int total, out float fill)
        {
            int level = 1, left = Math.Max(0, total);
            while (left >= Needed(level)) left -= Needed(level++);
            fill = left / (float)Needed(level);
            return level;
        }

        /// <summary>Suma la partida y devuelve las posiciones, del primero al ultimo de la sesion.</summary>
        public List<Standing> Add(IReadOnlyList<MatchLine> lines)
        {
            var table = new List<Standing>();
            foreach (MatchLine line in lines)
            {
                bool known = _records.TryGetValue(line.Name, out Record record);
                if (!known) _records[line.Name] = record = new Record();
                var standing = new Standing { Match = line, Before = record.Total, RankBefore = known ? 1 : 0 };
                standing.LevelBefore = Level(record.Total, out standing.FillBefore);
                record.Total += Math.Max(0, line.Points);
                record.Matches++;
                if (line.Won) record.Wins++;
                record.History.Add(line.Points);
                if (record.History.Count > HistoryLength) record.History.RemoveAt(0);
                standing.Total = record.Total;
                standing.Wins = record.Wins;
                standing.Matches = record.Matches;
                standing.History = record.History.ToArray();
                standing.LevelNow = Level(record.Total, out standing.FillNow);
                table.Add(standing);
            }
            // Puesto anterior: entre los que ya habian jugado, ordenados por lo que tenian.
            var old = table.FindAll(s => s.RankBefore > 0);
            old.Sort((a, b) => Compare(b.Before, a.Before, a, b));
            for (int i = 0; i < old.Count; i++) old[i].RankBefore = i + 1;
            table.Sort((a, b) => Compare(b.Total, a.Total, a, b));
            for (int i = 0; i < table.Count; i++) table[i].RankNow = i + 1;
            return table;
        }

        private static int Compare(int first, int second, Standing a, Standing b) =>
            first != second ? first.CompareTo(second) : string.CompareOrdinal(a.Match.Name, b.Match.Name);
    }
}
