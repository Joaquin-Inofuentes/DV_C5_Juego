using System;
using System.Collections.Generic;
using Redes.Core;
using Unity.Services.Analytics;

namespace Redes.Services
{
    /// <summary>
    /// Metricas en Unity Analytics. Solo junta datos si el jugador dijo que si. Lo que pasa antes de conectar
    /// se guarda y sale apenas hay conexion. Los eventos estan declarados en Tools/ugs/events.json.
    /// </summary>
    public class UnityAnalyticsSink : IAnalyticsSink
    {
        private const int MaxWaiting = 40;

        private readonly Queue<(string, Dictionary<string, object>)> _waiting = new Queue<(string, Dictionary<string, object>)>();
        private bool _allowed, _collecting;

        public async void SetAllowed(bool allowed)
        {
            _allowed = allowed;
            if (!allowed)
            {
                _waiting.Clear();
                if (_collecting) AnalyticsService.Instance.StopDataCollection();
                _collecting = false;
                return;
            }
            if (!await UnityCloud.Ready() || !_allowed || _collecting) return;
            AnalyticsService.Instance.StartDataCollection();
            _collecting = true;
            while (_waiting.Count > 0)
            {
                var (name, values) = _waiting.Dequeue();
                Send(name, values);
            }
        }

        public void Record(string name, Dictionary<string, object> values)
        {
            if (!_allowed || !UnityCloud.Enabled) return;
            if (_collecting) Send(name, values);
            else if (_waiting.Count < MaxWaiting) _waiting.Enqueue((name, values));
        }

        public void Flush()
        {
            if (_collecting) AnalyticsService.Instance.Flush();
        }

        private static void Send(string name, Dictionary<string, object> values)
        {
            try
            {
                var e = new CustomEvent(name);
                foreach (var pair in values) e.Add(pair.Key, pair.Value);
                AnalyticsService.Instance.RecordEvent(e);
                if (RedesLog.HasArgument("-verbose")) RedesLog.Warn(RedesLog.MATCH, "[NUBE] evento " + name);
            }
            catch (Exception ex) { RedesLog.Warn(RedesLog.MATCH, $"[NUBE] evento {name} no enviado: {ex.Message}"); }
        }
    }
}
