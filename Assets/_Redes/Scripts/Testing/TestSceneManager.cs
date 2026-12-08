using UnityEngine;
using UnityEngine.UI;
using Redes.Core;

namespace Redes.Test
{
    /// <summary>
    /// Manages the test scene HUD: kill counter, debug panel, controls legend.
    /// </summary>
    public class TestSceneManager : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Text _killCounterText;
        [SerializeField] private Text _controlsLegendText;
        [SerializeField] private Text _eventLog;

        [Header("Scene References")]
        [SerializeField] private DummyEnemy _dummy;

        private int _kills;
        private string _logBuffer = "";

        private void Start()
        {
            Application.logMessageReceived += OnLogReceived;

            var dummies = Object.FindObjectsByType<DummyEnemy>(FindObjectsSortMode.None);
            foreach (var dummy in dummies)
            {
                dummy.OnDummyKilled += HandleKill;
            }

            UpdateKillUI();

            if (_controlsLegendText != null)
            {
                _controlsLegendText.text =
                    "CONTROLS:\n" +
                    "P1 (WASD + Mouse):\n" +
                    "  WASD  - Move\n" +
                    "  LMB   - Shoot\n" +
                    "  SHIFT - Sprint (1.2x)\n" +
                    "\n" +
                    "P2 (Arrow keys):\n" +
                    "  ARROWS - Move\n" +
                    "  SPACE  - Shoot\n" +
                    "  SHIFT  - Sprint (1.2x)";
            }

        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLogReceived;
        }

        private void HandleKill(int totalKills)
        {
            _kills = totalKills;
            UpdateKillUI();
            RedesLog.Info(RedesLog.TEST, $"Dummy kill registered, total={_kills}");
        }

        private void UpdateKillUI()
        {
            if (_killCounterText != null)
                _killCounterText.text = $"KILLS: {_kills}";
        }

        private void OnLogReceived(string condition, string stackTrace, LogType type)
        {
            // Only [TEST] channel lines go to the on-screen panel.
            if (!condition.Contains("[TEST]")) return;

            string color = type == LogType.Error ? "red" : type == LogType.Warning ? "orange" : "white";
            _logBuffer = $"<color={color}>{condition}</color>\n" + _logBuffer;

            if (_logBuffer.Length > 2000)
                _logBuffer = _logBuffer.Substring(0, 2000);

            if (_eventLog != null)
                _eventLog.text = _logBuffer;
        }
    }
}
