namespace Redes.Core
{
    public enum Mode { Solo = 0, Teams = 1, Flags = 2, Escort = 3, Survival = 4, Campaign = 5, Moba = 6, Rts = 7, Versus = 8 }

    /// <summary>
    /// Que se juega y con cuantos. Lo elige quien arranca la partida; en linea viaja en las propiedades de la sala.
    /// Cada soldado ocupa un puesto (0..7): de el salen su equipo y su color.
    /// </summary>
    public static class MatchSetup
    {
        public const int MaxSoldiers = 8, CampaignLevels = 18;
        public const string ModeKey = "mode", SizeKey = "size", BotsKey = "bots";

        /// <summary>Elegido en el menu.</summary>
        public static Mode Selected = (Mode)Arg("-modo", (int)Mode.Teams);
        public static int SelectedSize = Arg("-jug", 4);
        /// <summary>Completar los puestos libres con aliados y rivales manejados por la IA.</summary>
        public static bool SelectedBots = Arg("-bots", 1) != 0;

        /// <summary>El de la partida en curso.</summary>
        public static Mode Active = Mode.Teams;
        public static int Size = 4;
        public static bool Bots = true;
        /// <summary>Nivel de la campana (0..2); sobrevive a la recarga de la escena.</summary>
        public static int Level = Arg("-nivel", UnityEngine.PlayerPrefs.GetInt("campaign", 0));

        /// <summary>Capitulo del RTS (0: escaramuza).</summary>
        /// <summary>Capitulos y bando propio de la historia del RTS: los usa tambien Modes.Story.</summary>
        public const int StoryChapterCount = 10, StoryAllies = 4;

        public static int RtsLevel = UnityEngine.Mathf.Clamp(Arg("-nivel", UnityEngine.PlayerPrefs.GetInt("rts", 1)), 0, StoryChapterCount);

        /// <summary>Atajo de pruebas: -modo, -jug, -bots y -nivel (o ?modo=... en la pagina).</summary>
        private static int Arg(string name, int fallback) => int.TryParse(RedesLog.ReadArgument(name), out int value) ? value : fallback;

        private static readonly string[] Names = { "SOLOS", "EQUIPOS", "BANDERAS", "LA LIMUSINA", "SUPERVIVENCIA ZOMBIE", "CAMPAÑA ZOMBIE", "CARRILES MOBA", "ESTRATEGIA RTS", "VERSUS" };

        public static string Name(Mode mode) => Names[(int)mode];

        public const int MaxNameLength = 22;   // la red guarda 32 y los repetidos agregan " 2"

        /// <summary>Nombre que se puede mostrar y mandar: sin etiquetas, emojis ni '#', y corto.</summary>
        public static string CleanName(string name)
        {
            if (name == null) return "";
            var clean = new System.Text.StringBuilder();
            foreach (char c in name)
                if (!char.IsControl(c) && !char.IsSurrogate(c) && c != '<' && c != '>' && c != '#' && c != '|' && c != ';' && c != ',') clean.Append(c);
            string result = clean.ToString().Trim();
            return result.Length > MaxNameLength ? result.Substring(0, MaxNameLength).Trim() : result;
        }

        /// <summary>Equipo que quiere la persona de este aparato en los modos con dos bandos.</summary>
        public static PlayerTeam PreferredTeam
        {
            get => UnityEngine.PlayerPrefs.GetInt("equipo", 0) == 1 ? PlayerTeam.Red : PlayerTeam.Blue;
            set { UnityEngine.PlayerPrefs.SetInt("equipo", value == PlayerTeam.Red ? 1 : 0); UnityEngine.PlayerPrefs.Save(); }
        }

        /// <summary>Modos con dos bandos donde una persona puede estar en cualquiera.</summary>
        public static bool HasSides(Mode mode) => mode == Mode.Teams || mode == Mode.Flags || mode == Mode.Escort || mode == Mode.Moba || (mode == Mode.Rts && RtsLevel == 0);

        public static bool IsZombies(Mode mode) => IsCoop(mode) || mode == Mode.Versus;
        /// <summary>Todos del mismo lado contra la horda.</summary>
        public static bool IsCoop(Mode mode) => mode == Mode.Survival || mode == Mode.Campaign;
        public static bool Coop => IsCoop(Active);
        /// <summary>Versus: se invierte en cada revancha quien sobrevive y quien es infectado.</summary>
        public static int Sides;
        public static bool Zombies => IsZombies(Active);
        public static bool IsWar(Mode mode) => mode == Mode.Moba || mode == Mode.Rts;
        public static bool War => IsWar(Active);

        /// <summary>Todos los modos admiten hasta 8.</summary>
        public static int MaxSize(Mode mode) => mode == Mode.Rts && RtsLevel > 0 ? StoryAllies : MaxSoldiers;
        public static int MinSize(Mode mode) => IsCoop(mode) || (mode == Mode.Rts && RtsLevel > 0) ? 1 : 2;

        /// <summary>De a cuanto sube y baja la cantidad: en RTS de a dos, para que los bandos queden parejos.</summary>
        public static int SizeStep(Mode mode) => mode == Mode.Rts && RtsLevel == 0 ? 2 : 1;

        public static int FitSize(Mode mode, int size)
        {
            size = UnityEngine.Mathf.Clamp(size, MinSize(mode), MaxSize(mode));
            return size - (SizeStep(mode) == 2 ? size % 2 : 0);
        }

        public static void Apply(Mode mode, int size, bool bots)
        {
            Active = mode;
            Size = FitSize(mode, size);
            Bots = bots;
        }

        /// <summary>Puestos pares azules, impares rojos; en zombies todos juntos y en solos nadie.</summary>
        public static PlayerTeam TeamOf(int seat)
        {
            if (Active == Mode.Solo) return PlayerTeam.None;
            if (Active == Mode.Versus) return (seat + Sides) % 2 == 0 ? PlayerTeam.Blue : PlayerTeam.Red;   // azul sobrevive, rojo es infectado
            if (Active == Mode.Rts && RtsLevel > 0) return seat < StoryAllies ? PlayerTeam.Blue : PlayerTeam.Red;   // historia: las personas contra la IA
            if (Zombies) return PlayerTeam.Blue;
            return seat % 2 == 0 ? PlayerTeam.Blue : PlayerTeam.Red;
        }

        public static int ScoreToWin =>
            Active == Mode.Flags ? 3 : Active == Mode.Solo ? 10 : Active == Mode.Teams ? 5 * ((Size + 1) / 2) : 0;

        /// <summary>Ninguna partida pasa de los cuatro minutos.</summary>
        public static float Seconds => Active == Mode.Flags || Active == Mode.Escort || Active == Mode.Versus || Zombies || War ? 240f : 180f;

        public static string Summary(Mode mode, int size, bool bots)
        {
            if (mode == Mode.Rts && RtsLevel > 0) return "HISTORIA RTS " + RtsLevel + "  " + size + " VS " + size + (bots ? "  +IA" : "");
            string people = mode == Mode.Solo ? size + " JUGADORES" : IsCoop(mode) ? size + " SOBREVIVIENTES" : (size + 1) / 2 + " VS " + size / 2;
            return Name(mode) + "  " + people + (bots ? "  +IA" : "");
        }
    }
}
