using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using Redes.Combat;
using Redes.Core;
using Redes.Modes;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Photon
{
    /// <summary>Cuando y como termina la partida: bajas, puntos, tiempo, abandono y el resumen de campana.</summary>
    public class MatchOutcome
    {
        private readonly MatchNetworkController _o;

        public MatchOutcome(MatchNetworkController owner) => _o = owner;

        private const float RespawnSeconds = 3f;

        private const float NextSeconds = 15f;

        private int _downs;

        /// <summary>Sin IA y en linea: si de un lado no queda nadie, no hay partida.</summary>
        internal bool SideGone()
        {
            if (SplitScreen.Enabled || MatchSetup.Bots || MatchSetup.Coop) return false;
            var all = Redes.Player.PlayerRegistry.All;
            if (MatchSetup.Active == Mode.Solo) return all.Count < 2;
            bool blue = false, red = false;
            for (int i = 0; i < all.Count; i++) { blue |= all[i].Team == PlayerTeam.Blue; red |= all[i].Team == PlayerTeam.Red; }
            return !blue || !red;
        }

        /// <summary>Host: cayo un soldado (attackerSeat -1 = trampa del mapa, limusina o zombie).</summary>
        public void SoldierDied(NetworkPlayer victim, int attackerSeat)
        {
            if (_o.Object == null || !_o.Object.IsValid || !_o.Object.HasStateAuthority || _o.Phase != MatchPhase.Playing) return;

            NetworkPlayer attacker = Redes.Player.PlayerRegistry.BySeat(attackerSeat);
            bool enemy = attacker != null && !NetworkPlayer.Allied(attacker, victim);
            if (enemy) attacker.ScoreKill();
            if (enemy) WarEconomy.Xp(attacker.Team, 8);

            if (MatchSetup.Zombies)
            {
                if (victim.Infected > 0)
                {
                    victim.RespawnTimer = TickTimer.CreateFromSeconds(_o.Runner, Versus.Respawn);
                    if (attacker != null) attacker.Coins += 10;
                    return;
                }
                _downs++;
                victim.Downs = Mathf.Min(victim.Downs + 1, Survivor.MaxDowns);
                victim.HeldBy = 0;
                bool anyone = false;
                var all = Redes.Player.PlayerRegistry.All;
                for (int i = 0; i < all.Count; i++) anyone |= all[i] != null && all[i].Infected == 0 && all[i].Health.IsAlive;
                if (!anyone) Finish(PlayerTeam.Red, -1, false);
                return;
            }

            Objectives.Dropped(_o, victim);
            victim.RespawnTimer = TickTimer.CreateFromSeconds(_o.Runner, RespawnFor(victim));

            if (MatchSetup.Active == Mode.Teams)
            {
                if (victim.Team == PlayerTeam.Red) _o.ScoreBlue++;
                else _o.ScoreRed++;
                if (_o.ScoreBlue >= MatchSetup.ScoreToWin) Finish(PlayerTeam.Blue, -1, false);
                else if (_o.ScoreRed >= MatchSetup.ScoreToWin) Finish(PlayerTeam.Red, -1, false);
            }
            else if (MatchSetup.Active == Mode.Solo && enemy && attacker.Kills >= MatchSetup.ScoreToWin) Finish(PlayerTeam.None, attacker.Seat, false);
        }

        internal static float RespawnFor(Redes.Player.NetworkPlayer soldier) =>
            MatchSetup.Active == Mode.Rts && MatchSetup.RtsLevel > 0 && soldier.Seat >= Story.Allies ? Story.RivalRespawn : RespawnSeconds;

        internal void FinishByTimeUp()
        {
            switch (MatchSetup.Active)
            {
                case Mode.Escort: Finish(PlayerTeam.Red, -1, false); break;   // no llego a destino
                case Mode.Survival:
                case Mode.Versus: Finish(PlayerTeam.Blue, -1, false); break;
                case Mode.Campaign: Finish(PlayerTeam.Red, -1, false); break;   // se acabo el tiempo
                case Mode.Moba:
                case Mode.Rts:
                    // En la historia, quedarse sin tiempo es perder.
                    if (MatchSetup.Active == Mode.Rts && Story.At(_o.Level) != null) { Finish(PlayerTeam.Red, -1, false); break; }
                    int blue = War.CoreHealth(_o, PlayerTeam.Blue), red = War.CoreHealth(_o, PlayerTeam.Red);
                    // Con las bases parejas desempatan las torres en pie y despues el nivel.
                    int left = blue * 1000 + War.Towers(_o, PlayerTeam.Blue) * 10 + _o.LevelBlue, right = red * 1000 + War.Towers(_o, PlayerTeam.Red) * 10 + _o.LevelRed;
                    Finish(left > right ? PlayerTeam.Blue : PlayerTeam.Red, -1, left == right);
                    break;
                case Mode.Solo:
                    var order = Redes.Player.PlayerRegistry.All.OrderByDescending(p => p.Kills).ToArray();
                    bool tie = order.Length > 1 && order[0].Kills == order[1].Kills;
                    Finish(PlayerTeam.None, order.Length > 0 ? order[0].Seat : -1, tie);
                    break;
                default:
                    Finish(_o.ScoreBlue > _o.ScoreRed ? PlayerTeam.Blue : PlayerTeam.Red, -1, _o.ScoreBlue == _o.ScoreRed);
                    break;
            }
        }

        internal void FinishByForfeit()
        {
            var survivor = Redes.Player.PlayerRegistry.All.FirstOrDefault(p => p != null);
            Finish(survivor != null ? survivor.Team : PlayerTeam.None, survivor != null ? survivor.Seat : -1, false);
        }

        public void Finish(PlayerTeam winnerTeam, int winnerSeat, bool draw)
        {
            if (_o.Phase != MatchPhase.Playing) return;
            float played = _o.Elapsed;
            string report = MatchSetup.Active == Mode.Campaign ? CampaignReport(winnerTeam == PlayerTeam.Blue) : "";
            _o.EnterPhase(MatchPhase.Finished, 0f);

            bool won = winnerTeam == PlayerTeam.Blue;
            _o.NextTimer = TickTimer.CreateFromSeconds(_o.Runner, NextSeconds);
            if (MatchSetup.Active == Mode.Versus)
            {
                MatchNetworkController._nextSides = 1 - _o.Sides;
                RedesLog.Warn(RedesLog.MATCH, $"[BAL] versus winner={(won ? "SURVIVORS" : "INFECTED")} t={played:0} size={MatchSetup.Size} survivors={Versus.Living}");
            }
            if (MatchSetup.Active == Mode.Campaign) RedesLog.Warn(RedesLog.MATCH, $"[BAL] campaign level={_o.Level + 1} {(won ? "WON" : "LOST")} t={played:0}");
            if (MatchSetup.Active == Mode.Campaign && won) {
                MatchSetup.Level = (_o.Level + 1) % MatchSetup.CampaignLevels;
                PlayerPrefs.SetInt("campaign", MatchSetup.Level);
                PlayerPrefs.Save();
            }
            StoryChapter story = MatchSetup.Active == Mode.Rts ? Story.At(_o.Level) : null;
            if (story != null) RedesLog.Warn(RedesLog.MATCH, $"[BAL] rts chapter={_o.Level} {(won ? "WON" : "LOST")} t={played:0}");
            if (story != null && won)
            {
                MatchSetup.RtsLevel = Mathf.Min(_o.Level + 1, Story.Chapters);
                PlayerPrefs.SetInt("rts", MatchSetup.RtsLevel);
                PlayerPrefs.Save();
            }
            string detail = story != null ? $"CAPÍTULO {_o.Level} · {story.Name}" + (won && _o.Level == Story.Chapters ? " · TERMINÓ LA GUERRA" : "") : MatchSetup.Active == Mode.Versus ? (won ? "LOS SOBREVIVIENTES AGUANTARON" : "LOS INFECTADOS GANARON") : MatchSetup.Active == Mode.Survival ? $"OLEADA {_o.Wave}" : MatchSetup.Active == Mode.Campaign ? report : MatchSetup.War ? $"BASES  AZUL {War.CoreHealth(_o, PlayerTeam.Blue)}%  -  {War.CoreHealth(_o, PlayerTeam.Red)}% ROJO" : MatchSetup.Active == Mode.Solo ? $"META: {MatchSetup.ScoreToWin} BAJAS" :
                MatchSetup.Active == Mode.Escort ? (won ? "LLEGÓ LA LIMUSINA" : "FRENARON LA LIMUSINA") : $"AZUL {_o.ScoreBlue}  -  {_o.ScoreRed} ROJO";
            RedesLog.Warn(RedesLog.MATCH, $"Announcing result: team={winnerTeam} seat={winnerSeat} draw={draw} {detail}");
            _o.RpcAnnounceResult(winnerTeam, winnerSeat, draw, _o.Level, detail, played);
        }

        /// <summary>Nombre del capitulo, tiempo y estrellas segun cuantas veces cayo alguien del equipo.</summary>
        private string CampaignReport(bool won)
        {
            string name = Modes.Campaign.At(_o.Level).Name;
            if (!won) return name;
            int seconds = Mathf.RoundToInt(_o.Elapsed), stars = _downs == 0 ? 3 : _downs <= 3 ? 2 : 1;
            return $"{name} · {seconds} s · {new string('★', stars)}";
        }
    }
}
