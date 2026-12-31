using Fusion;
using Redes.Core;

namespace Redes.Photon
{
    /// <summary>De donde sale el input de un jugador: la red en linea, o los controles locales en pantalla partida.</summary>
    public static class PlayerInputSource
    {
#if UNITY_EDITOR
        /// <summary>Solo editor: WalkProbe maneja a los jugadores de la pantalla partida.</summary>
        public static System.Func<int, UnityEngine.Vector3, NetworkInputData> Probe;
#endif
        /// <summary>-auto (o ?auto=1): la IA juega tambien por la persona, para probar y balancear.</summary>
        public static readonly bool Auto = RedesLog.ReadArgument("-auto") != null;

        public static bool TryGet(NetworkBehaviour who, out NetworkInputData data)
        {
            var player = who.GetComponent<Redes.Player.NetworkPlayer>();
            if (player.IsBot || Auto)
            {
                data = who.Object.HasStateAuthority ? BotBrain.Read(player) : default;
                return who.Object.HasStateAuthority;
            }
            if (!SplitScreen.Enabled) return who.GetInput(out data);
#if UNITY_EDITOR
            if (Probe != null) { data = Probe(player.Seat, who.transform.position); return true; }
#endif
            if (SplitScreen.Split)
            {
                data = TouchSticks.ReadSplit(player.Seat, who.transform.position);
                GameBus.Emit(new InputSampled(player.Seat, data.Buttons.Bits, true));
            }
            else data = LocalInputReader.Read();
            return true;
        }
    }
}
