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

        public void ShowLoading(string message)
        {
            if (_loadingPanel != null) _loadingPanel.SetActive(true);
            if (_loadingText != null) _loadingText.text = message;
        }

        public void HideLoading()
        {
            if (_loadingPanel != null) _loadingPanel.SetActive(false);
        }
    }
}
