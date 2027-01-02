using System.Collections.Generic;
using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>El avance del capitulo: progreso, radio, refuerzos y victoria.</summary>
    public class ChapterProgress
    {
        private readonly Zombies _o;

        public ChapterProgress(Zombies owner) => _o = owner;

        private float _progress, _nextReport, _nextMedic;

        // ---------------------------------------------------------------- objetivos

        /// <summary>Avance del capitulo, avisos por radio y condicion de victoria.</summary>
        internal void Mission(float time, int alive, int nests)
        {
            float progress = 0f;
            bool won = false;
            switch (_o._chapter.Goal)
            {
                case Goal.Purge:
                    int left = _o._queue + _o._extra.Count + alive;
                    progress = 1f - (float)left / Mathf.Max(1, _o._total);
                    _o._match.ZombiesLeft = left;
                    won = left == 0;
                    break;
                case Goal.Hold:
                    _o._match.ObjectiveSeconds = Mathf.Max(0f, _o._chapter.Target - time);
                    progress = time / _o._chapter.Target;
                    won = time >= _o._chapter.Target;
                    break;
                case Goal.Nests:
                    if (nests == 0 && _o._match.MissionDone < _o._chapter.Target && (_o._round + 1) * 3 < _o._chapter.Target && _o._match.MissionDone >= _o._round * 3)
                    {
                        _o._match.MissionDone = (_o._round + 1) * 3;
                        nests = _o.NextRound();
                    }
                    _o._match.MissionDone = _o._round * 3 + 3 - nests;
                    progress = (float)_o._match.MissionDone / _o._chapter.Target;
                    for (int i = 0, n = 0; i < Zombies.Slots && n < 3; i++)
                        if (_o._match.ZombieKinds[i] == Enemies.Nest) _o._match.MissionSpots.Set(n++, _o._match.ZombieSpots[i]);
                    for (int n = nests; n < 3; n++) _o._match.MissionSpots.Set(n, Vector3.zero);
                    won = _o._match.MissionDone >= _o._chapter.Target;
                    break;
                case Goal.Samples:
                    _o._mechanics.Collect();
                    if (_o._match.MissionDone == (_o._round + 1) * 3 && _o._match.MissionDone < _o._chapter.Target) _o.NextRound();
                    progress = (float)_o._match.MissionDone / _o._chapter.Target;
                    won = _o._match.MissionDone >= _o._chapter.Target;
                    break;
                case Goal.Hunt:
                    _o._match.MissionDone = Mathf.Min(_o._kills, _o._chapter.Target);
                    progress = (float)_o._match.MissionDone / _o._chapter.Target;
                    won = _o._match.MissionDone >= _o._chapter.Target;
                    break;
                case Goal.Boss:
                    int health = -1, full = 1;
                    for (int i = 0; i < Zombies.Slots; i++)
                        if (_o._match.ZombieKinds[i] == _o._chapter.Boss) { health = _o._match.ZombieHealth[i]; full = _o.SpawnHealth(_o._chapter.Boss); }
                    bool spawned = _o._bosses == 0 && _o._births.Count == 0;
                    progress = !spawned ? 0f : health < 0 ? 1f : 1f - (float)health / full;
                    _o._match.MissionDone = Mathf.RoundToInt((1f - progress) * 100f);
                    won = spawned && health < 0;
                    break;
                case Goal.Plates:
                    won = _o._mechanics.Plates();
                    progress = (float)_o._match.MissionDone / _o._chapter.Target;
                    break;
                case Goal.Code:
                    won = _o._mechanics.Code();
                    progress = (_o._match.MissionDone * 4f + _o._match.PuzzleStep) / (_o._chapter.Target * 4f);
                    break;
                case Goal.Carry:
                    won = _o._mechanics.Deliveries();
                    progress = (float)_o._match.MissionDone / _o._chapter.Target;
                    break;
                case Goal.Escape:
                    won = _o._mechanics.Escape(time);
                    progress = _o._mechanics.Evacuation ? 0.95f : time / _o._chapter.Target * 0.9f;
                    break;
            }

            _progress = Mathf.Max(_progress, progress);
            if (!_o._halfway && _progress >= 0.5f) { _o._halfway = true; _o.NewRound(); _o.StartRefuge(18f); }
            if (time >= _nextMedic)
            {
                _nextMedic = time + 2f;
                var squad = PlayerRegistry.All;
                for (int i = 0; i < squad.Count; i++)
                    if (squad[i] != null && squad[i].Health.IsAlive) squad[i].Health.Heal(2);
            }
            if (time >= _nextReport)
            {
                _nextReport = time + 30f;
                RedesLog.Warn(RedesLog.MATCH, $"[BAL] level {_o._match.Level + 1} t={time:0}s progress={_progress:0.00}");
            }
            if (won)
            {
                // La ultima matanza: cae de golpe todo lo que quedaba, y se ve en camara lenta.
                for (int i = 0; i < Zombies.Slots; i++)
                    if (_o._match.ZombieKinds[i] != 0) _o.Damage(i, 100000, -1, false);
                var team = PlayerRegistry.All;
                for (int i = 0; i < team.Count; i++)
                    if (team[i] != null) Zombies.Carry[team[i].Seat] = (team[i].Coins + 40, team[i].Melee, team[i].Mines * 10 + team[i].Turrets, team[i].ModBits);
                _o._match.Outcome.Finish(PlayerTeam.Blue, -1, false);
                return;
            }

            if (_o._beat < _o._chapter.Beats.Length && _progress >= _o._chapter.Beats[_o._beat].At)
            {
                Beat beat = _o._chapter.Beats[_o._beat++];
                _o._match.Beat = _o._beat;
                _o.HealSquad(20);
                float scale = 0.5f + 0.15f * _o.Size;
                _o.Reinforce(Enemies.Walker, Mathf.RoundToInt(beat.Walkers * scale));
                _o.Reinforce(Enemies.Runner, Mathf.RoundToInt(beat.Runners * scale));
                _o.Reinforce(Enemies.Brute, beat.Brutes);
            }
        }
    }
}
