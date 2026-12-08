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
            if (_clickSound == null) return;

            // One-shot AudioSource so the sound survives the button being disabled.
            GameObject tempGo = new GameObject("TempUI_ClickSound");
            AudioSource source = tempGo.AddComponent<AudioSource>();
            source.clip = _clickSound;
            source.outputAudioMixerGroup = _sfxGroup;
            source.volume = 0.8f;
            source.spatialBlend = 0f;
            source.Play();
            Destroy(tempGo, _clickSound.length + 0.1f);
        }
    }
}
