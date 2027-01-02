using System;
using System.Collections;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>El cierre de la partida: unos segundos en camara lenta con fiesta (ganar) o sangre (perder) antes de los puntajes.</summary>
    public class FinishFx : MonoBehaviour
    {
        private const float Seconds = 2.6f, Slow = 0.25f;
        private static FinishFx _instance;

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
            TabletPage.Party(won);
            yield return new WaitForSecondsRealtime(Seconds);
            Time.timeScale = 1f;
            after?.Invoke();
        }
    }
}
