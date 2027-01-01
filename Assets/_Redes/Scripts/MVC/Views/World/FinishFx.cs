using System;
using System.Collections;
using Redes.Player;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>
    /// Lo que hace sentir cada baja y cada final: golpe sonoro y marca al matar, y al terminar la partida unos
    /// segundos en camara lenta con fiesta (ganar) o sangre (perder) antes de los puntajes.
    /// </summary>
    public class FinishFx : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletParty(int won);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletKill(int count);
#else
        private static void TabletParty(int won) { }
        private static void TabletKill(int count) { }
#endif
        private const float Seconds = 2.6f, Slow = 0.25f;
        private static FinishFx _instance;
        private int _kills = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            _instance = new GameObject("[Finish]").AddComponent<FinishFx>();
            DontDestroyOnLoad(_instance.gameObject);
        }

        public static void Play(bool won, Action after)
        {
            if (_instance == null) { after?.Invoke(); return; }
            _instance.StopAllCoroutines();
            _instance.StartCoroutine(_instance.Close(won, after));
        }

        private IEnumerator Close(bool won, Action after)
        {
            Time.timeScale = Slow;
            TabletParty(won ? 1 : 0);
            yield return new WaitForSecondsRealtime(Seconds);
            Time.timeScale = 1f;
            after?.Invoke();
        }

        private void Update()
        {
            var local = PlayerRegistry.Local;
            if (local == null || local.Object == null || !local.Object.IsValid) { _kills = -1; return; }
            int kills = local.Kills;
            if (_kills >= 0 && kills > _kills)
            {
                TabletKill(kills);
                UiSounds.Play(Cue.Punch);
            }
            _kills = kills;
        }
    }
}
