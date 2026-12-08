using System;
using UnityEngine;
using UnityEngine.UI;
using Redes.Core;

namespace Redes.Views
{
    /// <summary>
    /// MVC view for the end-of-match notification. Every client is told whether it won or lost, and the
    /// outcome is also broadcast through the OnResultNotified C# Action so other systems can react.
    /// </summary>
    public class ResultView : MonoBehaviour
    {
        private const string WinMessage = "YOU WIN!";
        private const string LoseMessage = "YOU LOSE";
        private const string DrawMessage = "DRAW";

        [SerializeField] private Text _resultText;
        [SerializeField] private Text _detailText;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _lobbyButton;
        [SerializeField] private RawImage _winBackground;
        [SerializeField] private RawImage _loseBackground;

        private const string OpponentLeftDetail = "The opponent left";

        private bool _opponentLeft;

        public event Action<MatchResult> OnResultNotified;
        public event Action OnRetryClicked;
        public event Action OnLobbyClicked;

        public bool IsShowing => _panelRoot != null && _panelRoot.activeInHierarchy;

        public void TriggerRetry() => OnRetryClicked?.Invoke();

        public void TriggerLobby() => OnLobbyClicked?.Invoke();

        public void ShowResult(MatchResult result, string playerLabel)
        {
            if (_panelRoot != null) _panelRoot.SetActive(true);
            SetBackgrounds(win: result == MatchResult.Win, lose: result == MatchResult.Lose);

            if (result == MatchResult.Win)
            {
                SetText(WinMessage);
                GameMessages.WinNotified(playerLabel);
            }
            else if (result == MatchResult.Lose)
            {
                SetText(LoseMessage);
                GameMessages.LoseNotified(playerLabel);
            }
            else if (result == MatchResult.Draw)
            {
                SetText(DrawMessage);
                GameMessages.DrawNotified(playerLabel);
            }

            if (_opponentLeft) ApplyOpponentLeft();
            OnResultNotified?.Invoke(result);
        }

        /// <summary>The rival disconnected: a rematch is impossible, so only "back to menu" stays available.</summary>
        public void MarkOpponentLeft()
        {
            _opponentLeft = true;
            if (IsShowing) ApplyOpponentLeft();
        }

        private void ApplyOpponentLeft()
        {
            SetRetryButtonInteractable(false);
            if (_detailText != null) _detailText.text = OpponentLeftDetail;
        }

        public void ShowRematchStatus(string status) => SetText(status);

        public void HideResult()
        {
            if (_panelRoot != null) _panelRoot.SetActive(false);
            SetBackgrounds(win: false, lose: false);
            _opponentLeft = false;
            if (_detailText != null) _detailText.text = string.Empty;
            SetRetryButtonInteractable(true);
        }

        public void SetRetryButtonInteractable(bool interactable)
        {
            if (_retryButton != null) _retryButton.interactable = interactable;
        }

        private void SetText(string text)
        {
            if (_resultText != null) _resultText.text = text;
        }

        private void SetBackgrounds(bool win, bool lose)
        {
            if (_winBackground != null) _winBackground.gameObject.SetActive(win);
            if (_loseBackground != null) _loseBackground.gameObject.SetActive(lose);
        }
    }
}
