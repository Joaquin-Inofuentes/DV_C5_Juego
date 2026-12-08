using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>MVC view for the main menu. It exposes button clicks as events and holds no flow logic.</summary>
    public class MainMenuView : MonoBehaviour
    {
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _quitButton;

        public event Action OnPlayClicked;
        public event Action OnQuitClicked;

        private void Awake()
        {
            if (_playButton != null) _playButton.onClick.AddListener(() => OnPlayClicked?.Invoke());
            if (_quitButton != null) _quitButton.onClick.AddListener(() => OnQuitClicked?.Invoke());
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }
    }
}
