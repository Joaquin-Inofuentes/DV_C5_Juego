using System.Runtime.InteropServices;
using Redes.Core;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// Toda la musica del juego, con fundidos: la del menu (y la sala de espera), la tranquila de la partida y la de
    /// accion, que entra solo cuando hay pelea cerca. Respeta el boton MUSIC de la pagina.
    /// </summary>
    public class MusicView : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int TabletMusicOff();
#else
        private static int TabletMusicOff() => 0;
#endif
        private enum Track { Menu, Calm, Action }

        private static readonly string[] Clips = { "MenuMusic", "MatchCalm", "MatchAction" };
        private static readonly float[] Volumes = { 0.55f, 0.55f, 0.62f };

        private readonly AudioSource[] _sources = new AudioSource[3];
        private readonly float[] _level = new float[3], _nextTry = new float[3];
        private static float _duckUntil;

        /// <summary>La musica baja mientras suenan las campanas del resultado (estan en otro tono) y despues vuelve.</summary>
        public static void Duck(float seconds) => _duckUntil = Time.unscaledTime + seconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("[Music]", typeof(MusicView)));

        private void Awake()
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].clip = Resources.Load<AudioClip>(Clips[i]);
                _sources[i].loop = true;
                _sources[i].playOnAwake = false;
                _sources[i].volume = 0f;
            }
        }

        private static Track Wanted()
        {
            var match = Redes.Photon.MatchNetworkController.Instance;
            // En la sala de espera sigue la del menu.
            if (match == null || match.Object == null || !match.Object.IsValid || match.Phase == MatchPhase.WaitingForPlayers) { CombatHeat.Reset(); return Track.Menu; }
            return match.Phase == MatchPhase.Playing && CombatHeat.Fighting ? Track.Action : Track.Calm;
        }

        private void Update()
        {
            bool off = TabletMusicOff() != 0;
            Track wanted = Wanted();
            float duck = Time.unscaledTime < _duckUntil ? 0.2f : 1f;
            for (int i = 0; i < _sources.Length; i++)
            {
                var source = _sources[i];
                bool on = !off && i == (int)wanted;
                // La accion entra rapido y se va despacio.
                float speed = !on ? (i == (int)Track.Action ? 0.3f : 0.7f) : i == (int)Track.Action ? 1.2f : 0.45f;
                _level[i] = Mathf.MoveTowards(_level[i], on ? 1f : 0f, speed * Time.unscaledDeltaTime);
                source.volume = _level[i] * Volumes[i] * duck;
                if (_level[i] <= 0f)
                {
                    // La tranquila se pausa (sigue donde iba); la de accion arranca de nuevo en cada pelea.
                    if (source.isPlaying) { if (i == (int)Track.Calm) source.Pause(); else source.Stop(); }
                    continue;
                }
                // En la web el tema puede tardar en cargarse: se vuelve a pedir cada tanto, no en cada cuadro.
                if (!source.isPlaying && source.clip != null && Time.unscaledTime >= _nextTry[i])
                {
                    _nextTry[i] = Time.unscaledTime + 1f;
                    source.UnPause();
                    if (!source.isPlaying) source.Play();
                }
            }
        }
    }
}
