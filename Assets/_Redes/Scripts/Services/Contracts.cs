using System;
using System.Collections.Generic;

namespace Redes.Services
{
    /// <summary>A donde van las metricas. Los controladores solo conocen esta interfaz.</summary>
    public interface IAnalyticsSink
    {
        void SetAllowed(bool allowed);
        void Record(string name, Dictionary<string, object> values);
        void Flush();
    }

    public struct ScoreEntry
    {
        public string Name;
        public int Kills, Streak;
        public bool Won;
        public DateTime At;
    }

    public interface IScoreService
    {
        /// <summary>Guarda el puntaje si mejora el del jugador (general y del modo).</summary>
        void Submit(int mode, ScoreEntry entry);
        /// <summary>done recibe null si no se pudo leer.</summary>
        void Top(int mode, Action<ScoreEntry[]> done);
    }
}
