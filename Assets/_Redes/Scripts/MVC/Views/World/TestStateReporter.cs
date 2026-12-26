using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>Solo con ?estado=1: publica en la pagina posiciones y vida para que el guion de pruebas apunte.</summary>
    public class TestStateReporter : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TabletState(string json);
#else
        private static void TabletState(string json) { }
#endif
        private float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (!Application.absoluteURL.Contains("estado=1")) return;
            var go = new GameObject("[TestState]");
            DontDestroyOnLoad(go);
            go.AddComponent<TestStateReporter>();
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;

            var json = new StringBuilder("{\"playing\":").Append(MatchRules.IsPlaying ? "true" : "false").Append(",\"players\":[");
            var players = Redes.Player.PlayerRegistry.All;
            bool first = true;
            foreach (var p in players)
            {
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                if (!first) json.Append(',');
                first = false;
                Vector3 at = p.transform.position;
                json.AppendFormat(CultureInfo.InvariantCulture, "{{\"local\":{0},\"id\":{1},\"x\":{2:F2},\"z\":{3:F2},\"hp\":{4}}}",
                    p.Object.HasInputAuthority ? "true" : "false", p.Seat, at.x, at.z, p.Health.CurrentHealth);
            }
            TabletState(json.Append("]}").ToString());
        }
    }
}
