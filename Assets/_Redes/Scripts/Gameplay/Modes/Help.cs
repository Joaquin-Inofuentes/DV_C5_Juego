using Redes.Core;
namespace Redes.Modes
{
    /// <summary>Que hay que hacer y con que teclas: se muestra al preparar la partida y en la cuenta regresiva.</summary>
    public static class Help
    {
        public static string Goal(Mode mode, int level)
        {
            switch (mode)
            {
                case Mode.Solo: return "Todos contra todos: llega primero a la meta de bajas.";
                case Mode.Teams: return "AZUL vs ROJO: cada baja suma para tu equipo.";
                case Mode.Flags: return "AZUL vs ROJO: lleva la bandera enemiga a tu base, 3 veces.";
                case Mode.Moba: return "Avanza con tus súbditos, rompe una torre y destruye la base enemiga.";
                case Mode.Rts: return Modes.Story.At(level) != null ? Modes.Story.At(level).Brief : "Párate en los círculos para ganar oro y compra SOLDADOS y TANQUES.";
                case Mode.Escort: return "AZUL escolta la limusina, ROJO la frena.";
                case Mode.Versus: return "AZUL aguanta 4 minutos; ROJO son infectados. Se cambian en la revancha.";
                case Mode.Survival: return "Aguanta las oleadas. Revive compañeros y libera a los atrapados.";
                default:
                    switch (Modes.Campaign.At(level).Goal)
                    {
                        case Modes.Goal.Hold: return "Sobrevive hasta que termine el reloj.";
                        case Modes.Goal.Nests: return "Destruye 9 nidos, de a tres.";
                        case Modes.Goal.Samples: return "Párate en cada punto verde y toma 9 muestras, de a tres.";
                        case Modes.Goal.Hunt: return "Caza a los grandes.";
                        case Modes.Goal.Boss: return "Derriba al jefe. A los de escudo, pégales por la espalda.";
                        case Modes.Goal.Plates: return "Pisen todas las placas al mismo tiempo.";
                        case Modes.Goal.Code: return "Pisa las consolas en el orden de colores indicado.";
                        case Modes.Goal.Carry: return "Lleva el combustible al generador. Cubre al que carga.";
                        case Modes.Goal.Escape: return "Aguanten y luego vayan juntos a la zona.";
                        default: return "Limpia la calle de zombies.";
                    }
            }
        }

        public static string Controls(bool touch, bool split)
        {
            if (!touch && !split && MatchSetup.Zombies)
                return "WASD + ratón · E objeto · Q trampa · 4 torreta · F golpe · G marcar · 1-3 tienda";
            if (touch) return "Stick izquierdo: mover   ·   Stick derecho: apuntar y disparar";
            return split ? "J1: WASD + ESPACIO dispara   ·   J2: FLECHAS + ENTER dispara"
                : "WASD: mover   ·   Ratón: apuntar y disparar   ·   R: recargar   ·   CTRL: agacharse   ·   ESPACIO: teletransporte";
        }
    }
}
