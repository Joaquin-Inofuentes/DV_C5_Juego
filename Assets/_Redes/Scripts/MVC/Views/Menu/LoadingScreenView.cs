using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Full-screen overlay that blocks input while connecting, restarting or leaving a match.</summary>
    public class LoadingScreenView : MonoBehaviour
    {
        [SerializeField] private GameObject _loadingPanel;
        [SerializeField] private Text _loadingText;

        public static LoadingScreenView Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>La pagina pone encima su pantalla de carga (el ring) mientras esto este a la vista.</summary>
        public bool Showing => _loadingPanel != null && _loadingPanel.activeInHierarchy;
        public string Message => _loadingText != null ? _loadingText.text : "";

        private Coroutine _closing;

        public void ShowLoading(string message)
        {
            if (_closing != null) StopCoroutine(_closing);
            _closing = null;
            if (_loadingPanel != null) _loadingPanel.SetActive(true);
            if (_loadingText != null) _loadingText.text = message;
        }

        public void HideLoading()
        {
            if (!Showing || !isActiveAndEnabled) { if (_loadingPanel != null) _loadingPanel.SetActive(false); return; }
            if (_closing == null) _closing = StartCoroutine(CloseWhenSmooth());
        }

        /// <summary>
        /// Los primeros cuadros de un modo compilan sombreadores y cargan sonidos: se tapan con la pantalla de carga
        /// hasta que varios seguidos salen fluidos (o como mucho tres segundos), para que no se vea trabado.
        /// </summary>
        private System.Collections.IEnumerator CloseWhenSmooth()
        {
            float limit = Time.realtimeSinceStartup + 3f;
            for (int smooth = 0; smooth < 6 && Time.realtimeSinceStartup < limit; smooth = Time.unscaledDeltaTime < 0.09f ? smooth + 1 : 0)
                yield return null;
            _loadingPanel.SetActive(false);
            _closing = null;
        }
    }
}
