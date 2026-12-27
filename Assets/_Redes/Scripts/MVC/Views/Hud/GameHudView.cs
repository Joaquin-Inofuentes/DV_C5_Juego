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

        /// <summary>De todo el HUD solo queda el reloj, en una esquina.</summary>
        public void SetVisible(bool visible)
        {
            gameObject.SetActive(false);
            visible &= !CinematicView.Busy;
            if (_companions == null) return;

            foreach (GameObject companion in _companions)
            {
                if (companion == null) continue;
                var timer = companion.GetComponentInChildren<MatchTimerView>(true);
                companion.SetActive(visible && timer != null);
                if (visible && timer != null) InCorner((RectTransform)companion.transform);
            }
        }

        /// <summary>Arriba a la derecha; en pantalla partida las esquinas son de los sticks y va sobre la linea divisoria.</summary>
        private static void InCorner(RectTransform rect)
        {
            Vector2 corner = !Core.SplitScreen.Split ? Vector2.one : Core.SplitScreen.Stacked ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 1f);
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = new Vector2(corner.x > 0.9f ? -36f : 0f, corner.y > 0.9f ? -10f : 0f);
            rect.localScale = Vector3.one * 0.75f;
            foreach (Text text in rect.GetComponentsInChildren<Text>(true))
                if (text.GetComponent<Outline>() == null) text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
        }
    }
}
