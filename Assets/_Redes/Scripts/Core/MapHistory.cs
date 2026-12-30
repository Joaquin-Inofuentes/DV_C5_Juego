using System.Collections.Generic;
using UnityEngine;

namespace Redes.Core
{
    /// <summary>
    /// Mapas ya jugados (queda guardado en el navegador). El mapa al azar sale solo de los que faltan; cuando se
    /// jugaron todos, a mano o al azar, la cuenta empieza de nuevo.
    /// </summary>
    public static class MapHistory
    {
        private const string Key = "mapasJugados";

        private static HashSet<int> Load()
        {
            var played = new HashSet<int>();
            foreach (string part in PlayerPrefs.GetString(Key, "").Split(','))
                if (int.TryParse(part, out int id)) played.Add(id);
            return played;
        }

        public static int Pick(IReadOnlyList<int> all)
        {
            HashSet<int> played = Load();
            var left = new List<int>();
            foreach (int id in all) if (!played.Contains(id)) left.Add(id);
            return left.Count > 0 ? left[Random.Range(0, left.Count)] : all[Random.Range(0, all.Count)];
        }

        public static void Played(int id, IReadOnlyList<int> all)
        {
            HashSet<int> played = Load();
            played.Add(id);
            bool complete = true;
            foreach (int map in all) complete &= played.Contains(map);
            if (complete) played.Clear();
            PlayerPrefs.SetString(Key, string.Join(",", played));
            PlayerPrefs.Save();
        }
    }
}
