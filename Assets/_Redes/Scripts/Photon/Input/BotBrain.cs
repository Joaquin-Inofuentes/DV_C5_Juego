using System.Collections.Generic;
using Fusion;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Photon
{
    /// <summary>
    /// Aliados y rivales manejados por la IA: producen el mismo input que una persona, asi juegan con las mismas
    /// reglas. Segun el modo van por la bandera, escoltan o frenan la limusina, aguantan zombies o buscan rivales.
    /// </summary>
    public static class BotBrain
    {
        private const float KeepDistance = 8f, ShootRange = 17f, AimError = 16f, AimDistance = 8f;
        private const float ThinkEvery = 0.25f, FirePeriod = 0.9f, Reaction = 0.6f;

        private class Mind
        {
            public NetworkInputData Data;
            public int Tick = -1;
            public float SeenAt = -1f, Next, StrafeUntil, Strafe = 1f, Error, Distance;
            public Vector3 Heading, Aim = Vector3.forward, Target;
            public bool HasTarget, Sees;
        }

        private static readonly Dictionary<NetworkPlayer, Mind> Minds = new Dictionary<NetworkPlayer, Mind>();

        public static NetworkInputData Read(NetworkPlayer self)
        {
            if (!Minds.TryGetValue(self, out Mind mind)) Minds[self] = mind = new Mind();
            // Varios componentes piden el input en el mismo tick: todos tienen que ver lo mismo.
            int tick = self.Runner.Tick;
            if (tick == mind.Tick) return mind.Data;
            mind.Tick = tick;

            Vector3 at = self.transform.position;
            mind.Data = new NetworkInputData { AimDirection = new Vector2(at.x, at.z) + new Vector2(mind.Aim.x, mind.Aim.z) * AimDistance };
            var match = MatchNetworkController.Instance;
            if (match == null || Pickups.Demo) return mind.Data;

            if (self.Infected > 0) return Stalk(self, mind, at);

            if (Time.time >= mind.Next)
            {
                mind.Next = Time.time + ThinkEvery * Random.Range(0.8f, 1.2f);
                Think(self, mind, match, at);
            }

            if (mind.HasTarget)
            {
                Vector3 to = mind.Target - at;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) mind.Aim = Quaternion.Euler(0f, mind.Error, 0f) * to.normalized;
                mind.Distance = to.magnitude;
            }
            else if (mind.Heading != Vector3.zero) mind.Aim = mind.Heading;

            // Tarda un momento en reaccionar cuando aparece alguien.
            if (!mind.HasTarget || !mind.Sees) mind.SeenAt = -1f;
            else if (mind.SeenAt < 0f) mind.SeenAt = Time.time;
            bool shoot = mind.SeenAt >= 0f && mind.Distance < ShootRange && Time.time - mind.SeenAt > Reaction / Modes.DifficultyDirector.BotSkill(self.Team);

            mind.Data.Move = new Vector2(mind.Heading.x, mind.Heading.z);
            mind.Data.AimDirection = new Vector2(at.x, at.z) + new Vector2(mind.Aim.x, mind.Aim.z) * AimDistance;
            if (MatchSetup.Zombies) Survive(self, mind, shoot);
            mind.Data.Buttons.Set(InputButton.Trigger, shoot);
            mind.Data.Buttons.Set(InputButton.Fire, shoot && Mathf.Repeat(Time.time + self.Seat * 0.13f, FirePeriod) < FirePeriod * 0.5f);
            return mind.Data;
        }

        private static void Think(NetworkPlayer self, Mind mind, MatchNetworkController match, Vector3 at)
        {
            if (Time.time >= mind.StrafeUntil)
            {
                mind.StrafeUntil = Time.time + Random.Range(0.8f, 2f);
                mind.Strafe = Random.value < 0.5f ? -1f : 1f;
                float skill = Modes.DifficultyDirector.BotSkill(self.Team);
                mind.Error = Random.Range(-AimError, AimError) / (skill * skill);
            }

            mind.HasTarget = Enemy(self, match, at, out mind.Target);
            Vector3 toFoe = mind.Target - at;
            toFoe.y = 0f;
            float distance = toFoe.magnitude;
            mind.Sees = mind.HasTarget && distance > 0.1f && !Blocked(at, toFoe / distance, distance - 2f);

            // Por donde moverse: primero el objetivo del modo, despues los objetos y por ultimo el combate.
            Vector3 wish = Vector3.zero;
            // Con un zombie encima, primero alejarse.
            bool cornered = MatchSetup.Zombies && mind.HasTarget && distance < 4.5f;
            if (!cornered && Downed(self, at, out Vector3 friend)) wish = Flat(friend - at).magnitude > 1.6f ? friend - at : Vector3.zero;
            else if (!cornered && Goal(self, match, at, out Vector3 goal, out float near) && Flat(goal - at).magnitude > near) wish = goal - at;
            else if (!cornered && TryFindPickup(self, match, at, out Vector3 loot)) wish = loot - at;
            else if (mind.HasTarget)
            {
                Vector3 side = Vector3.Cross(Vector3.up, toFoe) * mind.Strafe;
                float keep = MatchSetup.Zombies ? KeepDistance + 1f : KeepDistance;
                if (distance > keep + 2f || !mind.Sees) wish = toFoe;
                else if (distance < keep - 2f) wish = -toFoe + side;
                else wish = side;
            }
            wish.y = 0f;
            mind.Heading = Steer(at, wish.normalized, mind.Strafe);
        }

        /// <summary>Infectado de la IA: va derecho al sobreviviente mas cercano y usa su habilidad a distancia.</summary>
        private static NetworkInputData Stalk(NetworkPlayer self, Mind mind, Vector3 at)
        {
            NetworkPlayer prey = null;
            float best = float.MaxValue;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i].Infected > 0 || !all[i].Health.IsAlive) continue;
                float d = Flat(all[i].transform.position - at).magnitude;
                if (d < best) { best = d; prey = all[i]; }
            }
            if (prey == null) return mind.Data;
            Vector3 to = Flat(prey.transform.position - at);
            if (Time.time >= mind.Next)
            {
                mind.Next = Time.time + ThinkEvery;
                mind.Heading = Steer(at, to.normalized, mind.Strafe);
            }
            float reach = self.Infected == 16 ? 3.5f : self.Infected == 7 || self.Infected == 12 ? 8f : 10f;
            mind.Data.Move = best > 1.5f ? new Vector2(mind.Heading.x, mind.Heading.z) : Vector2.zero;
            mind.Data.AimDirection = new Vector2(prey.transform.position.x, prey.transform.position.z);
            bool use = best < reach && Mathf.Repeat(Time.time + self.Seat, 2f) < 0.3f;
            mind.Data.Buttons.Set(InputButton.Trigger, use);
            mind.Data.Buttons.Set(InputButton.Fire, use);
            return mind.Data;
        }

        /// <summary>La IA empuja si la rodean, se cura y tira lo que tenga.</summary>
        private static void Survive(NetworkPlayer self, Mind mind, bool shoot)
        {
            bool pulse = Mathf.Repeat(Time.time + self.Seat * 0.31f, 1.5f) < 0.2f;
            bool close = mind.HasTarget && mind.Distance < 2.8f;
            mind.Data.Buttons.Set(InputButton.Shove, pulse && (close || self.HeldBy != 0));
            mind.Data.Buttons.Set(InputButton.Use, pulse && self.Carried != 0 && self.Health.CurrentHealth < 55);
            mind.Data.Buttons.Set(InputButton.Throw, pulse && shoot && (self.Mines > 0 || self.Traps > 0) && mind.Distance > 5f && Random.value < 0.02f);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        /// <summary>El companero caido mas cercano.</summary>
        private static bool Downed(NetworkPlayer self, Vector3 at, out Vector3 spot)
        {
            spot = default;
            if (!MatchSetup.Zombies) return false;
            float best = float.MaxValue;
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i] == self || all[i].Infected > 0 || all[i].Health.IsAlive) continue;
                float d = Flat(all[i].transform.position - at).sqrMagnitude;
                if (d < best) { best = d; spot = all[i].transform.position; }
            }
            return best < float.MaxValue;
        }

        private static bool Goal(NetworkPlayer self, MatchNetworkController match, Vector3 at, out Vector3 goal, out float near)
        {
            goal = default;
            near = 1f;
            if (MatchSetup.Active == Mode.Flags)
            {
                int own = self.Team == PlayerTeam.Blue ? 0 : 1, other = 1 - own;
                if (match.FlagCarriers[other] == self.Seat + 1) { goal = Objectives.Base(own); return true; }
                if (match.FlagCarriers[own] > 0) { goal = match.FlagSpots[own]; near = 7f; return true; }
                if (self.Seat / 2 % 2 != 0) return false;   // la mitad se queda peleando
                if (match.FlagCarriers[other] > 0) { goal = match.FlagSpots[other]; near = 5f; return true; }
                goal = match.FlagSpots[other];
                return true;
            }
            if (MatchSetup.Active == Mode.Escort)
            {
                goal = Objectives.OnPath(match.LimoTravel, out Vector3 way);
                goal += Vector3.Cross(Vector3.up, way) * (self.Seat % 4 < 2 ? 3f : -3f);
                near = self.Team == PlayerTeam.Blue ? 3.5f : 8f;
                return true;
            }
            if (MatchSetup.War)
            {
                goal = War.BotGoal(match, self, out near);
                return true;
            }
            if (MatchSetup.Active == Mode.Campaign && CampaignGoal(self, match, at, out goal, out near)) return true;
            if (MatchSetup.Zombies)
            {
                NetworkPlayer person = null;
                var all = PlayerRegistry.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && !all[i].IsBot && all[i].Infected == 0 && all[i].Health.IsAlive) person = all[i];
                if (person == null) return false;
                goal = person.transform.position;
                near = 9f;
                return true;
            }
            return false;
        }

        private static bool CampaignGoal(NetworkPlayer self, MatchNetworkController match, Vector3 at, out Vector3 goal, out float near)
        {
            goal = default;
            near = 9f;
            var kind = Campaign.At(match.Level).Goal;
            switch (kind)
            {
                case Redes.Modes.Goal.Code:
                    // El codigo lo resuelven las personas; la IA solo lo hace por la persona cuando se prueba con -auto.
                    if (self.IsBot) return false;
                    goal = match.MissionSpots[ChapterMechanics.CodeColor(match.PuzzleSeed, match.PuzzleStep)];
                    near = 0.6f;
                    return goal != Vector3.zero;
                case Redes.Modes.Goal.Plates:
                    goal = Plate(self, match);
                    near = 0.6f;
                    return goal != Vector3.zero;
                case Redes.Modes.Goal.Carry:
                    if (!self.Carrying) return false;
                    goal = match.MissionSpots[3];
                    near = 0.6f;
                    return true;
                case Redes.Modes.Goal.Escape:
                    goal = match.MissionSpots[0];
                    near = 2f;
                    return goal != Vector3.zero;
            }
            float best = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                Vector3 spot = match.MissionSpots[i];
                float d = Flat(spot - at).sqrMagnitude;
                if (spot != Vector3.zero && d < best) { best = d; goal = spot; }
            }
            if (kind == Redes.Modes.Goal.Samples) near = 0.6f;
            return best < float.MaxValue;
        }

        /// <summary>Cada IA va a una placa que no este pisando una persona: se elija cual se elija, quedan cubiertas.</summary>
        private static Vector3 Plate(NetworkPlayer self, MatchNetworkController match)
        {
            if (!self.IsBot) return match.MissionSpots[0];   // solo con -auto
            var all = PlayerRegistry.All;
            int rank = 0;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].IsBot && all[i].Infected == 0 && all[i].Health.IsAlive && all[i].Seat < self.Seat) rank++;
            Vector3 first = default;
            int free = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int s = 0; s < 3; s++)
                {
                    Vector3 spot = match.MissionSpots[s];
                    if (spot == Vector3.zero) continue;
                    bool taken = false;
                    for (int i = 0; i < all.Count; i++)
                        taken |= all[i] != null && !all[i].IsBot && all[i].Health.IsAlive && Flat(all[i].transform.position - spot).magnitude < 1.8f;
                    if (taken) continue;
                    if (pass == 0) free++;
                    else if (rank % Mathf.Max(1, free) == 0) return spot;
                    else rank--;
                }
            return first;
        }

        /// <summary>El enemigo mas cercano: soldado rival, zombie o (para los rojos en la escolta) la limusina.</summary>
        private static bool Enemy(NetworkPlayer self, MatchNetworkController match, Vector3 at, out Vector3 target)
        {
            target = default;
            float best = float.MaxValue;
            if (MatchSetup.Zombies)
            {
                for (int i = 0; i < Zombies.Slots; i++)
                {
                    if (match.ZombieKinds[i] == 0) continue;
                    float d = (match.ZombieSpots[i] - at).sqrMagnitude;
                    if (match.ZombieKinds[i] == Enemies.Nest) d *= 0.4f;
                    if (d < best) { best = d; target = match.ZombieSpots[i]; }
                }
                var soldiers = PlayerRegistry.All;
                for (int i = 0; i < soldiers.Count; i++)
                {
                    if (soldiers[i] == null || soldiers[i].Infected == 0 || !soldiers[i].Health.IsAlive) continue;
                    float d = (soldiers[i].transform.position - at).sqrMagnitude * 0.5f;
                    if (d < best) { best = d; target = soldiers[i].transform.position; }
                }
                return best < float.MaxValue;
            }

            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || !p.Health.IsAlive || NetworkPlayer.Allied(self, p)) continue;
                float d = (p.transform.position - at).sqrMagnitude;
                if (d < best) { best = d; target = p.transform.position; }
            }
            if (MatchSetup.War)
                for (int i = 0; i < War.Slots; i++)
                {
                    int kind = match.UnitKinds[i];
                    if (kind == 0 || War.SideOf(kind) == self.Team || WarDamage.Shielded(match, i)) continue;
                    float d = (match.UnitSpots[i] - at).sqrMagnitude;
                    if (d < best) { best = d; target = match.UnitSpots[i]; }
                }
            if (MatchSetup.Active == Mode.Escort && self.Team == PlayerTeam.Red)
            {
                Vector3 limo = Objectives.OnPath(match.LimoTravel, out _);
                float d = (limo - at).sqrMagnitude;
                if (d * 0.6f < best || self.Seat % 4 == 1) { best = d; target = limo; }
            }
            return best < float.MaxValue;
        }

        private static bool TryFindPickup(NetworkPlayer self, MatchNetworkController match, Vector3 at, out Vector3 spot)
        {
            spot = default;
            bool hurt = self.Health.CurrentHealth <= 50, unarmed = self.Shooting.WeaponIndex == 0;
            float best = hurt ? 30f * 30f : 12f * 12f;
            bool found = false;
            for (int i = 0; i < Pickups.Slots; i++)
            {
                var kind = (PickupKind)match.PickupKinds[i];
                if (kind == PickupKind.None || kind == PickupKind.Teleport) continue;
                if (kind == PickupKind.Health ? !hurt : Weapon.IsGun(kind) && !unarmed) continue;
                float d = (match.PickupSpots[i] - at).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                spot = match.PickupSpots[i];
                found = true;
            }
            return found;
        }

        /// <summary>La direccion libre mas parecida a la deseada: sin paredes delante y sin pisar un peligro.</summary>
        private static Vector3 Steer(Vector3 at, Vector3 wish, float side)
        {
            if (wish == Vector3.zero) return Vector3.zero;
            foreach (float turn in Turns)
            {
                Vector3 way = Quaternion.Euler(0f, turn * side, 0f) * wish;
                if (Blocked(at, way, 2f)) continue;
                var map = MapDirector.Instance;
                if (map != null && map.Damage.IsHazard(at + way * 2.5f) && !map.Damage.IsHazard(at)) continue;
                return way;
            }
            return -wish;
        }

        private static readonly float[] Turns = { 0f, 40f, -40f, 80f, -80f, 130f, -130f };
        private static readonly RaycastHit[] Hits = new RaycastHit[10];

        private static bool Blocked(Vector3 at, Vector3 way, float distance)
        {
            if (distance <= 0f) return false;
            int count = Physics.SphereCastNonAlloc(at + Vector3.up * 1.2f, 0.45f, way, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.GetComponentInParent<NetworkPlayer>() == null && Hits[i].collider.GetComponent<ZombieTarget>() == null && Hits[i].collider.GetComponent<UnitTarget>() == null) return true;
            return false;
        }
    }
}
