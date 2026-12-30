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

        [SerializeField] private Text _resultText;
        [SerializeField] private Text _detailText;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _lobbyButton;
        [SerializeField] private RawImage _winBackground;
        [SerializeField] private RawImage _loseBackground;

        private const string OpponentLeftDetail = "El rival se fue";

        private bool _opponentLeft;
        private int _resultSize, _detailSize;

        public event Action<MatchResult> OnResultNotified;
        public event Action OnRetryClicked;
        public event Action OnLobbyClicked;

        public bool IsShowing => _panelRoot != null && _panelRoot.activeInHierarchy;

        public void TriggerRetry() => OnRetryClicked?.Invoke();

        public void TriggerLobby() => OnLobbyClicked?.Invoke();

        public void ShowResult(MatchResult result, string playerLabel, string title, string detail)
        {
            if (_panelRoot != null) _panelRoot.SetActive(true);
            SetBackgrounds(win: result == MatchResult.Win, lose: result == MatchResult.Lose);
            SetText(title);
            if (_retryButton != null)
            {
                var label = _retryButton.GetComponentInChildren<Text>(true);
                bool next = MatchSetup.Active == Mode.Campaign && result == MatchResult.Win && title != "¡CAMPAÑA COMPLETA!";
                if (label != null)
                {
                    // En la historia del RTS el nivel ya avanzo al ganar: el titulo del ultimo capitulo lo dice.
                bool chapter = MatchSetup.Active == Mode.Rts && result == MatchResult.Win && Modes.Story.At(MatchSetup.RtsLevel) != null && !detail.Contains("TERMINÓ LA GUERRA");
                    label.text = next ? "SIGUIENTE NIVEL" : chapter ? "SIGUIENTE CAPÍTULO" : "REINTENTAR";
                    UiFxInstaller.StabilizeText(label);
                }
            }
            if (_detailText != null) TextFit.OneLine(_detailText, detail, _detailSize == 0 ? _detailSize = _detailText.fontSize : _detailSize);
            if (result == MatchResult.Win) GameMessages.WinNotified(playerLabel);
            else if (result == MatchResult.Lose) GameMessages.LoseNotified(playerLabel);
            else GameMessages.DrawNotified(playerLabel);
            if (_opponentLeft) ApplyOpponentLeft();
            OnResultNotified?.Invoke(result);
        }

        /// <summary>En pantalla partida cada mitad dice lo suyo; el panel del medio solo el marcador.</summary>
        public void ShowSplitResult(string detail)
        {
            if (_panelRoot != null) _panelRoot.SetActive(true);
            SetBackgrounds(win: false, lose: false);
            SetText(detail);
            OnResultNotified?.Invoke(MatchResult.Draw);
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
            if (_resultText == null) return;
            if (_resultSize == 0) _resultSize = _resultText.fontSize;
            TextFit.OneLine(_resultText, text, _resultSize);
        }

        private void SetBackgrounds(bool win, bool lose)
        {
            if (_winBackground != null) _winBackground.gameObject.SetActive(win);
            if (_loseBackground != null) _loseBackground.gameObject.SetActive(lose);
        }
    }
}
