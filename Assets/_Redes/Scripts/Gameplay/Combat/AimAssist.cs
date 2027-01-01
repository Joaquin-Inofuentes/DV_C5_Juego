using Redes.Core;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Combat
{
    /// <summary>
    /// A que enemigo va el disparo: el que esta a la vista y mas centrado dentro del cono. Con pantalla tactil el
    /// cono es mas ancho, porque con el pulgar se apunta peor. Lo usan el disparo (host) y la mira (vista).
    /// </summary>
    public static class AimAssist
    {
        public const float Cone = 30f, TouchCone = 70f, Range = 20f, TouchRange = 24f;   // grados en total
        private static readonly Collider[] Found = new Collider[512];
        private static readonly RaycastHit[] Path = new RaycastHit[32];

        public static bool Find(PhysicsScene physics, NetworkPlayer self, Vector3 from, Vector3 forward, bool touch, out Vector3 way)
        {
            forward.y = 0f;
            float half = (touch ? TouchCone : Cone) / 2f, best = float.MaxValue;
            way = default;
            int count = physics.OverlapSphere(from, touch ? TouchRange : Range, Found, -1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsEnemy(self, Found[i])) continue;
                Vector3 to = Found[i].bounds.center - from;
                to.y = 0f;
                float angle = Vector3.Angle(forward, to);
                // Entre dos igual de centrados gana el mas cercano.
                float score = angle + to.magnitude * (touch ? 0.6f : 0f);
                if (angle > half || score >= best || to.sqrMagnitude < 0.5f || Blocked(physics, from, to)) continue;
                best = score;
                way = to;
            }
            return best < float.MaxValue;
        }

        private static bool IsEnemy(NetworkPlayer self, Collider hit)
        {
            var target = hit.GetComponentInParent<IDamageable>();
            if (target == null || !target.IsAlive) return false;
            var soldier = target as PlayerHealth;
            if (soldier != null)
            {
                var other = soldier.GetComponent<NetworkPlayer>();
                return other != null && other != self && !NetworkPlayer.Allied(self, other);
            }
            var unit = target as Modes.UnitTarget;
            if (unit != null) return unit.Team != MatchSetup.TeamOf(self.Seat);
            return target is Modes.ZombieTarget;   // barriles y cajas no atraen la punteria
        }

        private static bool Blocked(PhysicsScene physics, Vector3 from, Vector3 to)
        {
            int count = physics.Raycast(from, to.normalized, Path, to.magnitude, -1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = Path[i].collider;
                if (hit.gameObject.layer == Projectile.OBSTACLE_LAYER || hit.CompareTag("Obstacle") || hit.GetComponentInParent<DestructibleProp>() != null) return true;
            }
            return false;
        }
    }
}
