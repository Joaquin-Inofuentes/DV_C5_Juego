using UnityEngine;

namespace Redes.Core
{
    /// <summary>El nombre de la persona: uno de guerrero al azar o el que escriba. Queda guardado.</summary>
    public static class PlayerName
    {
        private const string Key = "nombre";

        public static readonly string[] Pool =
        {
            "Perforador", "Terminator", "Chuky", "Rambo", "Metralleta", "Balazo", "Pólvora", "Gatillo Loco", "Francotirador", "Demoledor",
            "Trueno", "Relámpago", "Piraña", "Tiburón", "Escorpión", "Cobra", "Víbora", "Lobo Feroz", "Pantera", "Halcón",
            "Tanque", "Bazuca", "Granada", "Dinamita", "Cañonazo", "Martillo", "Machete", "Cuchillas", "Torpedo", "Misil",
            "Sombra", "Fantasma", "Zombi Killer", "Calavera", "Verdugo", "Pesadilla", "Caos", "Furia", "Venganza", "Apocalipsis",
            "Capitán Plomo", "Sargento Bala", "Doctor Boom", "El Carnicero", "La Parca", "Mad Max", "Predator", "Robocop", "Depredador", "Kamikaze",
            "Pistolero", "Forajido", "Mercenario", "Comando", "Ninja", "Samurái", "Vikingo", "Bárbaro", "Gladiador", "Titán"
        };

        private static string _current;

        public static string Current
        {
            get
            {
                if (_current != null) return _current;
                string name = MatchSetup.CleanName(RedesLog.ReadArgument("-nombre") ?? PlayerPrefs.GetString(Key, ""));
                if (name.Length == 0) Set(name = Other(""));
                return _current = name;
            }
        }

        public static void Set(string name)
        {
            name = MatchSetup.CleanName(name);
            if (name.Length == 0) return;
            _current = name;
            PlayerPrefs.SetString(Key, name);
            PlayerPrefs.Save();
        }

        /// <summary>Un nombre al azar distinto del dado y que no este ocupado.</summary>
        public static string Other(string not, System.Func<string, bool> taken = null)
        {
            int start = Random.Range(0, Pool.Length);
            for (int i = 0; i < Pool.Length; i++)
            {
                string name = Pool[(start + i) % Pool.Length];
                if (name != not && (taken == null || !taken(name))) return name;
            }
            return Pool[start];
        }
    }
}
