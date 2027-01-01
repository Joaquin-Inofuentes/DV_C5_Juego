using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>El fondo y el titulo del menu principal; los botones los pone el menu por pasos.</summary>
    public class MainMenuView : MonoBehaviour
    {
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _quitButton;

        private void Awake()
        {
            if (_playButton != null) _playButton.gameObject.SetActive(false);
            if (_quitButton != null) _quitButton.gameObject.SetActive(false);
            foreach (Text text in GetComponentsInChildren<Text>(true))
                if (text.text.Contains("Pantalla dividida")) text.gameObject.SetActive(false);   // ahora se elige con botones
        }

        private Text _title;

        /// <summary>En vertical el titulo se achica hasta entrar a lo ancho.</summary>
        private void Update()
        {
            if (_title == null)
            {
                foreach (Text text in GetComponentsInChildren<Text>(true)) if (text.text == "ARENA DUEL") _title = text;
                if (_title == null) return;
            }
            _title.rectTransform.localScale = Vector3.one * (Tall.Now ? 0.68f : 1f);
        }

        public void SetVisible(bool visible) => gameObject.SetActive(visible);
    }
}
