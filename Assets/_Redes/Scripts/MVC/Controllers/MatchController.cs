using System;
using System.Collections;
using UnityEngine;
using Redes.Core;
using Redes.Photon;
using Redes.Views;

namespace Redes.Controllers
{
    /// <summary>
    /// MVC controller for the match outcome. It receives the result resolved on this client by the networked
    /// MatchNetworkController, drives the ResultView and relays the retry / back-to-menu choices.
    /// </summary>
    public class MatchController : MonoBehaviour
    {
        private const float LobbyExitDelaySeconds = 0.2f;

        [SerializeField] private ResultView _resultView;
        [SerializeField] private MatchNetworkController _matchNetworkController;
        [SerializeField] private MatchTimerView _timerView;

        public event Action<MatchResult> OnMatchFinished;
        public event Action OnLobbyClicked;

        private MatchNetworkController NetworkController
        {
            get
            {
                if (_matchNetworkController == null || _matchNetworkController.Object == null || !_matchNetworkController.Object.IsValid)
                    _matchNetworkController = FindAnyObjectByType<MatchNetworkController>();
                return _matchNetworkController;
            }
        }

        private float _nextLookupTime;

        private void Update()
        {
            if (_timerView == null) return;

            MatchNetworkController network = TryGetNetworkController();
            if (network == null || network.Object == null || !network.Object.IsValid) return;

            // En zombies no hay limite: el reloj cuenta hacia arriba.
            bool counting = MatchSetup.Zombies && network.Phase == MatchPhase.Playing;
            _timerView.Render(network.Phase, counting ? 0f : network.PhaseProgress, counting ? network.Elapsed : network.PhaseRemainingSeconds);
        }

        // Lookup is throttled so the menu does not scan the scene every frame before a match exists.
        private MatchNetworkController TryGetNetworkController()
        {
            if (_matchNetworkController != null && _matchNetworkController.Object != null && _matchNetworkController.Object.IsValid)
                return _matchNetworkController;
            if (Time.unscaledTime < _nextLookupTime) return null;

            _nextLookupTime = Time.unscaledTime + 0.5f;
            return NetworkController;
        }

        private void OnEnable()
        {
            if (_resultView == null) return;

            _resultView.OnResultNotified += HandleResultNotified;
            _resultView.OnRetryClicked += HandleRetryClicked;
            _resultView.OnLobbyClicked += HandleLobbyClicked;
        }

        private void OnDisable()
        {
            if (_resultView == null) return;

            _resultView.OnResultNotified -= HandleResultNotified;
            _resultView.OnRetryClicked -= HandleRetryClicked;
            _resultView.OnLobbyClicked -= HandleLobbyClicked;
        }

        public void NotifyResult(MatchResult result, string title, string detail)
        {
            if (_resultView != null) _resultView.ShowResult(result, GameFlowController.LocalUsername, title, detail);
        }

        public void NotifySplitResult(string first, string second, string detail)
        {
            _resultView?.ShowSplitResult(detail);
            SplitScreenView.ShowResults(first, second);
        }

        public void UpdateRematchStatus(string text)
        {
            RedesLog.Info(RedesLog.MATCH, $"Rematch status: {text}");
            _resultView?.ShowRematchStatus(text);
        }

        private void HandleResultNotified(MatchResult result)
        {
            OnMatchFinished?.Invoke(result);
        }

        private void HandleRetryClicked()
        {
            LoadingScreenView.Instance?.ShowLoading("PREPARANDO LA REVANCHA...");
            _resultView?.SetRetryButtonInteractable(false);
            _resultView?.ShowRematchStatus("Esperando al otro jugador...");

            MatchNetworkController network = NetworkController;
            if (network == null)
            {
                RedesLog.Error(RedesLog.MATCH, "Rematch requested but no MatchNetworkController was found");
                return;
            }

            network.SetLocalPlayerReady();
        }

        private void HandleLobbyClicked()
        {
            LoadingScreenView.Instance?.ShowLoading("VOLVIENDO AL MENÚ...");
            NetworkController?.NotifyReturnToLobby();
            StartCoroutine(ExitAfterNotificationIsSent());
        }

        private IEnumerator ExitAfterNotificationIsSent()
        {
            yield return new WaitForSeconds(LobbyExitDelaySeconds);
            OnLobbyClicked?.Invoke();
        }
    }
}
