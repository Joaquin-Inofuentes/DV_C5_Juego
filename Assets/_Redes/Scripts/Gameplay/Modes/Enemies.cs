using UnityEngine;

namespace Redes.Modes
{
    /// <summary>Que hace ademas de caminar y pegar.</summary>
    public enum Trait
    {
        Melee, Pounce, Tongue, Ride, Charge, Spit, Bloat, Bomber, Burn, Tank, Sleeper, Screamer,
        Healer, Rally, Armored, Splitter, Blink, Stalker, Slam, Brood, Web, Swallow, Nest, Lasso, Bite, Ink, Shock
    }

    /// <summary>Forma del cuerpo y lo que lleva encima, para reconocerlo de un vistazo.</summary>
    public enum Body { Biped, Crawler, Fat, Tall, Hulk, Beast }
    public enum Gear { None, Horns, Spikes, Helmet, Sacks, Hood, Shield, Tail, LongArm, Bell, Crown, Lantern, Blades, Wings }

    public readonly struct Enemy
    {
        public readonly string Name;
        public readonly int Health, Damage, Tier;
        public readonly float Radius, Speed, Size;
        public readonly Trait Trait;
        public readonly Body Body;
        public readonly Gear Gear;
        public readonly Color Skin;
        public readonly bool Boss;

        public Enemy(string name, Trait trait, int health, float speed, int damage, float radius, float size, int tier,
            Body body, Gear gear, int r, int g, int b, bool boss = false)
        {
            Name = name; Trait = trait; Health = health; Speed = speed; Damage = damage; Radius = radius; Size = size; Tier = tier;
            Body = body; Gear = gear; Skin = new Color(r / 255f, g / 255f, b / 255f); Boss = boss;
        }

        /// <summary>Los que agarran a un soldado y lo dejan fuera de combate hasta que lo sueltan.</summary>
        public bool Grabs => Trait == Trait.Pounce || Trait == Trait.Tongue || Trait == Trait.Ride || Trait == Trait.Swallow || Trait == Trait.Lasso || Trait == Trait.Bite;
    }

    /// <summary>
    /// El bestiario. El numero de cada uno es lo que viaja por la red (0 = hueco libre).
    /// Los cinco primeros son los de siempre; Tier es desde que oleada o acto puede aparecer.
    /// </summary>
    public static class Enemies
    {
        public const int Walker = 1, Runner = 2, Brute = 3, Zero = 4, Nest = 5, Crawler = 6, Matriarch = 36, Warden = 37, AshKing = 38, Divided = 28, Hydra = 48;
        /// <summary>El primero de los cuatro errantes de otra forma.</summary>
        public const int Common = 49;
        public const int Blinder = 57, Freezer = 58;

        /// <summary>Distancia al cuadrado desde la que se ve a una SOMBRA.</summary>
        public const float StalkerSightSqr = 42f;

        public static readonly Enemy[] All =
        {
            default,
            new Enemy("ERRANTE", Trait.Melee, 50, 2.3f, 4, 0.6f, 1f, 1, Body.Biped, Gear.None, 107, 158, 87),
            new Enemy("CORREDOR", Trait.Melee, 32, 4.1f, 4, 0.55f, 0.85f, 2, Body.Biped, Gear.None, 184, 168, 76),
            new Enemy("BRUTO", Trait.Melee, 220, 1.8f, 10, 0.9f, 1.45f, 3, Body.Hulk, Gear.None, 133, 87, 153),
            new Enemy("PACIENTE CERO", Trait.Melee, 1400, 2.1f, 14, 1.5f, 2.3f, 99, Body.Hulk, Gear.Horns, 153, 41, 36, true),
            new Enemy("NIDO", Trait.Nest, 200, 0f, 0, 1.3f, 1.5f, 99, Body.Fat, Gear.None, 191, 51, 115),
            new Enemy("REPTADOR", Trait.Melee, 20, 3.4f, 3, 0.45f, 0.7f, 1, Body.Crawler, Gear.None, 150, 130, 110),
            new Enemy("SALTADOR", Trait.Pounce, 90, 3.2f, 6, 0.6f, 0.95f, 2, Body.Crawler, Gear.Hood, 70, 80, 110),
            new Enemy("SALTADOR NOCTURNO", Trait.Pounce, 120, 4f, 7, 0.6f, 1f, 6, Body.Crawler, Gear.Spikes, 40, 40, 70),
            new Enemy("LENGUÓN", Trait.Tongue, 110, 1.9f, 5, 0.65f, 1.15f, 3, Body.Tall, Gear.Tail, 110, 140, 130),
            new Enemy("GARFIO", Trait.Tongue, 170, 2.1f, 6, 0.7f, 1.2f, 7, Body.Tall, Gear.LongArm, 90, 100, 105),
            new Enemy("JINETE", Trait.Ride, 100, 4.4f, 5, 0.5f, 0.75f, 4, Body.Crawler, Gear.LongArm, 196, 120, 80),
            new Enemy("ARIETE", Trait.Charge, 240, 2.2f, 22, 0.9f, 1.35f, 4, Body.Hulk, Gear.LongArm, 160, 110, 90),
            new Enemy("TOPADORA", Trait.Charge, 380, 2f, 30, 1.1f, 1.65f, 8, Body.Hulk, Gear.Helmet, 180, 140, 50),
            new Enemy("ESCUPEÁCIDO", Trait.Spit, 90, 2.4f, 4, 0.6f, 1.1f, 2, Body.Tall, Gear.Sacks, 130, 200, 60),
            new Enemy("CORROSIVO", Trait.Spit, 160, 2.2f, 5, 0.75f, 1.25f, 8, Body.Fat, Gear.Spikes, 90, 180, 40),
            new Enemy("HINCHADO", Trait.Bloat, 70, 1.6f, 3, 0.95f, 1.3f, 2, Body.Fat, Gear.Sacks, 150, 170, 80),
            new Enemy("PÚSTULA", Trait.Bloat, 45, 3f, 3, 0.65f, 0.95f, 5, Body.Fat, Gear.None, 210, 190, 90),
            new Enemy("BOMBA VIVA", Trait.Bomber, 60, 3.3f, 0, 0.6f, 1f, 3, Body.Biped, Gear.Sacks, 220, 80, 50),
            new Enemy("PIRÓMANO", Trait.Burn, 80, 3f, 5, 0.6f, 1f, 5, Body.Biped, Gear.Lantern, 230, 130, 40),
            new Enemy("COLOSO", Trait.Tank, 900, 2.3f, 24, 1.4f, 2.1f, 5, Body.Hulk, Gear.Spikes, 120, 90, 80),
            new Enemy("LLORONA", Trait.Sleeper, 260, 5f, 35, 0.6f, 1.05f, 4, Body.Tall, Gear.Hood, 200, 200, 215),
            new Enemy("CHILLÓN", Trait.Screamer, 60, 2.6f, 3, 0.55f, 1.1f, 3, Body.Tall, Gear.Horns, 230, 120, 170),
            new Enemy("CAMPANERO", Trait.Screamer, 130, 2.2f, 4, 0.7f, 1.2f, 7, Body.Biped, Gear.Bell, 170, 150, 90),
            new Enemy("COSEDOR", Trait.Healer, 120, 2f, 4, 0.65f, 1.05f, 5, Body.Biped, Gear.Lantern, 80, 190, 170),
            new Enemy("TAMBORERO", Trait.Rally, 140, 2.1f, 5, 0.75f, 1.2f, 6, Body.Fat, Gear.Crown, 190, 90, 200),
            new Enemy("ANTIDISTURBIOS", Trait.Armored, 180, 2.2f, 8, 0.7f, 1.15f, 4, Body.Biped, Gear.Shield, 60, 90, 130),
            new Enemy("SOLDADOR", Trait.Armored, 320, 1.9f, 12, 0.85f, 1.4f, 7, Body.Hulk, Gear.Shield, 100, 105, 115),
            new Enemy("DIVIDIDO", Trait.Splitter, 100, 2.4f, 5, 0.75f, 1.2f, 2, Body.Fat, Gear.Horns, 100, 170, 160),
            new Enemy("PARPADEO", Trait.Blink, 90, 2.6f, 9, 0.6f, 1f, 6, Body.Biped, Gear.Crown, 90, 120, 230),
            new Enemy("SOMBRA", Trait.Stalker, 70, 3.8f, 10, 0.55f, 1f, 5, Body.Biped, Gear.Hood, 45, 45, 55),
            new Enemy("CABEZA DE MARTILLO", Trait.Slam, 340, 1.9f, 18, 1f, 1.55f, 6, Body.Hulk, Gear.Helmet, 140, 120, 130),
            new Enemy("MADRE CRÍA", Trait.Brood, 260, 1.4f, 6, 1.1f, 1.5f, 6, Body.Fat, Gear.Crown, 160, 80, 120),
            new Enemy("TEJEDORA", Trait.Web, 100, 2.3f, 4, 0.6f, 1.05f, 5, Body.Crawler, Gear.Sacks, 225, 225, 235),
            new Enemy("FAUCES", Trait.Swallow, 280, 2f, 5, 0.95f, 1.5f, 7, Body.Fat, Gear.Horns, 110, 50, 70),
            new Enemy("PERRO", Trait.Bite, 45, 5f, 6, 0.55f, 0.9f, 2, Body.Beast, Gear.Tail, 120, 90, 70),
            new Enemy("LA MATRIARCA", Trait.Brood, 1700, 1.6f, 14, 1.6f, 2.4f, 99, Body.Fat, Gear.Crown, 170, 40, 110, true),
            new Enemy("EL CARCELERO", Trait.Slam, 2000, 2f, 20, 1.5f, 2.3f, 99, Body.Hulk, Gear.Shield, 70, 80, 100, true),
            new Enemy("EL REY CENIZA", Trait.Tank, 2400, 2.3f, 26, 1.6f, 2.5f, 99, Body.Hulk, Gear.Crown, 220, 90, 30, true),
            new Enemy("DIABLILLO", Trait.Melee, 18, 5.2f, 3, 0.4f, 0.55f, 2, Body.Biped, Gear.Wings, 235, 60, 60),
            new Enemy("GUADAÑA", Trait.Charge, 150, 2.8f, 18, 0.65f, 1.1f, 3, Body.Tall, Gear.Blades, 200, 205, 190),
            new Enemy("ARAÑA DE HIELO", Trait.Web, 80, 3.3f, 4, 0.6f, 0.95f, 3, Body.Crawler, Gear.Spikes, 150, 215, 255),
            new Enemy("PERRO TÓXICO", Trait.Bomber, 55, 4.3f, 0, 0.55f, 0.95f, 4, Body.Beast, Gear.Sacks, 120, 230, 60),
            new Enemy("GÁRGOLA", Trait.Pounce, 130, 3.6f, 6, 0.65f, 1.05f, 5, Body.Biped, Gear.Wings, 110, 100, 130),
            new Enemy("BRUTO DE PIRA", Trait.Burn, 300, 2.1f, 12, 0.95f, 1.5f, 6, Body.Hulk, Gear.Horns, 255, 90, 20),
            new Enemy("FANTASMA", Trait.Blink, 100, 3f, 10, 0.6f, 1.15f, 7, Body.Tall, Gear.Hood, 90, 240, 230),
            new Enemy("TITÁN DE CUCHILLAS", Trait.Armored, 520, 2.1f, 20, 1.05f, 1.7f, 8, Body.Hulk, Gear.Blades, 70, 70, 85),
            new Enemy("LAZADOR", Trait.Lasso, 120, 2.4f, 5, 0.65f, 1.15f, 2, Body.Tall, Gear.LongArm, 190, 130, 60),
            new Enemy("HIDRA", Trait.Splitter, 200, 2f, 7, 0.95f, 1.55f, 3, Body.Fat, Gear.Spikes, 40, 190, 150),
            new Enemy("PAYASO", Trait.Melee, 45, 2.7f, 4, 0.55f, 0.95f, 1, Body.Biped, Gear.Crown, 240, 110, 160),
            new Enemy("ZANCUDO", Trait.Melee, 40, 3.2f, 4, 0.55f, 1.2f, 1, Body.Tall, Gear.LongArm, 165, 190, 120),
            new Enemy("GORDINFLÓN", Trait.Melee, 85, 1.7f, 6, 0.85f, 1.15f, 1, Body.Fat, Gear.None, 150, 120, 175),
            new Enemy("OBRERO", Trait.Melee, 70, 2.1f, 5, 0.6f, 1.05f, 1, Body.Biped, Gear.Helmet, 230, 175, 60),
            new Enemy("SAPO ESCUPIDOR", Trait.Spit, 70, 2.1f, 4, 0.7f, 0.95f, 1, Body.Crawler, Gear.Sacks, 90, 215, 110),
            new Enemy("ATRAPADOR", Trait.Lasso, 90, 2.6f, 5, 0.6f, 1f, 1, Body.Biped, Gear.Tail, 70, 150, 190),
            new Enemy("LENGUA LARGA", Trait.Tongue, 80, 2.2f, 5, 0.6f, 0.9f, 1, Body.Crawler, Gear.Tail, 225, 100, 120),
            new Enemy("SIERRA", Trait.Charge, 130, 2.7f, 18, 0.65f, 1.15f, 2, Body.Biped, Gear.Blades, 200, 90, 60),
            // Arrojan liquido: uno encandila 3 s y el otro paraliza 2 s.
            new Enemy("CEGADOR", Trait.Ink, 80, 2.4f, 3, 0.65f, 1.15f, 1, Body.Fat, Gear.Sacks, 120, 40, 170),
            new Enemy("PARALIZADOR", Trait.Shock, 80, 2.3f, 3, 0.65f, 1.15f, 1, Body.Tall, Gear.Lantern, 40, 220, 255)
        };

        public static int Count => All.Length;
    }
}
