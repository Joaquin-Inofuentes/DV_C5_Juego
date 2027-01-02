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
    /// <summary>Lo que hace distinta a cada tropa: granadas, rayos, curaciones y demas trucos.</summary>
    public class WarSpecials
    {
        private readonly War _o;

        public WarSpecials(War owner) => _o = owner;

        internal struct Pending
        {
            public float At, Radius;
            public Vector3 From, To;
            public int Damage, Slot, Kind;
            public PlayerTeam Side;
            public PendingType Type;
        }

        internal enum PendingType { Blast, Laser, Snipe, Detonate, Leap }

        internal readonly List<Pending> _pending = new List<Pending>();

        internal readonly float[] _special = new float[War.Slots], _busy = new float[War.Slots], _stun = new float[War.Slots];

        internal readonly int[] _cycle = new int[War.Slots];

        private int _fx, _fxSerial;

        private void Effect(WarFx kind, Vector3 from, Vector3 to, float size = 0f)
        {
            _fxSerial = _fxSerial % 100000 + 1;
            _o._match.FxFrom.Set(_fx, from);
            _o._match.FxTo.Set(_fx, new Vector3(to.x, size, to.z));
            _o._match.FxCode.Set(_fx, (int)kind | _fxSerial << 4);
            _fx = (_fx + 1) % War.FxSlots;
        }

        private void Later(PendingType type, float delay, PlayerTeam side, Vector3 from, Vector3 to, float radius, int damage, int slot = -1)
        {
            _pending.Add(new Pending { Type = type, At = _o.Time_ + delay, Side = side, From = from, To = to, Radius = radius, Damage = damage, Slot = slot, Kind = slot >= 0 ? _o._match.UnitKinds[slot] : 0 });
        }

        /// <summary>Marca el suelo y explota un momento despues: quien sale del circulo se salva.</summary>
        private void Lob(PlayerTeam side, Vector3 from, Vector3 to, float delay, float radius, int damage)
        {
            Effect(WarFx.Warn, from, to, radius * 10f + delay / 10f);
            Later(PendingType.Blast, delay, side, from, to, radius, damage);
        }

        internal void Explode(PlayerTeam side, Vector3 at, float radius, int damage, bool everyone)
        {
            Effect(WarFx.Boom, at, at, radius);
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && (everyone || all[i].Team != side) && all[i].Health.IsAlive && War.Flat(all[i].transform.position - at).magnitude <= radius)
                    all[i].Health.TakeHazard(damage, War.Flat(all[i].transform.position - at).normalized);
            for (int k = 0; k < War.Slots; k++)
            {
                int kind = _o._match.UnitKinds[k];
                if (kind == 0 || (!everyone && War.SideOf(kind) == side) || War.Flat(_o._match.UnitSpots[k] - at).magnitude > radius + War.Radius[(int)War.TypeOf(kind)]) continue;
                _o.Combat.Hurt(k, War.IsStructure(War.TypeOf(kind)) ? damage / 2 : damage, -1, War.Other(War.SideOf(kind)));
            }
        }

        /// <summary>Hiere a todos los rivales sobre una linea (el laser).</summary>
        private void Beam(PlayerTeam side, Vector3 from, Vector3 to, int damage)
        {
            Effect(WarFx.Laser, from, to);
            Vector3 line = War.Flat(to - from);
            bool Touches(Vector3 p, float radius)
            {
                float t = Mathf.Clamp01(Vector3.Dot(War.Flat(p - from), line) / Mathf.Max(0.01f, line.sqrMagnitude));
                return War.Flat(p - from - line * t).magnitude <= radius + 0.6f;
            }
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Team != side && all[i].Health.IsAlive && Touches(all[i].transform.position, 0.3f))
                    all[i].Health.TakeHazard(damage, line.normalized);
            for (int k = 0; k < War.Slots; k++)
            {
                int kind = _o._match.UnitKinds[k];
                if (kind != 0 && War.SideOf(kind) != side && Touches(_o._match.UnitSpots[k], War.Radius[(int)War.TypeOf(kind)])) _o.Combat.Hurt(k, damage, -1, side);
            }
        }

        internal void Resolve()
        {
            for (int n = _pending.Count - 1; n >= 0; n--)
            {
                if (n >= _pending.Count || _o.Time_ < _pending[n].At) continue;
                Pending p = _pending[n];
                _pending.RemoveAt(n);
                // Si quien lo preparaba murio (o su puesto es de otro), no pasa nada.
                bool gone = p.Slot >= 0 && _o._match.UnitKinds[p.Slot] != p.Kind;
                switch (p.Type)
                {
                    case PendingType.Blast: Explode(p.Side, p.To, p.Radius, p.Damage, false); break;
                    case PendingType.Laser:
                        if (!gone) Beam(p.Side, _o._match.UnitSpots[p.Slot], p.To, p.Damage);
                        break;
                    case PendingType.Snipe:
                        if (gone) break;
                        Effect(WarFx.Tracer, _o._match.UnitSpots[p.Slot], p.To, p.Side == PlayerTeam.Red ? 2f : 1f);
                        Explode(p.Side, p.To, p.Radius, p.Damage, false);
                        break;
                    case PendingType.Detonate:
                        if (gone) break;
                        Vector3 at = _o._match.UnitSpots[p.Slot];
                        _o._match.UnitKinds.Set(p.Slot, 0);
                        Explode(p.Side, at, p.Radius, p.Damage, true);
                        break;
                    case PendingType.Leap:
                        if (gone) break;
                        _o._match.UnitSpots.Set(p.Slot, p.To);
                        Explode(p.Side, p.To, p.Radius, p.Damage, false);
                        break;
                }
            }
        }

        /// <summary>Un oficial cerca hace marchar y pegar mas fuerte a los suyos.</summary>
        internal bool Rallied(int i, PlayerTeam side)
        {
            for (int k = 0; k < War.Slots; k++)
                if (k != i && _o._match.UnitKinds[k] != 0 && War.TypeOf(_o._match.UnitKinds[k]) == UnitType.Officer && War.SideOf(_o._match.UnitKinds[k]) == side
                    && War.Flat(_o._match.UnitSpots[k] - _o._match.UnitSpots[i]).sqrMagnitude < 25f) return true;
            return false;
        }

        /// <summary>Lo que pasa al caer segun quien era.</summary>
        internal void Fallen(int slot, UnitType type, PlayerTeam side)
        {
            Vector3 at = _o._match.UnitSpots[slot];
            // La carga del kamikaze estalla igual, a media potencia: conviene bajarlo entre los suyos.
            if (type == UnitType.Kamikaze || type == UnitType.Mine) Later(PendingType.Blast, 0.15f, PlayerTeam.None, at, at, 2.2f, War.Damage[(int)type] / 2);
            if (type == UnitType.Officer)
                for (int k = 0; k < War.Slots; k++)
                    if (_o._match.UnitKinds[k] != 0 && War.SideOf(_o._match.UnitKinds[k]) == side && !War.IsStructure(War.TypeOf(_o._match.UnitKinds[k]))
                        && War.Flat(_o._match.UnitSpots[k] - at).sqrMagnitude < 36f) _stun[k] = _o.Time_ + 2.5f;
            if (type == UnitType.General && _o._story != null && _o._story.Goal == StoryGoal.Boss) _o._match.Outcome.Finish(PlayerTeam.Blue, -1, false);
        }

        private int Mines(PlayerTeam side) => _o.Count(side, UnitType.Mine);

        internal void Heal(int i, PlayerTeam side, Vector3 at)
        {
            if (_o.Time_ < _o._nextHit[i]) return;
            _o._nextHit[i] = _o.Time_ + 1f;
            var all = PlayerRegistry.All;
            for (int k = 0; k < all.Count; k++)
                if (all[k] != null && all[k].Team == side && all[k].Health.IsAlive && all[k].Health.CurrentHealth < all[k].Health.MaxHealth
                    && War.Flat(all[k].transform.position - at).magnitude < War.Reach[(int)UnitType.Medic])
                {
                    all[k].Health.Heal(8);
                    Effect(WarFx.Heal, at, all[k].transform.position);
                    return;
                }
            int worst = -1;
            float part = 0.99f;
            for (int k = 0; k < War.Slots; k++)
            {
                int kind = _o._match.UnitKinds[k];
                if (k == i || kind == 0 || War.SideOf(kind) != side || War.IsStructure(War.TypeOf(kind)) || War.TypeOf(kind) == UnitType.Mine) continue;
                float health = (float)_o._match.UnitHealth[k] / War.MaxHealth(kind);
                if (health < part && War.Flat(_o._match.UnitSpots[k] - at).magnitude < War.Reach[(int)UnitType.Medic]) { part = health; worst = k; }
            }
            if (worst < 0) return;
            _o._match.UnitHealth.Set(worst, Mathf.Min(War.MaxHealth(_o._match.UnitKinds[worst]), _o._match.UnitHealth[worst] + 16));
            Effect(WarFx.Heal, at, _o._match.UnitSpots[worst]);
        }

        /// <summary>El ataque de cada tipo contra lo que tiene a tiro. gap es la distancia al borde del blanco.</summary>
        internal void Attack_(int i, UnitType type, PlayerTeam side, Vector3 at, int foe, NetworkPlayer hero, float gap, float power)
        {
            Vector3 target = hero != null ? hero.transform.position : _o._match.UnitSpots[foe];
            int damage = Mathf.RoundToInt(War.Damage[(int)type] * power * DifficultyDirector.BotSkill(side));
            if (type == UnitType.Kamikaze)
            {
                if (_o.Time_ < _busy[i]) return;
                _busy[i] = _o.Time_ + 5f;
                Effect(WarFx.Warn, at, at, 26f + 0.07f);
                Later(PendingType.Detonate, 0.7f, side, at, at, 2.6f, damage, i);
                return;
            }
            if (_o.Time_ < _o._nextHit[i] && _o._nextHit[i] - _o.Time_ < 9f) return;
            float wait = 1f;
            switch (type)
            {
                case UnitType.Grenadier: wait = 3f; Lob(side, at, target, 1.1f, 2.2f, damage); break;
                case UnitType.Mortar: wait = 4f; Lob(side, at, target, 1.8f, 2.6f, damage); break;
                case UnitType.Sniper:
                    wait = 3.6f;
                    _busy[i] = _o.Time_ + 1.3f;
                    Effect(WarFx.Aim, at, target);
                    Later(PendingType.Snipe, 1.3f, side, at, target, 1f, damage, i);
                    break;
                case UnitType.Shotgunner:
                    // Perdigones: el blanco y hasta dos mas que esten pegados a el.
                    wait = 1.3f;
                    for (int n = -1; n <= 1; n++) Effect(WarFx.Tracer, at, target + new Vector3(n * 0.8f, 0f, -n * 0.8f), side == PlayerTeam.Red ? 2f : 1f);
                    if (hero != null) { hero.Health.TakeHazard(damage, War.Flat(hero.transform.position - at).normalized); break; }
                    for (int k = 0, extra = 0; k < War.Slots && extra < 2; k++)
                        if (k != foe && _o._match.UnitKinds[k] != 0 && War.SideOf(_o._match.UnitKinds[k]) != side && War.Flat(_o._match.UnitSpots[k] - target).sqrMagnitude < 2.6f) { _o.Combat.Hurt(k, damage, -1, side); extra++; }
                    _o.Combat.Hurt(foe, damage, -1, side);
                    break;
                default:
                    if (type == UnitType.Drone) wait = 0.8f;
                    else if (type == UnitType.Rifleman) wait = 1.2f;
                    if (War.Reach[(int)type] > 2.5f && type != UnitType.Tower) Effect(WarFx.Tracer, at, target, side == PlayerTeam.Red ? 2f : 1f);
                    int level = side == PlayerTeam.Blue ? _o._match.LevelBlue : _o._match.LevelRed;
                    int hit = Mathf.RoundToInt(damage * (1f + 0.15f * (level - 1)));
                    // Pasados los 5 minutos las tropas demuelen cada vez mas rapido, para que la partida termine.
                    if (foe >= 0 && War.IsStructure(War.TypeOf(_o._match.UnitKinds[foe])))
                        hit = Mathf.RoundToInt(hit * (1f + Mathf.Max(0f, _o.Time_ - 300f) / 90f));
                    if (hero != null) hero.Health.TakeHazard(War.Moba && type == UnitType.Tower ? hit * 2 : hit, War.Flat(hero.transform.position - at).normalized);
                    else _o.Combat.Hurt(foe, hit, -1, side);
                    break;
            }
            _o._nextHit[i] = _o.Time_ + wait / power;
        }

        /// <summary>Habilidades con su propio reloj, haya o no alguien a tiro cuerpo a cuerpo.</summary>
        internal void Special(int i, UnitType type, PlayerTeam side, Vector3 at, Vector3? enemy, float distance)
        {
            if (_o.Time_ < _special[i]) return;
            switch (type)
            {
                case UnitType.Hound:
                    if (enemy == null || distance < 2f || distance > 6f) return;
                    _special[i] = _o.Time_ + 4f;
                    _busy[i] = _o.Time_ + 0.9f;
                    Effect(WarFx.Warn, at, enemy.Value, 12f + 0.05f);
                    Later(PendingType.Leap, 0.5f, side, at, enemy.Value, 1.2f, War.Damage[(int)type] * 2, i);
                    break;
                case UnitType.Robot:
                    if (enemy == null || distance > 9f) return;
                    _special[i] = _o.Time_ + 6f;
                    Laser(i, side, at, enemy.Value);
                    break;
                case UnitType.Engineer:
                    _special[i] = _o.Time_ + 5f;
                    if (Mines(side) < 6) _o.Add(UnitType.Mine, side, at);
                    break;
                case UnitType.Carrier:
                    _special[i] = _o.Time_ + 8f;
                    if (_o.Troops(side) < _o._cap) _o.Add(_cycle[i]++ % 2 == 0 ? UnitType.Hound : UnitType.Drone, side, at + new Vector3(-1.5f, 0f, Random.Range(-1f, 1f)));
                    break;
                case UnitType.General:
                    if (enemy == null || distance > 16f) return;
                    bool angry = _o._match.UnitHealth[i] * 2 < War.MaxHealth(_o._match.UnitKinds[i]);
                    _special[i] = _o.Time_ + (angry ? 3f : 4.5f);
                    switch (_cycle[i]++ % 3)
                    {
                        case 0:
                            for (int n = -1; n <= 1; n++) Lob(side, at, enemy.Value + new Vector3(n * 2.6f, 0f, n * n * 1.2f), 1.2f, 2f, 18);
                            break;
                        case 1: Laser(i, side, at, enemy.Value); break;
                        default:
                            if (_o.Troops(side) >= _o._cap) break;
                            _o.Add(UnitType.Rifleman, side, at + new Vector3(0f, 0f, 2.5f));
                            _o.Add(UnitType.Hound, side, at + new Vector3(0f, 0f, -2.5f));
                            break;
                    }
                    break;
            }
        }

        private void Laser(int i, PlayerTeam side, Vector3 at, Vector3 aim)
        {
            Vector3 end = at + War.Flat(aim - at).normalized * 11f;
            _busy[i] = _o.Time_ + 1.1f;
            Effect(WarFx.Charge, at, end);
            Later(PendingType.Laser, 1.1f, side, at, end, 0f, 22, i);
        }
    }
}
