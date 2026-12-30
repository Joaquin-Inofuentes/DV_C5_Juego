using System.Runtime.InteropServices;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// Musica del menu y de la sala de espera, con fundido al entrar y salir. Tambien sabe si la persona apago la
    /// musica con el boton MUSIC de la pagina, y eso vale para la del menu y la de la partida.
    /// </summary>
    public class MusicView : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int TabletMusicOff();
#else
        private static int TabletMusicOff() => 0;
#endif
        private const float Volume = 0.55f, FadePerSecond = 0.4f;

        /// <summary>La persona apago la musica.</summary>
        public static bool Off { get; private set; }

        private AudioSource _source;
        private float _nextTry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("[Music]", typeof(MusicView)));

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.clip = Resources.Load<AudioClip>("MenuMusic");
            _source.loop = true;
            _source.playOnAwake = false;
            _source.volume = 0f;
        }

        private void Update()
        {
            Off = TabletMusicOff() != 0;
            var match = Redes.Photon.MatchNetworkController.Instance;
            // En la sala de espera sigue la del menu.
            bool inMatch = match != null && match.Object != null && match.Object.IsValid && match.DriveMusic(Off);

            float target = inMatch || Off ? 0f : Volume;
            _source.volume = Mathf.MoveTowards(_source.volume, target, FadePerSecond * Time.unscaledDeltaTime);
            if (_source.volume <= 0f && target <= 0f) { if (_source.isPlaying) _source.Stop(); return; }
            // En la web el tema puede tardar en cargarse: se vuelve a pedir cada tanto, no en cada cuadro.
            if (target > 0f && !_source.isPlaying && _source.clip != null && Time.unscaledTime >= _nextTry)
            {
                _nextTry = Time.unscaledTime + 2f;
                _source.Play();
            }
        }
    }
}
