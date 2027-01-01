using Fusion;
using UnityEngine;

namespace Redes.Maps
{
    public enum MapId { City = 0, TrainYard = 1, FuelDepot = 2, LavaForge = 3, FrozenLake = 4, LaserLab = 5, Fields = 6 }

    /// <summary>Catalogo de mapas. La ciudad es la escena original; los otros se arman por codigo, lejos de ella.</summary>
    public static class MapDefs
    {
        public const string SessionKey = "map";
        public const int Count = 6;
        /// <summary>MOBA y RTS usan mapas mucho mas grandes: todo lo armado para 22x17 se estira con esto.</summary>
        /// <summary>Los mapas armados de zombis tambien son mas grandes: entran mas caminos.</summary>
        private static bool Roomy => MapCatalog.Is((int)Active);
        public static float ScaleX => Core.MatchSetup.War ? 1.6f : !Roomy ? 1f : Core.MatchSetup.Zombies ? 1.4f : 1.22f;
        public static float ScaleZ => Core.MatchSetup.War ? 1.5f : !Roomy ? 1f : Core.MatchSetup.Zombies ? 1.35f : 1.2f;
        public static float HalfX => 22f * ScaleX;   // mitad jugable de los mapas armados
        public static float HalfZ => 17f * ScaleZ;

        private static readonly string[] Names = { "CIUDAD", "ESTACIÓN", "DEPÓSITO", "FUNDICIÓN", "LAGO HELADO", "LAB LÁSER", "CAMINO RURAL" };

        /// <summary>El que eligio quien crea la sala (o quien juega en pantalla partida).</summary>
        public static int Selected = int.TryParse(Redes.Core.RedesLog.ReadArgument("-mapa"), out int start) ? Mathf.Clamp(start, 0, MapCatalog.Last) : 0;
        /// <summary>Marcado "al azar" en el selector (lo normal salvo que la direccion pida un mapa).</summary>
        public static bool Random = Redes.Core.RedesLog.ReadArgument("-mapa") == null;
        /// <summary>El de la partida en curso, igual en todos los equipos.</summary>
        public static MapId Active;

        public static string Name(int id) => MapCatalog.Is(id) ? MapCatalog.Name(id) : Names[Mathf.Clamp(id, 0, Names.Length - 1)];

        /// <summary>Los que se pueden elegir: los originales (menos la ruta, propia de la limusina) y los armados.</summary>
        public static int Choices => Count + MapCatalog.Total;
        public static int[] AllChoices
        {
            get
            {
                var all = new int[Choices];
                for (int i = 0; i < all.Length; i++) all[i] = Choice(i);
                return all;
            }
        }

        /// <summary>Modos donde se elige mapa; los demas traen el suyo.</summary>
        public static bool UsesPicker(Core.Mode mode) => mode != Core.Mode.Campaign && mode != Core.Mode.Escort && !Core.MatchSetup.IsWar(mode);

        public static int Choice(int index) => index < Count ? index : MapCatalog.First + (index - Count);

        public static int Of(SessionInfo session)
        {
            return session != null && session.Properties != null && session.Properties.TryGetValue(SessionKey, out SessionProperty p) ? (int)p : 0;
        }

        public static Vector3 Center(MapId id)
        {
            int n = (int)id;
            if (!MapCatalog.Is(n)) return new Vector3(400f * n, 0f, 0f);
            int i = n - MapCatalog.First;
            return new Vector3(400f * (i % 8), 0f, 400f * (1 + i / 8));
        }

        private static readonly Vector2[] Spawns =
        {
            new Vector2(-17f, -12f), new Vector2(17f, 12f), new Vector2(-17f, 12f), new Vector2(17f, -12f),
            new Vector2(-18.5f, 0f), new Vector2(18.5f, 0f), new Vector2(-6f, -13f), new Vector2(6f, 13f)
        };

        public static Vector3[] SpawnPoints(MapId id)
        {
            var points = new Vector3[Spawns.Length];
            for (int i = 0; i < points.Length; i++) points[i] = Center(id) + new Vector3(Spawns[i].x, 0.1f, Spawns[i].y);
            return points;
        }
    }
}
