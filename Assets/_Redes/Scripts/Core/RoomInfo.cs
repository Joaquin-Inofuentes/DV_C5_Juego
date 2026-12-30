using System;

namespace Redes.Core
{
    /// <summary>Una sala de la lista, tal como la necesita la vista (sin tipos de la red).</summary>
    public struct RoomInfo
    {
        public const string CreatedKey = "at", ColorKey = "hue", TakenKey = "hues", ConfiguringKey = "cfg";

        public string Session;
        public int Players, Max, Color, TakenColors;
        public bool Configuring;
        public Mode Mode;
        public DateTime Created;

        public string Title => TitleOf(Session);
        public bool Full => Players >= Max;

        /// <summary>Nombre de la sala sin el numero que la hace unica para la red.</summary>
        public static string TitleOf(string session)
        {
            int mark = session.LastIndexOf('#');
            return mark > 0 ? session.Substring(0, mark) : session;
        }
    }
}
