using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>El oro, las compras de cada bando y la experiencia del equipo.</summary>
    public class WarEconomy
    {
        private readonly War _o;

        public WarEconomy(War owner) => _o = owner;

        private readonly float[] _lastCommand = { -99f, -99f };

        private int _xpBlue, _xpRed;

        private static readonly int[] LevelXp = { 15, 45, 90, 150, 225 };

        internal void Economy()
        {
            float dt = _o._match.Runner.DeltaTime;
            _o._points.Tick(dt);
            if (_o.Time_ >= _o._nextIncome)
            {
                _o._nextIncome = _o.Time_ + War.IncomeEvery;
                _o._match.GoldBlue += Mathf.RoundToInt((6 + 2 * ControlPoints.Held(_o._match, PlayerTeam.Blue)) * DifficultyDirector.BotSkill(PlayerTeam.Blue));
                // En la historia llegan refuerzos cuando el ejercito propio quedo diezmado.
                if (_o._story != null && _o.Army(PlayerTeam.Blue) < 4) _o._match.GoldBlue += 8;
                _o._match.GoldRed += Mathf.RoundToInt((6 + 2 * ControlPoints.Held(_o._match, PlayerTeam.Red)) * DifficultyDirector.BotSkill(PlayerTeam.Red));
            }
            if (_o.Time_ < _o._nextBuy) return;
            _o._nextBuy = _o.Time_ + 3f;
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
                if (_o._story == null || team == PlayerTeam.Blue) Commander(team);
        }

        /// <summary>El bando sin personas lo manda la IA; con personas, un lugarteniente gasta solo el oro que se acumula.</summary>
        private void Commander(PlayerTeam team)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].IsBot && all[i].Team == team && !(SplitScreen.Split && all[i].Seat == 1))
                {
                    float last = _lastCommand[team == PlayerTeam.Blue ? 0 : 1];
                    int purse = team == PlayerTeam.Blue ? _o._match.GoldBlue : _o._match.GoldRed;
                    // Quien todavia no toco un boton recibe la ayuda completa de la IA.
                    if (last < 0f) { if (_o.Time_ < 15f) return; break; }
                    // Despues de mandar, solo compra soldados si hace rato que no toca nada, y deja para un blindado.
                    if (_o.Time_ - last > 20f && purse >= War.SoldierCost + War.TankCost) Buy(team, UnitType.Soldier, true);
                    return;
                }
            int gold = team == PlayerTeam.Blue ? _o._match.GoldBlue : _o._match.GoldRed;
            if (gold >= War.TankCost && Random.value < 0.5f) Buy(team, UnitType.Tank, true);
            // Con tropa suficiente la IA ahorra para un blindado.
            else if (gold >= War.SoldierCost && (gold > War.TankCost || _o.Army(team) < 6))
                Buy(team, _o.Count(team, UnitType.Medic) == 0 && _o.Army(team) >= 4 ? UnitType.Medic : Random.value < 0.3f ? UnitType.Shotgunner : UnitType.Soldier, true);
        }

        private void Buy(PlayerTeam team, UnitType type, bool alone = false)
        {
            int cost = type == UnitType.Tank ? War.TankCost : type == UnitType.Shotgunner ? War.ShotgunnerCost : type == UnitType.Medic ? War.MedicCost : War.SoldierCost;
            int gold = team == PlayerTeam.Blue ? _o._match.GoldBlue : _o._match.GoldRed;
            if (gold < cost || (alone ? _o.Army(team) : War.Army(_o._match, team)) >= War.ArmyCap) return;
            // Cada compra toma uno de los tres caminos.
            int slot = _o.Add(type, team, War.At(War.Sign(team) * (War.CoreX - 3f), Random.Range(-3f, 3f)), Random.Range(-1, 2));
            if (slot < 0) return;
            if (alone) _o.Enlist(slot);
            if (team == PlayerTeam.Blue) _o._match.GoldBlue -= cost;
            else _o._match.GoldRed -= cost;
        }

        /// <summary>Botones de mando de una persona (solo cuentan en el host y en RTS).</summary>
        public static void Command(NetworkPlayer who, InputButton button)
        {
            var self = War._instance;
            if (self == null || MatchSetup.Active != Mode.Rts || !self._match.Object.HasStateAuthority || !self._started) return;
            if (button == InputButton.BuySoldier) self.Trade.Buy(who.Team, UnitType.Soldier);
            else if (button == InputButton.BuyTank) self.Trade.Buy(who.Team, UnitType.Tank);
            else if (button == InputButton.More) self.Trade.Buy(who.Team, UnitType.Shotgunner);
            else if (button == InputButton.Ready) self.Trade.Buy(who.Team, UnitType.Medic);
            else return;
            self.Trade._lastCommand[who.Team == PlayerTeam.Blue ? 0 : 1] = self.Time_;
        }

        internal void Gain(PlayerTeam team, int amount)
        {
            int mine = team == PlayerTeam.Blue ? _o._match.LevelBlue : _o._match.LevelRed, theirs = team == PlayerTeam.Blue ? _o._match.LevelRed : _o._match.LevelBlue;
            if (mine < theirs) amount += Mathf.Max(1, amount / 2);   // el que va atras remonta
            int xp = team == PlayerTeam.Blue ? (_xpBlue += amount) : (_xpRed += amount), level = 1;
            while (level <= LevelXp.Length && xp >= LevelXp[level - 1]) level++;
            if (team == PlayerTeam.Blue) _o._match.LevelBlue = level;
            else _o._match.LevelRed = level;
        }

        /// <summary>Experiencia de equipo por bajar a una persona o bot rival.</summary>
        public static void Xp(PlayerTeam team, int amount)
        {
            if (War._instance != null && MatchSetup.War && War._instance._started) War._instance.Trade.Gain(team, amount);
        }

        /// <summary>En MOBA subir de nivel tambien pega mas fuerte.</summary>
        public static int Boost(PlayerTeam team, int damage)
        {
            if (War._instance == null || !War.Moba) return damage;
            int level = team == PlayerTeam.Red ? War._instance._match.LevelRed : War._instance._match.LevelBlue;
            return Mathf.RoundToInt(damage * (1f + 0.08f * Mathf.Max(0, level - 1)));
        }
    }
}
