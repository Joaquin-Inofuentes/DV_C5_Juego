namespace Redes.Core
{
    /// <summary>
    /// Single place for the console messages the assignment requires. Keeping the exact wording
    /// here means gameplay code never repeats string literals and the log validator can match them.
    /// </summary>
    public static class GameMessages
    {
        public static void RoomsFound(int count) => RedesLog.Info(RedesLog.LOBBY, $"Se encontraron {count} salas");
        public static void RoomCreated(string name) => RedesLog.Info(RedesLog.LOBBY, $"Se creo una sala llamada {name}");
        public static void WaitingForOpponent() => RedesLog.Info(RedesLog.LOBBY, "Se esta esperando al otro jugador");
        public static void RoomJoined(string name, string data) => RedesLog.Info(RedesLog.LOBBY, $"Se unio a la sala de {name} nombre y {data} datos");
        public static void MatchStartedWithTwoPlayers() => RedesLog.Info(RedesLog.MATCH, "se inicio el juego por q se tienen 2 jugadores");
        public static void GameStarted() => RedesLog.Info(RedesLog.MATCH, "Inicio el juego");
        public static void PlayerStarted(object player) => RedesLog.Info(RedesLog.PLAYER, $"Inicio el jugador {player}");
        public static void PlayerShot(object player) => RedesLog.Info(RedesLog.COMBAT, $"El jugador {player} disparo");
        public static void PlayerHit(object player) => RedesLog.Info(RedesLog.COMBAT, $"El jugador {player} recibio el impacto");
        public static void PlayerLost(object player) => RedesLog.Info(RedesLog.MATCH, $"El jugador {player} Perdio");
        public static void WinNotified(object player) => RedesLog.Info(RedesLog.MATCH, $"El jugador {player} recibio la notitifacion de q gano con action");
        public static void LoseNotified(object player) => RedesLog.Info(RedesLog.MATCH, $"El jugador {player} recibio la notificacion de q perdio con action");
        public static void DrawNotified(object player) => RedesLog.Info(RedesLog.MATCH, $"El jugador {player} recibio la notificacion de empate con action");
        public static void PhaseChanged(MatchPhase phase) => RedesLog.Info(RedesLog.SYNC, $"match phase -> {phase}");
        public static void PropDestroyed(int id, string name) => RedesLog.Info(RedesLog.SYNC, $"prop {id} destroyed ({name})");
        public static void WinLog() => RedesLog.Info(RedesLog.MATCH, "Se gano");
        public static void LoseLog() => RedesLog.Info(RedesLog.MATCH, "Se perdio");
        public static void ReturnedToMenu() => RedesLog.Info(RedesLog.LOBBY, "Se volvio al inicio");
    }
}
