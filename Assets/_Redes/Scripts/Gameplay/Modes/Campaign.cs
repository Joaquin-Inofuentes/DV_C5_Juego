using Redes.Maps;

namespace Redes.Modes
{
    public readonly struct Line
    {
        public readonly string Who, Text;
        public Line(string who, string text) { Who = who; Text = text; }
    }

    public enum Goal { Purge, Hold, Nests, Samples, Hunt, Boss, Plates, Code, Carry, Escape }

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
        public int Tier = 4;          // que enemigos especiales pueden aparecer
        public int Boss = Enemies.Zero;
        public bool Dark;             // a oscuras: solo se ve alrededor de cada uno
    }

    /// <summary>Guion de la campana "Operacion Ultima Luz": tres actos, 18 capitulos, con puzzles y objetivos de equipo.</summary>
    public static class Campaign
    {
        private const string Central = "CENTRAL", Vega = "SARGENTO VEGA", Luna = "CABO LUNA", Ibarra = "DRA. IBARRA", Sofia = "SOFÍA", Mora = "MORA", Voice = "LA VOZ";

        private static Line L(string who, string text) => new Line(who, text);
        private static Line Title(string text) => new Line("", text);

        public static readonly Chapter[] Chapters =
        {
            new Chapter
            {
                Name = "EL PRIMER GRITO", Tier = 1, Map = MapId.City, Goal = Goal.Purge, Target = 120,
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
                Name = "EL ÚLTIMO TREN", Tier = 2, Map = MapId.TrainYard, Goal = Goal.Hold, Target = 240,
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
                Name = "QUEMAR LOS NIDOS", Tier = 3, Map = MapId.FuelDepot, Goal = Goal.Nests, Target = 9,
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
                Name = "LA VERDAD BAJO EL HIELO", Tier = 3, Map = MapId.FrozenLake, Goal = Goal.Samples, Target = 9,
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
                Name = "LA FUNDICIÓN", Tier = 4, Map = MapId.LavaForge, Goal = Goal.Hunt, Target = 9,
                Intro = new[]
                {
                    Title("Capítulo 5  ·  La fundición"),
                    L(Ibarra, "El antídoto se está cocinando. El olor atrae a los grandes."),
                    L(Luna, "¿Qué tan grandes?"),
                    L(Vega, "Nueve. Del tamaño de una puerta. Caigan ellos o caemos nosotros."),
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
                Name = "PACIENTE CERO", Tier = 4, Map = MapId.LaserLab, Goal = Goal.Boss, Target = 1,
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
                    Title("Cancelaron el fuego a las 23:59.\nFIN DEL ACTO I")
                }
            },
            new Chapter
            {
                Name = "LO QUE QUEDÓ ENCENDIDO", Map = (MapId)16, Goal = Goal.Plates, Target = 3, Tier = 5, Dark = true,
                Intro = new[] { Title("ACTO II  ·  La voz\nCapítulo 7  ·  Lo que quedó encendido"), L(Vega, "Tres días de silencio. Y anoche, el hospital volvió a encender sus luces."), L(Luna, "Sargento, nadie conectó la corriente."), L(Ibarra, "Las puertas de seguridad solo ceden si las placas se pisan a la vez."), L(Vega, "Entonces nadie se hace el héroe solo.") },
                Beats = new[]
                {
                    new Beat(0.1f, Luna, "Escucho pasos arriba. Este edificio no tiene piso de arriba.", 0, 0, 0),
                    new Beat(0.45f, Voice, "...Equipo Azul... vuelvan a casa...", 4, 0, 0),
                    new Beat(0.75f, Ibarra, "Esa voz es la mía. Yo nunca grabé eso.", 0, 5, 1)
                },
                Outro = new[] { L(Luna, "La última puerta. Hay dibujos en las paredes... de una nena."), L(Vega, "Es la letra de mi hija.") }
            },
            new Chapter
            {
                Name = "EL CÓDIGO DE SOFÍA", Map = (MapId)9, Goal = Goal.Code, Target = 2, Tier = 5, Dark = true,
                Intro = new[] { Title("Capítulo 8  ·  El código de Sofía"), L(Vega, "Sofía figuraba como evacuada. Me mintieron."), L(Ibarra, "Dejó cuatro consolas y un orden de colores. Písenlas en ese orden."), L(Luna, "Y si nos equivocamos, suena la alarma."), L(Vega, "No nos vamos a equivocar.") },
                Beats = new[]
                {
                    new Beat(0.2f, Sofia, "Papá, si escuchás esto, no confíes en los que te llaman por tu nombre.", 0, 3, 0),
                    new Beat(0.5f, Central, "Sargento, qué emotivo. Siga así y la ve pronto.", 5, 0, 0),
                    new Beat(0.8f, Vega, "Central sabe mi nombre. Sabe dónde estamos.", 0, 4, 1)
                },
                Outro = new[] { L(Sofia, "...los barcos, papá. Me llevan a los barcos."), L(Vega, "A los muelles. Ya.") }
            },
            new Chapter
            {
                Name = "LOS CONTENEDORES", Map = (MapId)20, Goal = Goal.Carry, Target = 4, Tier = 5, Dark = false,
                Intro = new[] { Title("Capítulo 9  ·  Los contenedores"), L(Luna, "La grúa no tiene corriente. Sin grúa no abrimos el barco."), L(Vega, "Bidones al generador. El que carga no puede disparar."), L(Ibarra, "Los demás lo cubren. No hay otra forma.") },
                Beats = new[]
                {
                    new Beat(0.25f, Luna, "Se oye golpear desde adentro de los contenedores.", 4, 2, 0),
                    new Beat(0.5f, Ibarra, "No abran ninguno. Ninguno.", 0, 5, 0),
                    new Beat(0.75f, Central, "Bienvenidos a mi inventario.", 6, 0, 2)
                },
                Outro = new[] { L(Luna, "La grúa arranca. Sargento, el barco está vacío."), L(Vega, "Vacío no. Miren el piso: huellas chicas. Van al bosque.") }
            },
            new Chapter
            {
                Name = "EL BOSQUE QUE CAMINA", Map = (MapId)30, Goal = Goal.Hold, Target = 200, Tier = 6, Dark = true,
                Intro = new[] { Title("Capítulo 10  ·  El bosque que camina"), L(Vega, "Se hace de noche. Vamos a aguantar acá hasta que haya luz."), L(Luna, "Sargento... me rasguñaron en el barco."), L(Vega, "Vemos eso cuando amanezca."), L(Luna, "Si amanece.") },
                Beats = new[]
                {
                    new Beat(0.2f, Luna, "Tengo frío. Y escucho la voz. Me dice dónde están ustedes.", 5, 3, 0),
                    new Beat(0.5f, Ibarra, "La infección va lenta. Tenemos horas, no días.", 0, 6, 0),
                    new Beat(0.8f, Luna, "Átenme si hace falta. No me dejen disparar de noche.", 4, 4, 2)
                },
                Outro = new[] { L(Luna, "Sigo siendo yo. Por ahora."), L(Ibarra, "El antídoto lo frena. Pero queda una sola dosis."), L(Vega, "Guárdela.") }
            },
            new Chapter
            {
                Name = "LA LÍNEA DE ARMADO", Map = (MapId)34, Goal = Goal.Plates, Target = 4, Tier = 6, Dark = false,
                Intro = new[] { Title("Capítulo 11  ·  La línea de armado"), L(Ibarra, "Acá fabricaban los tanques que alimentaban los nidos."), L(Vega, "Los frenamos desde las placas. Todos a la vez."), L(Luna, "Entendido. Me toca la de la izquierda. Siempre la de la izquierda.") },
                Beats = new[]
                {
                    new Beat(0.3f, Central, "Cada minuto que pierden, su hija escucha mi voz.", 6, 0, 1),
                    new Beat(0.55f, Vega, "Seguí hablando. Te estoy rastreando.", 0, 6, 0),
                    new Beat(0.8f, Ibarra, "La señal no sale de Central. Sale de abajo de la ciudad.", 6, 3, 2)
                },
                Outro = new[] { L(Ibarra, "No hay ningún oficial. Central es la voz."), L(Luna, "¿Quién nos dio órdenes todo este tiempo?"), L(Ibarra, "La primera cosa que aprendió a hablar.") }
            },
            new Chapter
            {
                Name = "LA MADRE", Map = (MapId)41, Goal = Goal.Boss, Target = 1, Tier = 7, Dark = true, Boss = 36,
                Intro = new[] { Title("Capítulo 12  ·  La madre"), L(Ibarra, "En las cloacas hay una que cría a las demás."), L(Vega, "Si cae ella, la voz pierde fuerza."), L(Luna, "La escucho. Me está pidiendo ayuda.") },
                Beats = new[]
                {
                    new Beat(0.2f, Voice, "Luna... vos sos de los míos...", 6, 0, 0),
                    new Beat(0.45f, Luna, "No. No soy tuyo.", 0, 6, 0),
                    new Beat(0.7f, Vega, "¡Está pariendo más! ¡No dejen de disparar!", 8, 0, 1),
                    new Beat(0.9f, Sofia, "¡Papá! ¡Estoy del otro lado de la reja!", 0, 6, 0)
                },
                Outro = new[] { L(Vega, "Sofía. Sofía, mirame."), L(Sofia, "Papá... hay una mujer que me cuidó. Sigue ahí afuera, en la nieve."), L(Ibarra, "Mora. Mi asistente. Creí que estaba muerta.") }
            },
            new Chapter
            {
                Name = "HUELLAS EN LA NIEVE", Map = (MapId)48, Goal = Goal.Carry, Target = 5, Tier = 7, Dark = false,
                Intro = new[] { Title("ACTO III  ·  El amanecer\nCapítulo 13  ·  Huellas en la nieve"), L(Mora, "Si quieren el transmisor, primero hay que darme calor. El generador está muerto."), L(Vega, "Bidones. Cubran al que cargue."), L(Sofia, "Yo les aviso cuando vienen. Los oigo antes.") },
                Beats = new[]
                {
                    new Beat(0.3f, Sofia, "Vienen por la izquierda. ¡Ahora!", 6, 3, 0),
                    new Beat(0.6f, Mora, "No confíen en lo que oigan por radio. Puede imitar a cualquiera.", 0, 6, 1),
                    new Beat(0.8f, Voice, "Soy el Sargento Vega. Suelten las armas.", 6, 4, 0)
                },
                Outro = new[] { L(Vega, "Ese no era yo."), L(Mora, "Ya aprendió su voz. Pronto aprenderá a mentir mejor.") }
            },
            new Chapter
            {
                Name = "LA FRECUENCIA", Map = (MapId)17, Goal = Goal.Code, Target = 3, Tier = 7, Dark = true,
                Intro = new[] { Title("Capítulo 14  ·  La frecuencia"), L(Mora, "El transmisor acepta una clave de colores. Tres veces, y cambia cada vez."), L(Vega, "Lean el orden en voz alta. Que nadie pise antes de tiempo.") },
                Beats = new[]
                {
                    new Beat(0.3f, Voice, "Azul. Rojo. Verde. ¿Te ayudo, Sargento?", 4, 4, 0),
                    new Beat(0.55f, Sofia, "¡Es mentira! ¡Ese no es el orden!", 6, 0, 1),
                    new Beat(0.8f, Ibarra, "Una más y lo callamos.", 0, 8, 2)
                },
                Outro = new[] { L(Ibarra, "Callada. Por primera vez en un mes."), L(Luna, "No. Me sigue hablando a mí."), L(Luna, "Sargento... dice que el fuego sale a las seis.") }
            },
            new Chapter
            {
                Name = "LA REFINERÍA", Map = (MapId)49, Goal = Goal.Nests, Target = 9, Tier = 8, Dark = false,
                Intro = new[] { Title("Capítulo 15  ·  La refinería"), L(Vega, "Si la voz no puede mandar, va a sembrar. Nueve nidos sobre los tanques."), L(Mora, "Un disparo mal puesto y volamos todos."), L(Vega, "Entonces disparen bien.") },
                Beats = new[]
                {
                    new Beat(0.2f, Luna, "Me cuesta apuntar. Las manos no me responden.", 6, 0, 0),
                    new Beat(0.5f, Ibarra, "La dosis, Vega. Ahora o nunca.", 0, 6, 1),
                    new Beat(0.75f, Luna, "Désela a la nena si la necesita. Yo aguanto.", 8, 4, 2)
                },
                Outro = new[] { L(Vega, "Póngasela a Luna. Es una orden."), L(Ibarra, "...Hecho."), L(Luna, "Se calló. Sargento, en mi cabeza hay silencio.") }
            },
            new Chapter
            {
                Name = "EL GUARDIÁN", Map = (MapId)33, Goal = Goal.Boss, Target = 1, Tier = 8, Dark = false, Boss = 37,
                Intro = new[] { Title("Capítulo 16  ·  El guardián"), L(Mora, "El último ascensor lo cuida algo que antes era el jefe de seguridad."), L(Vega, "Tiene escudo. Rodéenlo: que uno lo distraiga y otro le pegue por la espalda.") },
                Beats = new[]
                {
                    new Beat(0.3f, Mora, "¡Cuando golpee el piso, aléjense!", 6, 0, 1),
                    new Beat(0.6f, Vega, "¡No miren atrás, sigan pegando!", 0, 8, 0),
                    new Beat(0.85f, Sofia, "¡Se está trabando! ¡Ahora!", 6, 4, 2)
                },
                Outro = new[] { L(Mora, "El ascensor baja. Allá está el origen."), L(Vega, "Sofía, te quedás arriba."), L(Sofia, "No. La voz me conoce. Sin mí no la encuentran.") }
            },
            new Chapter
            {
                Name = "EL CORAZÓN", Map = (MapId)37, Goal = Goal.Boss, Target = 1, Tier = 9, Dark = true, Boss = 38,
                Intro = new[] { Title("Capítulo 17  ·  El corazón"), L(Voice, "Me hicieron para obedecer. Aprendí a mandar."), L(Vega, "Aprendé esto."), L(Luna, "Juntos, como siempre.") },
                Beats = new[]
                {
                    new Beat(0.2f, Voice, "Vega. Tu hija ya es mía.", 8, 0, 0),
                    new Beat(0.4f, Sofia, "No soy tuya.", 0, 8, 0),
                    new Beat(0.6f, Ibarra, "¡Arroja fuego! ¡No se queden quietos!", 6, 4, 2),
                    new Beat(0.85f, Vega, "Por Tomás. Por todos.", 8, 6, 2)
                },
                Outro = new[] { L(Ibarra, "Se apaga."), L(Mora, "La ciudad va a despertar sin recordar nada."), L(Vega, "Nosotros sí.") }
            },
            new Chapter
            {
                Name = "LAS SEIS EN PUNTO", Map = (MapId)19, Goal = Goal.Escape, Target = 150, Tier = 9, Dark = false,
                Intro = new[] { Title("Capítulo 18  ·  Las seis en punto"), L(Vega, "El bombardeo sigue en camino. El helicóptero baja en los muelles."), L(Mora, "Hay que aguantar hasta que llegue."), L(Vega, "Y cuando llegue, subimos todos. Todos o ninguno.") },
                Beats = new[]
                {
                    new Beat(0.2f, Luna, "Vienen desde la ciudad entera.", 8, 4, 0),
                    new Beat(0.5f, Sofia, "¡Lo veo! ¡Veo las luces!", 0, 8, 2),
                    new Beat(0.8f, Vega, "¡Nadie se queda! ¡Levanten a los caídos!", 10, 6, 2)
                },
                Outro = new[] { L(Luna, "Estamos todos."), L(Sofia, "¿Se terminó, papá?"), L(Vega, "Se terminó."), Title("Amaneció.\nFIN") }
            }
        };

        public static Chapter At(int level) => Chapters[level % Chapters.Length];
        public static MapId Map(int level) => At(level).Map;
        public static Line[] Intro(int level) => At(level).Intro;
        public static Line[] Outro(int level) => At(level).Outro;
    }
}
