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
            new StoryChapter { Name = "FIRST CONTACT", Map = 30, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "RIFLEMEN hold the road. Destroy their base.", Every = 22f,
                Guards = U(Rifle, Rifle, Rifle), Wave = U(Rifle, Rifle),
                Intro = Say(L("COMMANDER VEGA", "Three days ago the Iron Army crossed the river. Nobody has stopped them yet."), L("COMMANDER VEGA", "You will. Take the points, buy troops and break their outpost.")),
                Mid = L("SCOUT", "Their riflemen keep their distance. Get close or bring tanks.") },
            new StoryChapter { Name = "DOG PATROL", Map = 7, Rivals = 2, Goal = StoryGoal.Survive, Hold = 140f, Brief = "War HOUNDS leap at soldiers. Keep your base alive.", Every = 15f,
                Guards = U(), Wave = U(Dog, Dog, Dog, Rifle),
                Intro = Say(L("SCOUT", "Commander... I hear barking. A lot of it."), L("COMMANDER VEGA", "Hold the base until dawn. When a hound crouches, move.")),
                Mid = L("SCOUT", "They jump from five steps away. Keep shooting while you walk back!") },
            new StoryChapter { Name = "FIRE IN THE HOLE", Map = 20, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "GRENADIERS mark the ground before the blast. Step out of the circle.", Every = 20f,
                Guards = U(Nade, Nade, Rifle, Rifle), Wave = U(Nade, Rifle, Rifle),
                Intro = Say(L("COMMANDER VEGA", "Their grenadiers fortified the bridge road."), L("DOC IRIS", "Red circle on the floor means you have one second. Use it.")),
                Mid = L("DOC IRIS", "You can buy grenadiers and medics now. Do it.") },
            new StoryChapter { Name = "SHIELD WALL", Map = 15, Rivals = 2, Goal = StoryGoal.Capture, Hold = 15f, Brief = "SHIELDS stop bullets from the front. Flank them and hold all three points.", Every = 28f, Cap = 9,
                Guards = U(Shield, Medic), Wave = U(Shield, Rifle, Rifle),
                Intro = Say(L("COMMANDER VEGA", "We need all three relays to call for help."), L("SCOUT", "They march behind shields. Shoot them in the back, or lob something over.")),
                Mid = L("DOC IRIS", "Their medics keep them standing. Kill the medics first.") },
            new StoryChapter { Name = "SHORT FUSE", Map = 41, Rivals = 2, Goal = StoryGoal.Survive, Hold = 170f, Brief = "KAMIKAZES explode and hurt everyone, even their own. Shoot them far away.", Every = 13f,
                Guards = U(), Wave = U(Kami, Kami, Rifle, Kami),
                Intro = Say(L("DOC IRIS", "Those runners are wired with charges. Their eyes are empty."), L("COMMANDER VEGA", "Drop them in the middle of their own friends. Hold the line.")),
                Mid = L("SCOUT", "A fallen bomber still blows up. Use it!") },
            new StoryChapter { Name = "EYES ON YOU", Map = 48, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "SNIPERS draw a red line before firing: move. ENGINEERS leave mines.", Every = 22f, Towers = 1,
                Guards = U(Sniper, Sniper, Eng, Eng, Rifle), Wave = U(Sniper, Eng, Rifle),
                Intro = Say(L("SCOUT", "Lost two of mine before we saw the shooter."), L("COMMANDER VEGA", "Watch for the red line. And watch your feet.")),
                Mid = L("DOC IRIS", "Mines can be shot. Clear a path before the troops cross.") },
            new StoryChapter { Name = "IRON MARCH", Map = 32, Rivals = 2, Goal = StoryGoal.Destroy, Brief = "ROBOTS shrug off bullets and charge a laser. Sidestep the beam.", Every = 32f, Cap = 12,
                Guards = U(Robot, Rifle), Wave = U(Robot, Rifle, Rifle, Rifle),
                Intro = Say(L("DOC IRIS", "These are not soldiers. The Iron Army is building them."), L("COMMANDER VEGA", "Tanks and grenades. Your rifle only scratches them.")),
                Mid = L("SCOUT", "It glows before it fires. Get off that line!") },
            new StoryChapter { Name = "SWARM", Map = 17, Rivals = 2, Goal = StoryGoal.Capture, Hold = 25f, Brief = "CARRIERS release hounds and DRONES. Destroy the carriers.", Every = 26f, Cap = 18,
                Guards = U(Carrier, Drone, Drone), Wave = U(Carrier, Drone, Rifle),
                Intro = Say(L("SCOUT", "Sky is full of them. They circle before they shoot."), L("COMMANDER VEGA", "Find the walking hives. Everything else comes out of them.")),
                Mid = L("DOC IRIS", "Drones fly over walls. Do not hide, shoot.") },
            new StoryChapter { Name = "THE RAIN", Map = 51, Rivals = 3, Goal = StoryGoal.Destroy, Brief = "MORTARS shell from far. OFFICERS rally troops: kill them to stun the squad.", Every = 28f, Cap = 13,
                Guards = U(Mortar, Officer, Rifle), Wave = U(Rifle, Rifle, Nade, Officer),
                Intro = Say(L("COMMANDER VEGA", "Their artillery guards the General's camp."), L("DOC IRIS", "Keep moving. The shells land where you were standing.")),
                Mid = L("SCOUT", "Drop the officer and the rest freeze!") },
            new StoryChapter { Name = "THE IRON GENERAL", Map = 49, Rivals = 3, Goal = StoryGoal.Boss, Brief = "Grenades, laser and reinforcements. Bring everything and take him down.", Every = 30f, Cap = 18,
                Guards = U(General, Shield, Medic), Wave = U(Rifle, Dog, Kami),
                Intro = Say(L("THE IRON GENERAL", "You broke my toys. Come and break me."), L("COMMANDER VEGA", "This ends tonight. For everyone we lost at the river.")),
                Mid = L("DOC IRIS", "Below half he gets faster. Do not stop now!") },
        };

        /// <summary>level 1..Chapters; 0 es la escaramuza y devuelve null.</summary>
        public static StoryChapter At(int level) => level <= 0 ? null : All[Mathf.Min(level, All.Length) - 1];
    }
}
