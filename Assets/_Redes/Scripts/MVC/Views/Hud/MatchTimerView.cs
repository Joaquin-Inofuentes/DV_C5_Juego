using UnityEngine;
using UnityEngine.UI;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>
    /// Radial "donut" timer. The ring fills up as the phase runs out and completes exactly when it ends.
    /// The view only renders what the controller gives it; it knows nothing about the network.
    /// </summary>
    public class MatchTimerView : MonoBehaviour
    {
        private static readonly Color WaitingColor = new Color(0.6f, 0.6f, 0.7f, 1f);
        private static readonly Color CountdownColor = new Color(1f, 0.85f, 0.1f, 1f);
        private static readonly Color PlayingColor = new Color(0.2f, 0.9f, 0.5f, 1f);
        private static readonly Color UrgentColor = new Color(1f, 0.25f, 0.2f, 1f);
        private static readonly Color FinishedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        private const float UrgentSeconds = 10f;

        [SerializeField] private Image _ring;
        [SerializeField] private Text _secondsText;
        [SerializeField] private Text _captionText;

        private int _shownStep = -1, _shownSeconds = -1;
        private MatchPhase _shownPhase;

        public void Render(MatchPhase phase, float progress, float remainingSeconds)
        {
            if (transform.Find("Plate") == null)
            {
                // Placa oscura detras: el mapa claro se comia los numeros.
                var plate = new GameObject("Plate", typeof(Image)).GetComponent<Image>();
                plate.color = new Color(0f, 0f, 0f, 0.5f);
                plate.raycastTarget = false;
                var r = plate.rectTransform;
                r.SetParent(transform, false);
                r.SetAsFirstSibling();
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(-10f, -14f);
                r.offsetMax = new Vector2(10f, 6f);
            }
            int step = (int)(progress * 120f), seconds = Mathf.CeilToInt(remainingSeconds);
            if (step == _shownStep && seconds == _shownSeconds && phase == _shownPhase) return;
            _shownStep = step;
            _shownSeconds = seconds;
            _shownPhase = phase;

            switch (phase)
            {
                case MatchPhase.WaitingForPlayers:
                    Apply(0f, WaitingColor, "--", "ESPERANDO JUGADORES");
                    break;
                case MatchPhase.Countdown:
                    Apply(progress, CountdownColor, Mathf.CeilToInt(remainingSeconds).ToString(), "PREPÁRATE");
                    break;
                case MatchPhase.Playing:
                    Apply(progress, remainingSeconds <= UrgentSeconds ? UrgentColor : PlayingColor,
                        $"{seconds / 60}:{seconds % 60:00}", "TIEMPO");
                    break;
                default:
                    Apply(1f, FinishedColor, "0", "TIEMPO");
                    break;
            }
        }

        private void Apply(float fill, Color color, string seconds, string caption)
        {
            if (_ring != null)
            {
                _ring.fillAmount = fill;
                _ring.color = color;
            }
            if (_secondsText != null) _secondsText.text = seconds;
            if (_captionText != null) _captionText.text = caption;
        }
    }
}
