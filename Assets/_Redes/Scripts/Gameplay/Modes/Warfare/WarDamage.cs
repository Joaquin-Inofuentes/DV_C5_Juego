using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>Quien puede ser danado y que pasa cuando lo es.</summary>
    public class WarDamage
    {
        private readonly War _o;

        public WarDamage(War owner) => _o = owner;

        /// <summary>La base no recibe dano mientras su bando conserve todas sus torres (MOBA: las dos).</summary>
        public static bool Shielded(MatchNetworkController match, int index)
        {
            int kind = match.UnitKinds[index];
            if (War.TypeOf(kind) != UnitType.Core) return false;
            int towers = 0;
            for (int i = 0; i < War.Slots; i++)
                if (match.UnitKinds[i] != 0 && War.TypeOf(match.UnitKinds[i]) == UnitType.Tower && War.SideOf(match.UnitKinds[i]) == War.SideOf(kind)) towers++;
            return towers >= (War.Moba ? 2 : 1);   // con la torre en pie la base no se toca
        }

        internal void Hurt(int index, int amount, int attackerSeat, PlayerTeam by)
        {
            int kind = _o._match.UnitKinds[index];
            if (kind == 0 || War.SideOf(kind) == by || Shielded(_o._match, index)) return;
            NetworkPlayer shot = attackerSeat >= 0 ? PlayerRegistry.BySeat(attackerSeat) : null;
            if (shot != null && War.TypeOf(kind) == UnitType.Robot) amount = Mathf.Max(1, amount / 2);   // blindaje
            if (shot != null && War.TypeOf(kind) == UnitType.Shielder
                && Vector3.Dot(Quaternion.Euler(0f, _o._match.UnitFace[index], 0f) * Vector3.forward, War.Flat(shot.transform.position - _o._match.UnitSpots[index]).normalized) > 0.35f)
                amount = Mathf.Max(1, amount / 6);   // de frente el escudo para casi todo
            int health = _o._match.UnitHealth[index] - amount;
            _o._match.UnitHealth.Set(index, Mathf.Max(0, health));
            if (health > 0) return;
            _o._match.UnitKinds.Set(index, 0);
            NetworkPlayer shooter = PlayerRegistry.BySeat(attackerSeat);
            if (shooter != null) shooter.ScoreKill();
            int reward = War.TypeOf(kind) == UnitType.Tower ? 150 : 10;
            if (by == PlayerTeam.Blue) _o._match.GoldBlue += reward;
            else _o._match.GoldRed += reward;
            UnitType fallen = War.TypeOf(kind);
            _o.Trade.Gain(by, (fallen == UnitType.Tower ? 15 : fallen == UnitType.Tank ? 4 : 1) + (shooter != null ? 1 : 0));
            if (War.TypeOf(kind) == UnitType.Core) _o._match.Outcome.Finish(by, -1, false);
            else _o.Specials.Fallen(index, fallen, War.SideOf(kind));
        }

        private bool Escorted(int structure, PlayerTeam team)
        {
            for (int i = 0; i < War.Slots; i++)
            {
                int kind = _o._match.UnitKinds[i];
                if (kind != 0 && War.SideOf(kind) == team && War.IsTroop(War.TypeOf(kind)) && War.Flat(_o._match.UnitSpots[i] - _o._match.UnitSpots[structure]).magnitude < 9f) return true;
            }
            return false;
        }

        public static void Hit(int index, int amount, int attackerSeat)
        {
            var self = War._instance;
            if (self == null || attackerSeat < 0 || !self._match.Object.HasStateAuthority || self._match.Phase != MatchPhase.Playing) return;
            // Las balas de un soldado apenas mellan torres y bases: para derribarlas hacen falta tropas.
            PlayerTeam by = MatchSetup.TeamOf(attackerSeat);
            if (War.IsStructure(War.TypeOf(self._match.UnitKinds[index])))
                amount = Mathf.Max(1, amount / (self.Combat.Escorted(index, by) ? 2 : 4));   // con tropa al lado cae el doble de rapido
            self.Combat.Hurt(index, amount, attackerSeat, by);
        }

        /// <summary>Los cohetes tambien alcanzan tropas y torres.</summary>
        public static void Blast(Vector3 position, float radius, int damage, int attackerSeat)
        {
            var self = War._instance;
            if (self == null || !MatchSetup.War || self._match == null || !self._started) return;
            for (int i = 0; i < War.Slots; i++)
            {
                int kind = self._match.UnitKinds[i];
                if (kind != 0 && War.Flat(self._match.UnitSpots[i] - position).magnitude <= radius + War.Radius[(int)War.TypeOf(kind)]) Hit(i, damage, attackerSeat);
            }
        }

        /// <summary>El tren arrolla a la tropa que encuentre, sea del equipo que sea.</summary>
        public static void Crush(Vector3 position, float radius, int damage)
        {
            var self = War._instance;
            if (self == null || !MatchSetup.War || self._match == null || !self._started) return;
            for (int i = 0; i < War.Slots; i++)
            {
                int kind = self._match.UnitKinds[i];
                if (kind != 0 && !War.IsStructure(War.TypeOf(kind)) && War.Flat(self._match.UnitSpots[i] - position).magnitude <= radius) self.Combat.Hurt(i, damage, -1, PlayerTeam.None);
            }
        }
    }
}
