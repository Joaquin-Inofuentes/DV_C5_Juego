using System;
using System.Collections;
using Redes.Core;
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
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletToast(string text);
#else
        private static void TabletToast(string text) { }
#endif
        private int _coins = -1, _carried, _mines, _traps, _turrets, _army;

        /// <summary>Comprar o usar algo se ve (aro y chispas), se oye y se lee.</summary>
        private void Goods(Redes.Player.NetworkPlayer me)
        {
            var match = Redes.Photon.MatchNetworkController.Instance;
            int army = match != null && MatchSetup.Active == Mode.Rts ? Redes.Modes.War.Army(match, me.Team) : 0;
            if (_coins >= 0 && me.Health.IsAlive)
            {
                Vector3 at = me.transform.position;
                if (army > _army) Did("Tropa comprada", at, new Color(1f, 0.85f, 0.25f), Cue.LevelUp);
                if (MatchSetup.Zombies)
                {
                    if (me.Coins < _coins) Did("¡Comprado!", at, new Color(1f, 0.85f, 0.25f), Cue.LevelUp);
                    else if (me.Carried == 0 && _carried != 0) Did("Usaste tu objeto", at, new Color(0.4f, 1f, 0.5f), Cue.Go);
                    else if (me.Mines < _mines || me.Traps < _traps) Did("Trampa puesta", at, new Color(1f, 0.5f, 0.2f), Cue.Stab);
                    else if (me.Turrets < _turrets) Did("Torreta puesta", at, new Color(0.4f, 0.75f, 1f), Cue.Go);
                }
            }
            _coins = me.Coins; _carried = me.Carried; _mines = me.Mines; _traps = me.Traps; _turrets = me.Turrets; _army = army;
        }

        private static void Did(string text, Vector3 at, Color color, Cue cue)
        {
            TabletToast(text);
            UiSounds.Play(cue);
            Fx.Ring(at, color, 3.5f);
            Fx.Sparks(at + Vector3.up, color, 24);
        }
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
            if (local == null || local.Object == null || !local.Object.IsValid) { _kills = -1; _coins = -1; return; }
            Goods(local);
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
