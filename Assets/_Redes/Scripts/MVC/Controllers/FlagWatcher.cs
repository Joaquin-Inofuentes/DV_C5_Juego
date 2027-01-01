using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>
    /// Compara el estado replicado de las banderas y publica en el bus lo que paso (tomada, caida, devuelta,
    /// capturada), visto desde el jugador de este aparato. Imagen y sonido se suscriben aparte.
    /// </summary>
    public class FlagWatcher : MonoBehaviour
    {
        private MatchNetworkController _match;
        private readonly int[] _carrier = new int[2];
        private readonly Vector3[] _spot = new Vector3[2], _bases = new Vector3[2];
        private int _blue, _red;
        private bool _ready;

        public void Bind(MatchNetworkController match)
        {
            _match = match;
            Modes.Objectives.FindBases(_bases);
        }

        private void LateUpdate()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            var me = PlayerRegistry.Local;
            bool mineKnown = me != null && me.Object != null && me.Object.IsValid;
            int myFlag = mineKnown && me.Team == PlayerTeam.Red ? 1 : 0;

            // Capturada: sube el marcador. La bandera capturada es la contraria del que anoto.
            bool blueScored = _ready && _match.ScoreBlue > _blue, redScored = _ready && _match.ScoreRed > _red;
            if (blueScored) Say(FlagMoment.Captured, 1, myFlag == 1, false);
            if (redScored) Say(FlagMoment.Captured, 0, myFlag == 0, false);
            _blue = _match.ScoreBlue;
            _red = _match.ScoreRed;

            for (int f = 0; f < 2; f++)
            {
                int carrier = _match.FlagCarriers[f];
                Vector3 spot = _match.FlagSpots[f];
                bool scored = f == 1 ? blueScored : redScored;
                if (_ready && !scored)
                {
                    bool mine = mineKnown && carrier == me.Seat + 1;
                    if (carrier > 0 && _carrier[f] != carrier) Say(FlagMoment.Taken, f, f == myFlag, mine);
                    else if (carrier == 0 && _carrier[f] > 0) Say(AtBase(f, spot) ? FlagMoment.Returned : FlagMoment.Dropped, f, f == myFlag, false);
                    else if (carrier == 0 && AtBase(f, spot) && !AtBase(f, _spot[f])) Say(FlagMoment.Returned, f, f == myFlag, false);
                }
                _carrier[f] = carrier;
                _spot[f] = spot;
            }
            _ready = _match.Phase == MatchPhase.Playing;
        }

        private bool AtBase(int flag, Vector3 spot) => (spot - _bases[flag]).sqrMagnitude < 0.5f;

        private static void Say(FlagMoment moment, int flag, bool ours, bool mine)
        {
            RedesLog.Info(RedesLog.MATCH, "bandera " + flag + " " + moment + (ours ? " propia" : " rival") + (mine ? " (la llevo)" : ""));
            GameBus.Emit(new FlagChanged(moment, flag, ours, mine));
        }
    }
}
