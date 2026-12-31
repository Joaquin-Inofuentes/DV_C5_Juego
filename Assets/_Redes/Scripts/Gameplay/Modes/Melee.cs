using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    public readonly struct MeleeWeapon
    {
        public readonly string Name;
        public readonly int Damage, Price;
        public readonly float Range, Arc, Cooldown, Knock;
        public readonly Color Color;

        public MeleeWeapon(string name, int damage, float range, float arc, float cooldown, float knock, int price, Color color)
        {
            Name = name; Damage = damage; Range = range; Arc = arc; Cooldown = cooldown; Knock = knock; Price = price; Color = color;
        }
    }

    /// <summary>
    /// Armas cuerpo a cuerpo, en todos los modos. El golpe pega en un arco hacia donde se mira, empuja y libera
    /// al companero agarrado. Se mejora en la tienda del refugio.
    /// </summary>
    public static class MeleeWeapons
    {
        public const int Start = 1;

        public static readonly MeleeWeapon[] All =
        {
            new MeleeWeapon("EMPUJE", 10, 2.8f, 120f, 0.5f, 2.2f, 0, new Color(0.8f, 0.85f, 0.9f)),
            new MeleeWeapon("CUCHILLO", 45, 2.5f, 90f, 0.25f, 0.6f, 0, new Color(0.75f, 0.95f, 1f)),
            new MeleeWeapon("BATE", 60, 3f, 130f, 0.45f, 3f, 40, new Color(0.95f, 0.7f, 0.35f)),
            new MeleeWeapon("MACHETE", 95, 3.1f, 110f, 0.4f, 1.2f, 70, new Color(0.6f, 1f, 0.6f)),
            new MeleeWeapon("KATANA", 130, 3.7f, 160f, 0.45f, 1.6f, 110, new Color(1f, 0.45f, 0.8f)),
            new MeleeWeapon("HACHA", 200, 3.5f, 150f, 0.5f, 2.8f, 160, new Color(1f, 0.35f, 0.2f))
        };

        public static MeleeWeapon Of(NetworkPlayer p) => All[Mathf.Clamp(p.Melee, 0, All.Length - 1)];

        public static bool Within(Vector3 from, Vector3 forward, Vector3 target, MeleeWeapon w, float radius)
        {
            Vector3 to = target - from;
            to.y = 0f;
            float distance = to.magnitude;
            return distance <= w.Range + radius && (distance < 1.2f || Vector3.Angle(forward, to) <= w.Arc / 2f);
        }

        private static readonly Collider[] Found = new Collider[64];
        private static readonly System.Collections.Generic.List<object> Done = new System.Collections.Generic.List<object>();

        /// <summary>Tambien caen a golpes las tropas y bases rivales y los objetos de la ciudad.</summary>
        private static void Smash(NetworkPlayer p, MeleeWeapon w)
        {
            int count = p.Runner.GetPhysicsScene().OverlapSphere(p.transform.position + Vector3.up, w.Range, Found, -1, QueryTriggerInteraction.Ignore);
            Done.Clear();
            for (int i = 0; i < count; i++)
            {
                Vector3 near = Found[i].bounds.ClosestPoint(p.transform.position + Vector3.up);
                if (!Within(p.transform.position, p.transform.forward, near, w, 0.3f)) continue;
                var unit = Found[i].GetComponentInParent<UnitTarget>();
                if (unit != null)
                {
                    if (unit.Team != p.Team && unit.IsAlive && !Done.Contains(unit)) { Done.Add(unit); unit.TakeDamage(w.Damage, p.Seat); }
                    continue;
                }
                var prop = Found[i].GetComponentInParent<Combat.DestructibleProp>();
                if (prop != null && prop.IsIntact && !Done.Contains(prop)) { Done.Add(prop); prop.ApplyDamage(w.Damage * 3); }
            }
        }

        /// <summary>Host: el golpe completo (horda y soldados rivales).</summary>
        public static void Swing(NetworkPlayer p, Zombies horde)
        {
            MeleeWeapon w = Of(p);
            Vector3 forward = p.transform.forward;
            p.MeleeCount++;
            horde?.Strike(p, w);
            Maps.MapDirector.Instance?.Melee(p, w);
            Smash(p, w);
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer other = all[i];
                if (other == null || other == p || !other.Health.IsAlive || NetworkPlayer.Allied(p, other)) continue;
                if (!Within(p.transform.position, forward, other.transform.position, w, 0.6f)) continue;
                other.Health.TakeDamage(Mathf.Max(5, other.Infected > 0 ? w.Damage : w.Damage / 3), p.Seat);
                if (other.Infected > 0) Versus.Interrupt(other);
            }
        }
    }
}
