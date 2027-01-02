using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>Banderas y limusina. Todo lo decide el host; los demas solo dibujan el estado del arbitro.</summary>
    public static class Objectives
    {
        public const int LimoMaxHealth = 1800;
        private const float LimoSpeed = 1.15f, EscortReach = 7f, BlockReach = 4f;
        private const float TouchReach = 1.8f, CaptureReach = 2.6f, ReturnSeconds = 12f;

        /// <summary>Camino de la limusina sobre el mapa de campo (x, z relativos al centro).</summary>
        public static readonly Vector2[] Path =
        {
            new Vector2(-18f, -9f), new Vector2(-8f, -9f), new Vector2(-8f, 7f), new Vector2(8f, 7f), new Vector2(8f, -7f), new Vector2(18f, -7f)
        };

        private static readonly float[] Dropped_ = new float[2];
        private static readonly Vector3[] Bases = new Vector3[2];

        public static float PathLength
        {
            get
            {
                float total = 0f;
                for (int i = 0; i + 1 < Path.Length; i++) total += Vector2.Distance(Path[i], Path[i + 1]);
                return total;
            }
        }

        public static Vector3 OnPath(float travel, out Vector3 forward)
        {
            Vector3 center = MapDefs.Center(MapId.Fields);
            for (int i = 0; i + 1 < Path.Length; i++)
            {
                float length = Vector2.Distance(Path[i], Path[i + 1]);
                if (travel <= length || i + 2 == Path.Length)
                {
                    Vector2 at = Vector2.Lerp(Path[i], Path[i + 1], travel / length), way = (Path[i + 1] - Path[i]).normalized;
                    forward = new Vector3(way.x, 0f, way.y);
                    return center + new Vector3(at.x, 0f, at.y);
                }
                travel -= length;
            }
            forward = Vector3.right;
            return center;
        }

        /// <summary>Los que escoltan aparecen detras de la limusina; los que atacan, mas adelante en el camino.</summary>
        public static Vector3[] EscortSpawns(PlayerTeam team)
        {
            var match = MatchNetworkController.Instance;
            float travel = match != null && match.Object != null && match.Object.IsValid ? match.LimoTravel : 0f;
            float along = team == PlayerTeam.Blue ? Mathf.Max(0f, travel - 4f) : Mathf.Min(PathLength, travel + 26f);
            Vector3 at = OnPath(along, out Vector3 way), side = Vector3.Cross(Vector3.up, way);
            at.y = 0.1f;
            return new[] { at + side * 3f, at - side * 3f, at + side * 3f - way * 3f, at - side * 3f - way * 3f };
        }

        public static Vector3 Base(int flag) => Bases[flag];

        /// <summary>Las dos bases salen del mapa: la vista las calcula igual en cualquier aparato.</summary>
        public static void FindBases(Vector3[] bases)
        {
            var spawner = Object.FindAnyObjectByType<PlayerSpawner>();
            Vector3[] points = spawner != null ? spawner.Points() : MapDefs.SpawnPoints(MapDefs.Active);
            Vector3 left = points[0], right = points[0];
            foreach (Vector3 p in points)
            {
                if (p.x < left.x) left = p;
                if (p.x > right.x) right = p;
            }
            bases[0] = left;
            bases[1] = right;
        }

        public static void Start(MatchNetworkController match)
        {
            if (MatchSetup.Active == Mode.Flags)
            {
                FindBases(Bases);
                for (int i = 0; i < 2; i++)
                {
                    match.FlagSpots.Set(i, Bases[i]);
                    match.FlagCarriers.Set(i, 0);
                }
            }
            match.LimoTravel = 0f;
            match.LimoHealth = LimoMaxHealth;
        }

        public static void HostTick(MatchNetworkController match)
        {
            if (MatchSetup.Active == Mode.Flags) Flags(match);
            else if (MatchSetup.Active == Mode.Escort) Escort(match);
        }

        /// <summary>Quien cae con la bandera la deja en el piso.</summary>
        public static void Dropped(MatchNetworkController match, NetworkPlayer soldier)
        {
            if (MatchSetup.Active != Mode.Flags) return;
            for (int i = 0; i < 2; i++)
                if (match.FlagCarriers[i] == soldier.Seat + 1)
                {
                    match.FlagCarriers.Set(i, 0);
                    match.FlagSpots.Set(i, soldier.transform.position);
                    Dropped_[i] = match.Elapsed;
                }
        }

        public static bool AtHome(MatchNetworkController match, int flag) => match.FlagCarriers[flag] == 0 && (match.FlagSpots[flag] - Bases[flag]).sqrMagnitude < 0.5f;

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static void Flags(MatchNetworkController match)
        {
            var all = PlayerRegistry.All;
            for (int f = 0; f < 2; f++)
            {
                PlayerTeam owner = f == 0 ? PlayerTeam.Blue : PlayerTeam.Red;
                int carrier = match.FlagCarriers[f];
                if (carrier > 0)
                {
                    NetworkPlayer soldier = PlayerRegistry.BySeat(carrier - 1);
                    if (soldier == null || !soldier.Health.IsAlive)
                    {
                        match.FlagCarriers.Set(f, 0);
                        Dropped_[f] = match.Elapsed;
                        continue;
                    }
                    match.FlagSpots.Set(f, soldier.transform.position);
                    // Se anota al llevarla a la base propia, y solo si la propia esta en casa.
                    if (Flat(soldier.transform.position, Bases[1 - f]) < CaptureReach && AtHome(match, 1 - f))
                    {
                        match.FlagCarriers.Set(f, 0);
                        match.FlagSpots.Set(f, Bases[f]);
                        if (f == 0) match.ScoreRed++;
                        else match.ScoreBlue++;
                        if (match.ScoreBlue >= MatchSetup.ScoreToWin) match.Outcome.Finish(PlayerTeam.Blue, -1, false);
                        else if (match.ScoreRed >= MatchSetup.ScoreToWin) match.Outcome.Finish(PlayerTeam.Red, -1, false);
                    }
                    continue;
                }

                if (!AtHome(match, f) && match.Elapsed - Dropped_[f] > ReturnSeconds) match.FlagSpots.Set(f, Bases[f]);
                for (int i = 0; i < all.Count; i++)
                {
                    NetworkPlayer p = all[i];
                    if (p == null || !p.Health.IsAlive || Flat(p.transform.position, match.FlagSpots[f]) > TouchReach) continue;
                    if (p.Team != owner) match.FlagCarriers.Set(f, p.Seat + 1);
                    else if (!AtHome(match, f)) match.FlagSpots.Set(f, Bases[f]);
                    else continue;
                    break;
                }
            }
        }

        private static void Escort(MatchNetworkController match)
        {
            Vector3 limo = OnPath(match.LimoTravel, out _);
            bool escorted = false, blocked = false;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || !p.Health.IsAlive) continue;
                float d = Flat(p.transform.position, limo);
                escorted |= p.Team == PlayerTeam.Blue && d < EscortReach;
                blocked |= p.Team == PlayerTeam.Red && d < BlockReach;
            }
            if (escorted && !blocked) match.LimoTravel += LimoSpeed * match.Runner.DeltaTime;
            if (match.LimoTravel >= PathLength) match.Outcome.Finish(PlayerTeam.Blue, -1, false);
        }

        public static void DamageLimo(int amount, int attackerSeat)
        {
            var match = MatchNetworkController.Instance;
            if (match == null || !match.Object.HasStateAuthority || match.Phase != MatchPhase.Playing) return;
            if (attackerSeat >= 0 && MatchSetup.TeamOf(attackerSeat) != PlayerTeam.Red) return;
            match.LimoHealth = Mathf.Max(0, match.LimoHealth - amount);
            if (match.LimoHealth == 0) match.Outcome.Finish(PlayerTeam.Red, -1, false);
        }
    }

    public class LimoTarget : MonoBehaviour, IDamageable
    {
        /// <summary>La caja de impacto de la limusina, sobre el modelo que dibuja la vista.</summary>
        public static void Attach(GameObject body)
        {
            body.AddComponent<Rigidbody>().isKinematic = true;
            var box = body.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.3f, 0f);
            box.size = new Vector3(2.3f, 2.4f, 5.7f);
            body.layer = 6;
            body.AddComponent<LimoTarget>();
        }

        public bool IsAlive => true;
        public void TakeDamage(int amount, int attackerSeat) => Objectives.DamageLimo(amount, attackerSeat);
    }
}
