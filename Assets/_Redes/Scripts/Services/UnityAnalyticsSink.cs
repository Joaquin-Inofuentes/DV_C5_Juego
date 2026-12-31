using System;
using System.Collections.Generic;
using Redes.Core;
using Unity.Services.Analytics;

namespace Redes.Services
{
    /// <summary>
    /// Metricas en Unity Analytics, siempre activas (es un prototipo: no se pide permiso). Lo que pasa antes de
    /// conectar se guarda y sale apenas hay conexion. Los eventos estan declarados en Tools/ugs/events.json.
    /// </summary>
    public class UnityAnalyticsSink : IAnalyticsSink
    {
        private const int MaxWaiting = 40;

        private readonly Queue<(string, Dictionary<string, object>)> _waiting = new Queue<(string, Dictionary<string, object>)>();
        private bool _connecting, _collecting;

        public async void Start()
        {
            if (_connecting || _collecting) return;
            _connecting = true;
            bool ready = await UnityCloud.Ready();
            _connecting = false;
            if (!ready) return;   // sin red: se reintenta con el proximo evento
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
            if (!UnityCloud.Enabled) return;
            if (_collecting)
            {
                Send(name, values);
                return;
            }
            if (_waiting.Count < MaxWaiting) _waiting.Enqueue((name, values));
            Start();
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
