using Fusion;

namespace Redes.Core
{
    /// <summary>
    /// Modo "pantalla partida": dos jugadores en el mismo equipo, sin internet (Fusion en modo Single).
    /// El segundo jugador no tiene conexion (PlayerRef.None); asi balas, dano y
    /// resultado lo distinguen igual que en linea.
    /// </summary>
    public static class SplitScreen
    {
        public static bool Enabled;
        /// <summary>false: mitades izquierda/derecha. true: mitades arriba/abajo.</summary>
        public static bool Stacked;
        /// <summary>Partida local contra la IA: el segundo jugador lo maneja BotBrain y la pantalla no se divide.</summary>
        public static bool Bot;
        /// <summary>Dos personas en este equipo, con la pantalla dividida.</summary>
        public static bool Split => Enabled && !Bot;

        public static PlayerRef SecondPlayer(NetworkRunner runner) => PlayerRef.None;

        /// <summary>
        /// Los jugadores se sientan enfrentados. Grados (antihorario) que hay que girar lo de cada uno para que lo vea derecho:
        /// arriba/abajo, J1 abajo (0) y J2 arriba (180); izquierda/derecha, J1 en el lateral izquierdo y J2 en el derecho.
        /// </summary>
        public static float Facing(int slot) => !Redes.Photon.TouchSticks.Active ? 0f :   // frente a un monitor no hay nadie enfrente
            Stacked ? (slot == 0 ? 0f : 180f) : (slot == 0 ? -90f : 90f);

        /// <summary>0 = jugador 1, 1 = jugador 2.</summary>
        public static int Slot(PlayerRef player, NetworkRunner runner) => player == runner.LocalPlayer ? 0 : 1;
    }
}
