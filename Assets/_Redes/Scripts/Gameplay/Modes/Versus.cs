using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>
    /// Versus: un bando sobrevive y el otro juega con los infectados especiales. El infectado dispara su habilidad,
    /// arana solo cuando tiene a alguien encima y al morir vuelve como otro. En cada revancha se cambian los bandos.
    /// </summary>
    public static class Versus
    {
        /* Medido con partidas de solo IA: los sobrevivientes ganan 5 de 12. */
        public const float Respawn = 14f, Hurt = 0.52f;
        public const int Bonus = 100;
        /// <summary>Cuantos sobreviven y cuantos son infectados (con numero impar cambia al invertir los bandos).</summary>
        public static int Living => (MatchSetup.Size + 1 - MatchSetup.Sides) / 2;
        public static int Monsters => MatchSetup.Size - Living;
        public static int Commons => 1 + MatchSetup.Size / 2;
        private static readonly int[] Cycle = { 7, 14, 12, 9, 16, 20 };   // LEAPER, SPITTER, RAM, LASHER, BLOATER, COLOSSUS

        private static readonly float[] _nextClaw = new float[MatchSetup.MaxSoldiers], _heldFor = new float[MatchSetup.MaxSoldiers];
        private static readonly int[] _turn = new int[MatchSetup.MaxSoldiers], _healthAtGrab = new int[MatchSetup.MaxSoldiers];
        private static readonly NetworkPlayer[] _victim = new NetworkPlayer[MatchSetup.MaxSoldiers];

        public static int Health(int kind) => kind == 7 ? 150 : kind == 14 ? 130 : kind == 12 ? 300 : kind == 9 ? 170 : kind == 16 ? 90 : 700;
        public static float Speed(int kind) => kind == 7 ? 1.15f : kind == 16 ? 0.9f : kind == 20 ? 0.9f : 1f;
        private static float Cooldown(int kind) => kind == 7 ? 4f : kind == 14 ? 5f : kind == 12 ? 6f : kind == 9 ? 7f : kind == 16 ? 2f : 4f;
        public static string Ability(int kind) => kind == 7 ? "SALTO" : kind == 14 ? "ESCUPIR" : kind == 12 ? "EMBESTIR" : kind == 9 ? "LÁTIGO" : kind == 16 ? "REVENTAR" : "ROCA";

        public static void Reset()
        {
            for (int i = 0; i < MatchSetup.MaxSoldiers; i++) { _victim[i] = null; _turn[i] = i; _nextClaw[i] = 0f; }
        }

        /// <summary>Host: convierte al soldado en el siguiente infectado de la rueda.</summary>
        public static void Become(NetworkPlayer p)
        {
            Release(p);
            int turn = _turn[p.Seat]++;
            p.Infected = Cycle[turn % 5 == 4 && turn % 10 != 4 ? 5 : turn % 5];
            p.AbilityTimer = Fusion.TickTimer.CreateFromSeconds(p.Runner, 1.5f);
            p.Health.Revive();
        }

        private static int Blow(int damage) => Mathf.Max(1, Mathf.RoundToInt(damage * Hurt));

        private static bool Survivors(NetworkPlayer p) => p != null && p.IsSpawned && p.Infected == 0 && p.Health.IsAlive;

        private static NetworkPlayer Nearest(Vector3 from, Vector3 forward, float range, float cone)
        {
            NetworkPlayer best = null;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (!Survivors(all[i])) continue;
                Vector3 to = all[i].transform.position - from;
                to.y = 0f;
                if (to.magnitude > range || (cone < 360f && to.magnitude > 1.5f && Vector3.Angle(forward, to) > cone / 2f)) continue;
                range = to.magnitude;
                best = all[i];
            }
            return best;
        }

        private static void Grab(NetworkPlayer p, NetworkPlayer victim)
        {
            if (victim.HeldBy != 0) return;
            victim.HeldBy = -(p.Seat + 1);
            victim.Pull = Vector3.zero;
            _victim[p.Seat] = victim;
            _heldFor[p.Seat] = 0f;
            _healthAtGrab[p.Seat] = p.Health.CurrentHealth;
        }

        public static void Release(NetworkPlayer p)
        {
            NetworkPlayer victim = _victim[p.Seat];
            _victim[p.Seat] = null;
            if (victim != null && victim.IsSpawned && victim.HeldBy == -(p.Seat + 1)) { victim.HeldBy = 0; victim.Pull = Vector3.zero; }
        }

        /// <summary>Un golpe cuerpo a cuerpo le corta el agarre y la embestida.</summary>
        public static void Interrupt(NetworkPlayer infected)
        {
            Release(infected);
            infected.DashTimer = default;
        }

        /// <summary>Host: el infectado aprieta su gatillo.</summary>
        public static void Use(NetworkPlayer p, Zombies horde, Vector3 aim)
        {
            if (!p.AbilityTimer.ExpiredOrNotRunning(p.Runner) || !p.Health.IsAlive || _victim[p.Seat] != null || horde == null) return;
            int kind = p.Infected;
            p.AbilityTimer = Fusion.TickTimer.CreateFromSeconds(p.Runner, Cooldown(kind));
            Vector3 from = p.transform.position, way = aim - from;
            way.y = 0f;
            way = way.sqrMagnitude > 0.01f ? way.normalized : p.transform.forward;
            Vector3 point = from + way * Mathf.Min(10f, Mathf.Max(4f, Vector3.Distance(from, aim)));
            NetworkPlayer near = Nearest(from, way, 11f, 50f);
            if (near != null) point = near.transform.position;
            point.y = 0f;
            switch (kind)
            {
                case 7: p.Dash = way * 14f; p.DashTimer = Fusion.TickTimer.CreateFromSeconds(p.Runner, 0.55f); break;
                case 12: p.Dash = way * 13f; p.DashTimer = Fusion.TickTimer.CreateFromSeconds(p.Runner, 0.9f); break;
                case 14: horde.Floor.AddPool(PoolKind.Acid, point, 5f); break;
                case 20: horde.Floor.AddPool(PoolKind.Warning, point, 1f, -1, 30); break;
                case 9: if (near != null) Grab(p, near); else p.AbilityTimer = Fusion.TickTimer.CreateFromSeconds(p.Runner, 1f); break;
                case 16:
                    var all = PlayerRegistry.All;
                    for (int i = 0; i < all.Count; i++)
                        if (Survivors(all[i]) && Vector3.Distance(all[i].transform.position, from) < 5f) all[i].Blind(4f);
                    horde.Floor.AddPool(PoolKind.Acid, from, 3f);
                    horde.Summon(3 + MatchSetup.Size / 2);
                    p.Health.Vanish();
                    MatchNetworkController.Instance.Outcome.SoldierDied(p, -1);
                    break;
            }
        }

        /// <summary>Host: araña, embestidas, agarres y la vuelta de los caidos.</summary>
        public static void HostTick(MatchNetworkController match, Zombies horde)
        {
            var all = PlayerRegistry.All;
            float time = match.Elapsed;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || p.Infected == 0) continue;
                if (!p.Health.IsAlive)
                {
                    Release(p);
                    if (p.RespawnTimer.Expired(p.Runner))
                    {
                        p.RespawnTimer = default;
                        if (horde != null && horde.Spawner.TryEntrance(out Vector3 spot)) p.Movement.Place(spot + Vector3.up * 0.1f);
                        Become(p);
                    }
                    continue;
                }

                NetworkPlayer held = _victim[p.Seat];
                if (held != null && !held.IsSpawned) { _victim[p.Seat] = null; held = null; }   // se fue mientras lo tenia agarrado
                if (held != null)
                {
                    _heldFor[p.Seat] += p.Runner.DeltaTime;
                    bool alone = true;
                    for (int k = 0; k < all.Count; k++) alone &= all[k] == held || !Survivors(all[k]);
                    if (!Survivors(held) || held.HeldBy != -(p.Seat + 1) || _heldFor[p.Seat] > (alone ? 4f : 8f) || _healthAtGrab[p.Seat] - p.Health.CurrentHealth >= 50) { Release(p); continue; }
                    Vector3 to = p.transform.position - held.transform.position;
                    to.y = 0f;
                    held.Pull = p.Infected == 9 && to.magnitude > 1.8f ? to.normalized * 3f : Vector3.zero;
                    if (time >= _nextClaw[p.Seat]) { _nextClaw[p.Seat] = time + 1f; held.Health.TakeHazard(Blow(4), Vector3.up); }
                    continue;
                }

                NetworkPlayer near = Nearest(p.transform.position, p.transform.forward, p.Infected == 20 ? 3f : 1.9f, 360f);
                if (near == null) continue;
                if (!p.DashTimer.ExpiredOrNotRunning(p.Runner))
                {
                    if (p.Infected == 7) Grab(p, near);
                    else
                    {
                        near.Health.TakeHazard(Blow(22), p.Dash.normalized);
                        Vector3 pushed = near.transform.position + p.Dash.normalized * 4f;
                        if (MapDirector.Instance != null) pushed = MapDirector.Instance.Damage.Inside(pushed);
                        if (near.Health.IsAlive && !Physics.CheckSphere(pushed + Vector3.up * 1.2f, 0.5f, ~0, QueryTriggerInteraction.Ignore)) near.Movement.Place(pushed);
                    }
                    p.DashTimer = default;
                }
                else if (time >= _nextClaw[p.Seat])
                {
                    _nextClaw[p.Seat] = time + 1.4f;
                    near.Health.TakeHazard(Blow(p.Infected == 20 ? 16 : p.Infected == 12 ? 8 : 5), (near.transform.position - p.transform.position).normalized);
                    p.MeleeCount++;
                }
            }
        }
    }
}
