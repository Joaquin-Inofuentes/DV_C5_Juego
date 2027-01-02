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
        /// <summary>Partida local contra la IA: el segundo jugador lo maneja BotBrain y la pantalla no se divide.</summary>
        public static bool Bot;
        /// <summary>Dos personas en este equipo, con la pantalla dividida.</summary>
        public static bool Split => Enabled && !Bot;

        public static PlayerRef SecondPlayer(NetworkRunner runner) => PlayerRef.None;

        /// <summary>
        /// Los jugadores se sientan enfrentados. Grados (antihorario) que hay que girar lo de cada uno para que lo vea derecho:
        /// La pantalla se parte en izquierda y derecha: J1 se sienta en el lateral izquierdo y J2 en el derecho.
        /// </summary>
        /// <summary>La pone quien lee los controles: Core no sabe de pantallas tactiles.</summary>
        public static System.Func<bool> Touch = () => false;

        public static float Facing(int slot) => !Touch() ? 0f :   // frente a un monitor no hay nadie enfrente
            (slot == 0 ? -90f : 90f);

        /// <summary>0 = jugador 1, 1 = jugador 2.</summary>
        public static int Slot(PlayerRef player, NetworkRunner runner) => player == runner.LocalPlayer ? 0 : 1;
    }
}
