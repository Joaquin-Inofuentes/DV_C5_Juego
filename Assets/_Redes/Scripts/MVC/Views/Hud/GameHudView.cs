using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>MVC view for the in-match HUD. It only draws what the HudController tells it.</summary>
    public class GameHudView : MonoBehaviour
    {
        [Tooltip("HUD pieces that live outside this object (timer, teleport) and follow its visibility.")]
        [SerializeField] private GameObject[] _companions;

        [SerializeField] private Text _healthText;
        [SerializeField] private Text _ammoText;
        [SerializeField] private Text _stateText;
        [SerializeField] private Slider _reloadSlider;
        [SerializeField] private Text _crouchText;

        public void ShowHealth(int health)
        {
            if (_healthText != null) _healthText.text = $"Health: {health}";
        }

        public void ShowAmmo(int ammo, int magazineSize)
        {
            if (_ammoText != null) _ammoText.text = $"Ammo: {ammo}/{magazineSize}";
        }

        public void ShowState(string state)
        {
            if (_stateText != null) _stateText.text = $"State: {state}";
        }

        public void ShowReloadProgress(float progress)
        {
            if (_reloadSlider == null) return;

            _reloadSlider.value = Mathf.Clamp01(progress);
            _reloadSlider.gameObject.SetActive(progress < 1f);
        }

        public void ShowCrouch(bool isCrouching)
        {
            if (_crouchText == null) return;

            _crouchText.gameObject.SetActive(isCrouching);
            _crouchText.text = "CROUCHING";
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            if (_companions == null) return;

            foreach (GameObject companion in _companions)
                if (companion != null) companion.SetActive(visible);
        }
    }
}
