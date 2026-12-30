using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;

namespace Redes.Views
{
    /// <summary>Plays a 2D click sound through the SFX mixer group when the attached button is pressed.</summary>
    [RequireComponent(typeof(Button))]
    public class PlaySoundOnButtonClick : MonoBehaviour
    {
        [SerializeField] private AudioClip _clickSound;
        [SerializeField] private AudioMixerGroup _sfxGroup;

        public AudioClip ClickSound => _clickSound;
        public AudioMixerGroup SfxGroup => _sfxGroup;

        private Button _button;

        public void Initialize(AudioClip clickSound, AudioMixerGroup sfxGroup)
        {
            _clickSound = clickSound;
            _sfxGroup = sfxGroup;
        }

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (_button != null)
            {
                _button.onClick.AddListener(PlayClickSound);
            }
        }

        private void PlayClickSound()
        {
            // Shared sources: the sound survives the button being disabled and a scene reload.
            Sfx.Play(_clickSound, 0.8f, _sfxGroup, 0f, true);
        }
    }
}
