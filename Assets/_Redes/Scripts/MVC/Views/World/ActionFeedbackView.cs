using Redes.Core;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Mira al soldado propio y responde a lo que hace: cada baja, compra y objeto usado se ve, se oye y se lee.</summary>
    public class ActionFeedbackView : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.85f, 0.25f), Green = new Color(0.4f, 1f, 0.5f),
            Orange = new Color(1f, 0.5f, 0.2f), Blue = new Color(0.4f, 0.75f, 1f);
        private int _kills = -1, _coins = -1, _carried, _mines, _traps, _turrets, _army;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("[Actions]", typeof(ActionFeedbackView)));

        private void Update()
        {
            var me = PlayerRegistry.Local;
            if (me == null || me.Object == null || !me.Object.IsValid) { _kills = _coins = -1; return; }
            Goods(me);
            if (_kills >= 0 && me.Kills > _kills)
            {
                TabletPage.Kill(me.Kills);
                UiSounds.Play(Cue.Punch);
            }
            _kills = me.Kills;
        }

        private void Goods(Redes.Player.NetworkPlayer me)
        {
            var match = MatchNetworkController.Instance;
            int army = match != null && MatchSetup.Active == Mode.Rts ? War.Army(match, me.Team) : 0;
            if (_coins >= 0 && me.Health.IsAlive)
            {
                Vector3 at = me.transform.position;
                if (army > _army) Did("Tropa comprada", at, Gold, Cue.LevelUp);
                if (MatchSetup.Zombies)
                {
                    if (me.Coins < _coins) Did("¡Comprado!", at, Gold, Cue.LevelUp);
                    else if (me.Carried == 0 && _carried != 0) Did("Usaste tu objeto", at, Green, Cue.Go);
                    else if (me.Mines < _mines || me.Traps < _traps) Did("Trampa puesta", at, Orange, Cue.Stab);
                    else if (me.Turrets < _turrets) Did("Torreta puesta", at, Blue, Cue.Go);
                }
            }
            _coins = me.Coins; _carried = me.Carried; _mines = me.Mines; _traps = me.Traps; _turrets = me.Turrets; _army = army;
        }

        private static void Did(string text, Vector3 at, Color color, Cue cue)
        {
            TabletPage.Toast(text);
            UiSounds.Play(cue);
            Fx.Ring(at, color, 3.5f);
            Fx.Sparks(at + Vector3.up, color, 24);
        }
    }
}
