using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Controllers
{
    /// <summary>
    /// Mira la partida desde afuera y publica en el bus cuando empieza, termina o el jugador se va, con los
    /// numeros del jugador de este aparato. La partida no sabe que existen metricas ni ranking.
    /// </summary>
    public class MatchWatcher : MonoBehaviour
    {
        private bool _playing;
        private MatchNumbers _numbers;
        private float _seconds;
        private int _frames, _shotsAtStart;
        private MatchResultAnnounced? _result;

        [RuntimeInitializeOnLoadMethod]
        private static void Install()
        {
            var go = new GameObject("[MatchWatcher]");
            DontDestroyOnLoad(go);
            go.AddComponent<MatchWatcher>();
        }

        private void OnEnable() => GameBus.On<MatchResultAnnounced>(OnResult);
        private void OnDisable() => GameBus.Off<MatchResultAnnounced>(OnResult);
        private void OnResult(MatchResultAnnounced result) => _result = result;

        private void Update()
        {
            var match = MatchNetworkController.Instance;
            bool valid = match != null && match.Object != null && match.Object.IsValid;
            var local = PlayerRegistry.Local;
            bool here = valid && local != null && local.Object != null && local.Object.IsValid;

            if (!_playing)
            {
                if (!here || match.Phase != MatchPhase.Playing) return;
                _playing = true;
                _seconds = 0f;
                _frames = 0;
                _result = null;
                _shotsAtStart = Shots(local);
                Read(match, local);
                GameBus.Emit(new MatchStarted(_numbers));
                return;
            }

            if (here && match.Phase == MatchPhase.Playing)
            {
                _seconds += Time.unscaledDeltaTime;
                _frames++;
                Read(match, local);
                return;
            }

            if (valid && match.Phase == MatchPhase.Finished)
            {
                if (_result == null) return;   // el anuncio viaja aparte y puede llegar despues
                if (here) Read(match, local);
                _playing = false;
                GameBus.Emit(new MatchEnded(_numbers, _result.Value.Won, _result.Value.Draw));
                return;
            }
            _playing = false;
            GameBus.Emit(new MatchLeft(_numbers));
        }

        private static int Shots(NetworkPlayer p) => p.TryGetComponent(out PlayerShooting gun) ? gun.ShootCount : 0;

        private void Read(MatchNetworkController match, NetworkPlayer local)
        {
            int people = 0, bots = 0;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                if (all[i].IsBot) bots++;
                else people++;
            }
            _numbers = new MatchNumbers
            {
                Mode = MatchSetup.Active,
                Map = MapDefs.UsesPicker(MatchSetup.Active) ? (int)MapDefs.Active : 0,
                Level = MatchSetup.Active == Mode.Rts ? MatchSetup.RtsLevel : match.Level,
                Connection = SplitScreen.Split ? "dividida" : SplitScreen.Enabled ? "solo" : "online",
                People = people, Bots = bots,
                PlayerName = local.Nickname, Kills = local.Kills, Deaths = local.Deaths, Streak = local.BestStreak,
                Shots = Mathf.Max(0, Shots(local) - _shotsAtStart),
                Seconds = _seconds,
                Fps = _seconds > 1f ? _frames / _seconds : 0f
            };
        }
    }
}
