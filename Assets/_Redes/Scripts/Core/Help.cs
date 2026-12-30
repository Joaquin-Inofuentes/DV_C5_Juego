namespace Redes.Core
{
    /// <summary>Que hay que hacer y con que teclas: se muestra al preparar la partida y en la cuenta regresiva.</summary>
    public static class Help
    {
        public static string Goal(Mode mode, int level)
        {
            switch (mode)
            {
                case Mode.Solo: return "Todos contra todos: llega primero a las bajas.";
                case Mode.Teams: return "AZUL contra ROJO: cada baja suma para tu equipo.";
                case Mode.Flags: return "AZUL contra ROJO: lleva la bandera enemiga a tu base 3 veces.";
                case Mode.Moba: return "Empuja con tus súbditos, rompe una torre y destruye la base enemiga.";
                case Mode.Rts: return Modes.Story.At(level) != null ? Modes.Story.At(level).Brief : "Párate en los círculos para ganar oro y compra SOLDADOS y TANQUES.";
                case Mode.Escort: return "AZUL escolta la limusina y ROJO la frena.";
                case Mode.Versus: return "AZUL sobrevive 4 minutos; ROJO juega como infectado. En la revancha se cambian.";
                case Mode.Survival: return "Aguanta las oleadas. Revive compañeros y libera al que atrapen.";
                default:
                    switch (Modes.Campaign.At(level).Goal)
                    {
                        case Modes.Goal.Hold: return "Sigue con vida hasta que termine el tiempo.";
                        case Modes.Goal.Nests: return "Destruye 9 nidos, de a tres.";
                        case Modes.Goal.Samples: return "Párate en cada marca verde para tomar 9 muestras, de a tres.";
                        case Modes.Goal.Hunt: return "Caza a los grandes.";
                        case Modes.Goal.Boss: return "Derriba al jefe. A los que tienen escudo, pégales por detrás.";
                        case Modes.Goal.Plates: return "Pisen todas las placas a la vez.";
                        case Modes.Goal.Code: return "Pisa las consolas en el orden de colores indicado.";
                        case Modes.Goal.Carry: return "Lleven el combustible al generador. Cubran al que carga.";
                        case Modes.Goal.Escape: return "Resistan y después vayan todos juntos a la zona.";
                        default: return "Limpia la calle de zombies.";
                    }
            }
        }

        public static string Controls(bool touch, bool split)
        {
            if (!touch && !split && MatchSetup.Zombies)
                return "WASD + ratón · E objeto · Q lanzar · F golpear · G marcar · 1-5 cartas/tienda";
            if (touch) return "Palanca izquierda: moverse   ·   Palanca derecha: apuntar y disparar";
            return split ? "J1: WASD + ESPACIO dispara   ·   J2: FLECHAS + ENTER dispara"
                : "WASD: moverse   ·   Ratón: apuntar y disparar   ·   R: recargar   ·   CTRL: agacharse   ·   ESPACIO: teletransporte";
        }
    }
}
