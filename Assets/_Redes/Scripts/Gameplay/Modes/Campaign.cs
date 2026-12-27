using Redes.Maps;

namespace Redes.Modes
{
    public readonly struct Line
    {
        public readonly string Who, Text;
        public Line(string who, string text) { Who = who; Text = text; }
    }

    public enum Goal { Purge, Hold, Nests, Samples, Hunt, Boss }

    /// <summary>Aviso por radio a mitad del nivel: se dispara al llegar a cierto avance y puede traer refuerzos.</summary>
    public readonly struct Beat
    {
        public readonly float At;
        public readonly Line Line;
        public readonly int Walkers, Runners, Brutes;

        public Beat(float at, string who, string text, int walkers = 0, int runners = 0, int brutes = 0)
        {
            At = at;
            Line = new Line(who, text);
            Walkers = walkers;
            Runners = runners;
            Brutes = brutes;
        }
    }

    public class Chapter
    {
        public string Name;
        public MapId Map;
        public Goal Goal;
        public int Target;   // bajas, segundos, nidos, muestras o brutos, segun el objetivo
        public Line[] Intro, Outro;
        public Beat[] Beats;
    }

    /// <summary>Guion de la campana "Operacion Ultima Luz": seis capitulos, un mapa y un objetivo distinto en cada uno.</summary>
    public static class Campaign
    {
        private const string Central = "CENTRAL", Vega = "SARGENTO VEGA", Luna = "CABO LUNA", Ibarra = "DRA. IBARRA";

        private static Line L(string who, string text) => new Line(who, text);
        private static Line Title(string text) => new Line("", text);

        public static readonly Chapter[] Chapters =
        {
            new Chapter
            {
                Name = "EL PRIMER GRITO", Map = MapId.City, Goal = Goal.Purge, Target = 120,
                Intro = new[]
                {
                    Title("OPERACIÓN ÚLTIMA LUZ\nCapítulo 1  ·  El primer grito"),
                    L(Central, "Equipo Azul, la ciudad dejó de responder hace cuarenta minutos."),
                    L(Luna, "Sargento... la gente de la avenida no está caminando bien."),
                    L(Vega, "No son gente. Ya no."),
                    L(Central, "Limpien la avenida. Hay una doctora que pide auxilio desde algún lado, y no podemos oírla con ese ruido."),
                    L(Vega, "Formación. Si alguno cae, se lo levanta. Nadie queda atrás.")
                },
                Beats = new[]
                {
                    new Beat(0.12f, Central, "Registro: primer brote reportado a las 3:10. Borren esa hora de sus informes."),
                    new Beat(0.3f, Luna, "¡Vienen más de las calles laterales!", walkers: 4),
                    new Beat(0.48f, Vega, "¿Vieron los uniformes? Algunos eran de los nuestros. Equipo Rojo.", walkers: 4),
                    new Beat(0.65f, Central, "Los disparos los atraen. Aguanten: vienen los rápidos.", runners: 4),
                    new Beat(0.85f, Luna, "Sargento, ese llevaba una credencial: Laboratorio del Lago.", walkers: 3, runners: 2)
                },
                Outro = new[]
                {
                    L(Ibarra, "¿Hola? ¿Me escuchan? Soy la doctora Ibarra. No vengan al hospital: ya no existe."),
                    L(Vega, "¿Dónde está, doctora?"),
                    L(Ibarra, "En el último tren del patio. Sé cómo empezó esto. Dense prisa.")
                }
            },
            new Chapter
            {
                Name = "EL ÚLTIMO TREN", Map = MapId.TrainYard, Goal = Goal.Hold, Target = 240,
                Intro = new[]
                {
                    Title("Capítulo 2  ·  El último tren"),
                    L(Ibarra, "El maquinista necesita cuatro minutos para soltar los frenos."),
                    L(Luna, "Cuatro minutos. Acá. Con eso viniendo de todos lados."),
                    L(Vega, "Espalda contra espalda. Y ojo con las vías: el tren de carga no frena."),
                    L(Ibarra, "Sargento... si me muerden antes de hablar, no me dejen convertirme.")
                },
                Beats = new[]
                {
                    new Beat(0.12f, Ibarra, "Ese olor es el líquido de frenos. Aguanten, el maquinista trabaja."),
                    new Beat(0.35f, Ibarra, "¡Ahí, entre los vagones! ¡Corren!", runners: 5),
                    new Beat(0.52f, Central, "Equipo Azul, ese tren no tiene autorización para salir.", walkers: 6),
                    new Beat(0.7f, Vega, "¡Uno grande! ¡Concentren el fuego!", brutes: 1, walkers: 3),
                    new Beat(0.88f, Luna, "¡Ya casi! ¡No se separen del andén!", runners: 6)
                },
                Outro = new[]
                {
                    L(Luna, "¡Se mueve! ¡El tren se mueve!"),
                    L(Ibarra, "No salimos de la ciudad. Todavía no."),
                    L(Ibarra, "Se reproducen en nidos, bajo el depósito de combustible. Si no los queman, mañana son el doble."),
                    L(Central, "Negativo, Equipo Azul. Sigan a la zona de extracción."),
                    L(Vega, "Central, no la copio. Vamos a los nidos.")
                }
            },
            new Chapter
            {
                Name = "QUEMAR LOS NIDOS", Map = MapId.FuelDepot, Goal = Goal.Nests, Target = 9,
                Intro = new[]
                {
                    Title("Capítulo 3  ·  Quemar los nidos"),
                    L(Ibarra, "Son tres camadas de tres. Laten. Mientras estén vivos, seguirán saliendo."),
                    L(Vega, "Los barriles explotan con un disparo. Úsenlos."),
                    L(Luna, "Central lleva una hora sin contestarme. ¿No les parece raro?"),
                    L(Vega, "Me parece que primero quemamos esto.")
                },
                Beats = new[]
                {
                    new Beat(0.1f, Luna, "Laten al mismo ritmo, Sargento. Como si se hablaran."),
                    new Beat(0.3f, Ibarra, "¡Van cayendo! Los otros lo sintieron. Vienen a defenderlos.", runners: 5),
                    new Beat(0.45f, Ibarra, "Estos tanques llevan el sello de Central. Los alimentaban a propósito.", walkers: 5),
                    new Beat(0.6f, Luna, "¡La última camada está furiosa!", brutes: 2),
                    new Beat(0.82f, Vega, "Si esto se sabe, alguien va presa. Por eso quieren quemarlo todo.", runners: 4)
                },
                Outro = new[]
                {
                    L(Ibarra, "Eso nos compra una noche. Para terminarlo necesito tres muestras del primer brote."),
                    L(Vega, "¿Y dónde fue el primer brote?"),
                    L(Ibarra, "En el lago. Donde Central tenía su estación de pruebas."),
                    L(Luna, "¿Dijo Central?")
                }
            },
            new Chapter
            {
                Name = "LA VERDAD BAJO EL HIELO", Map = MapId.FrozenLake, Goal = Goal.Samples, Target = 9,
                Intro = new[]
                {
                    Title("Capítulo 4  ·  La verdad bajo el hielo"),
                    L(Ibarra, "Nueve muestras, de a tres, marcadas en verde. Quédense sobre cada una para extraerla."),
                    L(Vega, "El hielo resbala. Medido cada paso."),
                    L(Ibarra, "Yo trabajé acá. Cuando quise denunciar lo que hacíamos, me encerraron en el hospital."),
                    L(Luna, "¿Quiénes la encerraron, doctora?"),
                    L(Ibarra, "La voz que les da las órdenes.")
                },
                Beats = new[]
                {
                    new Beat(0.1f, Ibarra, "Mi oficina estaba ahí. Todavía debe estar la foto de mi hermano."),
                    new Beat(0.3f, Central, "Equipo Azul. Entreguen a la doctora y habrá un helicóptero para ustedes.", walkers: 5),
                    new Beat(0.45f, Luna, "Encontré una bitácora: 'Sujeto cero, voluntario. No se le informó el riesgo'.", walkers: 4),
                    new Beat(0.6f, Vega, "Ahí está mi respuesta, Central. Apago la radio.", runners: 5, brutes: 1),
                    new Beat(0.85f, Ibarra, "Firmé ese protocolo, Sargento. Yo. Déjenme arreglarlo.", runners: 5)
                },
                Outro = new[]
                {
                    L(Ibarra, "Con esto puedo hacer el antídoto. Falta calor: los hornos de la fundición."),
                    L(Central, "Les di una oportunidad. A medianoche la ciudad arde. Ustedes incluidos."),
                    L(Vega, "Entonces tenemos hasta medianoche.")
                }
            },
            new Chapter
            {
                Name = "LA FUNDICIÓN", Map = MapId.LavaForge, Goal = Goal.Hunt, Target = 15,
                Intro = new[]
                {
                    Title("Capítulo 5  ·  La fundición"),
                    L(Ibarra, "El antídoto se está cocinando. El olor atrae a los grandes."),
                    L(Luna, "¿Qué tan grandes?"),
                    L(Vega, "Quince. Del tamaño de una puerta. Caigan ellos o caemos nosotros."),
                    L(Vega, "No pisen la lava. Y si un compañero cae, cúbranlo y levántenlo.")
                },
                Beats = new[]
                {
                    new Beat(0.1f, Vega, "Doctora, ¿esto cura o mata? ...Contésteme después."),
                    new Beat(0.25f, Ibarra, "¡Va la mitad de la mezcla! ¡No dejen que rompan el horno!", runners: 4),
                    new Beat(0.5f, Ibarra, "No cura a los que ya cayeron. Solo detiene la voz que los une.", runners: 4),
                    new Beat(0.75f, Luna, "¡Queda uno! ¡Y trae compañía!", walkers: 6, runners: 3),
                    new Beat(0.9f, Central, "Sargento Vega: su familia está en la lista de evacuados. Piénselo.", walkers: 6)
                },
                Outro = new[]
                {
                    L(Ibarra, "Está listo. Hay que inyectárselo al primero de todos: los demás lo siguen."),
                    L(Vega, "¿El paciente cero?"),
                    L(Ibarra, "Se llamaba Tomás. Era mi hermano.")
                }
            },
            new Chapter
            {
                Name = "PACIENTE CERO", Map = MapId.LaserLab, Goal = Goal.Boss, Target = 1,
                Intro = new[]
                {
                    Title("Capítulo 6  ·  Paciente cero"),
                    L(Central, "Once minutos, Equipo Azul. No van a llegar."),
                    L(Ibarra, "Él está adentro. Bájenle las defensas; la dosis se la pongo yo."),
                    L(Vega, "Los láseres siguen encendidos. Cuidado dónde pisan."),
                    L(Luna, "Sargento... fue un honor."),
                    L(Vega, "Guardate eso para cuando salgamos.")
                },
                Beats = new[]
                {
                    new Beat(0.12f, Vega, "Ahí está. Todo lo que caminó en esta ciudad le responde a él."),
                    new Beat(0.33f, Ibarra, "¡Tomás, soy yo! ...No me reconoce. Está llamando a los otros.", walkers: 6),
                    new Beat(0.5f, Luna, "Central está escuchando. Dejé el micrófono abierto, a ver qué dicen.", walkers: 5),
                    new Beat(0.66f, Vega, "¡Se está poniendo rabioso! ¡No paren ahora!", runners: 6, brutes: 1),
                    new Beat(0.85f, Ibarra, "¡Se frena! Me escuchó... ¡Un poco más y le pongo la dosis!", runners: 5)
                },
                Outro = new[]
                {
                    L(Ibarra, "Ya está... Tranquilo, Tomi. Ya está."),
                    L(Luna, "Se quedaron quietos. Todos. En toda la ciudad."),
                    L(Vega, "Central, habla el Sargento Vega. Transmito en todas las frecuencias lo que hicieron."),
                    L(Vega, "Si queman la ciudad ahora, el mundo sabe por qué."),
                    Title("Cancelaron el fuego a las 23:59.\nFIN DE LA CAMPAÑA")
                }
            }
        };

        public static Chapter At(int level) => Chapters[level % Chapters.Length];
        public static MapId Map(int level) => At(level).Map;
        public static Line[] Intro(int level) => At(level).Intro;
        public static Line[] Outro(int level) => At(level).Outro;
    }
}
