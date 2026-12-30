using UnityEngine;

namespace Redes.Modes
{
    public enum StoryGoal { Destroy, Survive, Capture, Boss }

    /// <summary>Un capitulo de la historia del RTS: que hay que lograr, quien defiende y que oleadas llegan.</summary>
    public sealed class StoryChapter
    {
        /// <summary>Mapa del catalogo donde se pelea y cuantos soldados rojos manejados por la IA lo defienden.</summary>
        public int Map, Rivals;
        public string Name, Brief;
        public StoryGoal Goal;
        /// <summary>Segundos a aguantar (Survive) o con los tres puntos propios (Capture).</summary>
        public float Hold;
        public float Every = 20f;
        public int Towers = 1, Cap = 16;
        public UnitType[] Guards, Wave;
        public Line[] Intro;
        public Line Mid;
    }

    /// <summary>"IRON FRONT": la historia del RTS. El capitulo 0 es la escaramuza clasica.</summary>
    public static class Story
    {
        public const int Chapters = 10;
        /// <summary>En la historia juegan hasta 4 del lado propio; los puestos 4 en adelante son los rivales.</summary>
        public const int Allies = 4;
        /// <summary>Los rivales tardan mas en volver: si no, ningun capitulo se puede cerrar.</summary>
        public const float RivalRespawn = 15f;

        private static Line L(string who, string text) => new Line(who, text);
        private static Line[] Say(params Line[] lines) => lines;
        private static UnitType[] U(params UnitType[] types) => types;

        private const UnitType Rifle = UnitType.Rifleman, Nade = UnitType.Grenadier, Kami = UnitType.Kamikaze, Dog = UnitType.Hound, Robot = UnitType.Robot,
            Shield = UnitType.Shielder, Sniper = UnitType.Sniper, Eng = UnitType.Engineer, Drone = UnitType.Drone, Officer = UnitType.Officer,
            Carrier = UnitType.Carrier, Mortar = UnitType.Mortar, Medic = UnitType.Medic, General = UnitType.General;

        private static readonly StoryChapter[] All =
        {
            new StoryChapter { Name = "PRIMER CONTACTO", Map = 30, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "Los FUSILEROS cubren el camino. Destruye su base.", Every = 22f,
                Guards = U(Rifle, Rifle, Rifle), Wave = U(Rifle, Rifle),
                Intro = Say(L("COMANDANTE VEGA", "Hace tres días el Ejército de Hierro cruzó el río. Nadie pudo frenarlo."), L("COMANDANTE VEGA", "Ustedes lo harán. Tomen los puntos, compren tropas y rompan su puesto.")),
                Mid = L("EXPLORADOR", "Sus fusileros mantienen distancia. Acérquense o lleven tanques.") },
            new StoryChapter { Name = "PATRULLA CANINA", Map = 7, Rivals = 2, Goal = StoryGoal.Survive, Hold = 140f, Brief = "Los SABUESOS de guerra saltan sobre los soldados. Defiende tu base.", Every = 15f,
                Guards = U(), Wave = U(Dog, Dog, Dog, Rifle),
                Intro = Say(L("EXPLORADOR", "Comandante... oigo ladridos. Muchos."), L("COMANDANTE VEGA", "Aguanten la base hasta el amanecer. Si un sabueso se agacha, muévanse.")),
                Mid = L("EXPLORADOR", "Saltan desde cinco pasos. ¡Disparen mientras retroceden!") },
            new StoryChapter { Name = "¡GRANADA!", Map = 20, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "Los GRANADEROS marcan el suelo antes de explotar. Sal del círculo.", Every = 20f,
                Guards = U(Nade, Nade, Rifle, Rifle), Wave = U(Nade, Rifle, Rifle),
                Intro = Say(L("COMANDANTE VEGA", "Sus granaderos fortificaron el camino del puente."), L("DRA. IRIS", "Círculo rojo en el suelo: tienes un segundo. Úsalo.")),
                Mid = L("DRA. IRIS", "Ya pueden comprar granaderos y médicos. Háganlo.") },
            new StoryChapter { Name = "MURO DE ESCUDOS", Map = 15, Rivals = 2, Goal = StoryGoal.Capture, Hold = 15f, Brief = "Los ESCUDOS frenan las balas de frente. Flanquéalos y toma los tres puntos.", Every = 28f, Cap = 9,
                Guards = U(Shield, Medic), Wave = U(Shield, Rifle, Rifle),
                Intro = Say(L("COMANDANTE VEGA", "Necesitamos las tres antenas para pedir ayuda."), L("EXPLORADOR", "Marchan detrás de escudos. Disparen por la espalda o lancen algo por encima.")),
                Mid = L("DRA. IRIS", "Sus médicos los mantienen en pie. Primero los médicos.") },
            new StoryChapter { Name = "MECHA CORTA", Map = 41, Rivals = 2, Goal = StoryGoal.Survive, Hold = 170f, Brief = "Los KAMIKAZES explotan y dañan a todos, hasta a los suyos. Dispárales lejos.", Every = 13f,
                Guards = U(), Wave = U(Kami, Kami, Rifle, Kami),
                Intro = Say(L("DRA. IRIS", "Esos corredores llevan cargas. Tienen la mirada vacía."), L("COMANDANTE VEGA", "Derríbenlos en medio de los suyos. Mantengan la línea.")),
                Mid = L("EXPLORADOR", "Un kamikaze caído explota igual. ¡Aprovéchalo!") },
            new StoryChapter { Name = "TE VIGILAN", Map = 48, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "Los FRANCOTIRADORES marcan una línea roja antes de tirar: muévete. Los INGENIEROS dejan minas.", Every = 22f, Towers = 1,
                Guards = U(Sniper, Sniper, Eng, Eng, Rifle), Wave = U(Sniper, Eng, Rifle),
                Intro = Say(L("EXPLORADOR", "Perdí a dos antes de ver al tirador."), L("COMANDANTE VEGA", "Atentos a la línea roja. Y a dónde pisan.")),
                Mid = L("DRA. IRIS", "A las minas se les puede disparar. Abran paso antes de que crucen las tropas.") },
            new StoryChapter { Name = "MARCHA DE HIERRO", Map = 32, Rivals = 1, Goal = StoryGoal.Destroy, Brief = "Los ROBOTS resisten las balas y cargan un láser. Esquiva el rayo.", Every = 42f, Cap = 9,
                Guards = U(Robot, Rifle), Wave = U(Robot, Rifle, Rifle, Rifle),
                Intro = Say(L("DRA. IRIS", "No son soldados. El Ejército de Hierro los fabrica."), L("COMANDANTE VEGA", "Tanques y granadas. El fusil apenas los raspa.")),
                Mid = L("EXPLORADOR", "Brilla antes de disparar. ¡Salgan de la línea!") },
            new StoryChapter { Name = "ENJAMBRE", Map = 17, Rivals = 2, Goal = StoryGoal.Capture, Hold = 25f, Brief = "Los PORTADORES sueltan sabuesos y DRONES. Destruye a los portadores.", Every = 26f, Cap = 18,
                Guards = U(Carrier, Drone, Drone), Wave = U(Carrier, Drone, Rifle),
                Intro = Say(L("EXPLORADOR", "El cielo está lleno. Dan vueltas antes de disparar."), L("COMANDANTE VEGA", "Busquen las colmenas que caminan. Todo lo demás sale de ahí.")),
                Mid = L("DRA. IRIS", "Los drones pasan los muros. No se escondan, disparen.") },
            new StoryChapter { Name = "LA LLUVIA", Map = 51, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "Los MORTEROS tiran de lejos. Los OFICIALES arengan: derríbalos para aturdir al pelotón.", Every = 28f, Cap = 13,
                Guards = U(Mortar, Officer, Rifle), Wave = U(Rifle, Rifle, Nade, Officer),
                Intro = Say(L("COMANDANTE VEGA", "Su artillería protege el campamento del General."), L("DRA. IRIS", "No se queden quietos. Los proyectiles caen donde estaban.")),
                Mid = L("EXPLORADOR", "¡Derriben al oficial y el resto se paraliza!") },
            new StoryChapter { Name = "EL GENERAL DE HIERRO", Map = 49, Rivals = 2, Goal = StoryGoal.Boss, Brief = "Granadas, láser y refuerzos. Lleva todo y derríbalo.", Every = 30f, Cap = 18,
                Guards = U(General, Shield, Medic), Wave = U(Rifle, Dog, Kami),
                Intro = Say(L("EL GENERAL DE HIERRO", "Rompieron mis juguetes. Vengan a romperme a mí."), L("COMANDANTE VEGA", "Esto termina esta noche. Por todos los que perdimos en el río.")),
                Mid = L("DRA. IRIS", "A media vida se acelera. ¡No paren ahora!") },
        };

        /// <summary>level 1..Chapters; 0 es la escaramuza y devuelve null.</summary>
        public static StoryChapter At(int level) => level <= 0 ? null : All[Mathf.Min(level, All.Length) - 1];
    }
}
