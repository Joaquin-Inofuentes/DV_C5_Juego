using Redes.Modes;
using Redes.Photon;
using UnityEngine;

// Sucesos del modelo que llevan tipos del juego (por eso no viven en Core).
namespace Redes.Core
{
    /// <summary>El mapa de la partida ya esta armado: es el momento de ponerle las vistas.</summary>
    public readonly struct MapBuilt
    {
        public readonly GameObject Root;
        public readonly MatchNetworkController Match;
        public MapBuilt(GameObject root, MatchNetworkController match) { Root = root; Match = match; }
    }

    public readonly struct LocalSoldierSpawned
    {
        public readonly Redes.Player.NetworkPlayer Soldier;
        public LocalSoldierSpawned(Redes.Player.NetworkPlayer soldier) => Soldier = soldier;
    }

    public readonly struct CinematicRequested
    {
        public readonly Line[] Lines;
        public readonly Vector3 Center;
        public CinematicRequested(Line[] lines, Vector3 center) { Lines = lines; Center = center; }
    }

    public readonly struct RadioRequested
    {
        public readonly Line Line;
        public RadioRequested(Line line) => Line = line;
    }

    /// <summary>La simulacion pregunta si hay una escena contando la historia; la respuesta la registra quien la muestra.</summary>
    public static class StoryScene
    {
        public static System.Func<bool> Busy = () => false;
    }
}
