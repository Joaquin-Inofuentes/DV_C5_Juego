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
    /// <summary>Por donde y cual infectado aparece.</summary>
    public class HordeSpawner
    {
        private readonly Zombies _o;

        public HordeSpawner(Zombies owner) => _o = owner;

        private int BossKind => _o._chapter != null ? _o._chapter.Boss : (Mathf.Max(0, _o._match.Wave / 5 - 1) % 4) switch { 1 => Enemies.Matriarch, 2 => Enemies.Warden, 3 => Enemies.AshKing, _ => Enemies.Zero };

        // ---------------------------------------------------------------- apariciones

        private int Roll(int specialsAlive)
        {
            int tier = _o.Tier;
            float r = Random.value;
            if (Zombies.Versus) return r > 0.75f ? Enemies.Runner : Enemies.Walker;
            bool allowSpecial = _o._match.Elapsed >= _o._nextSpecial && specialsAlive < 2 + _o.Size / 2 && _o._stress < 75f;
            if (allowSpecial && r < Mathf.Min(0.24f + tier * 0.05f, 0.6f))
            {
                int picked = 0, seen = 0;
                // Varias veces sale uno de los que atacan de lejos: escupen o atrapan y obligan a moverse.
                bool ranged = Random.value < 0.4f;
                for (int k = Enemies.Crawler + 1; k < Enemies.Count; k++)
                {
                    Enemy e = Enemies.All[k];
                    if (e.Boss || e.Tier > tier + 2) continue;
                    if (ranged && e.Trait != Trait.Ink && e.Trait != Trait.Shock && e.Trait != Trait.Spit && e.Trait != Trait.Tongue && e.Trait != Trait.Lasso && e.Trait != Trait.Web) continue;
                    if (Random.Range(0, ++seen) == 0) picked = k;
                }
                if (picked != 0)
                {
                    _o._nextSpecial = _o._match.Elapsed + Mathf.Max(2.5f, 8f - tier);
                    return picked;
                }
            }
            if (_o._match.Elapsed >= _o._nextSpecial && specialsAlive < 2 + _o.Size / 2 && Random.value < 0.07f) { _o._nextSpecial = _o._match.Elapsed + 6f; return Random.value < 0.5f ? Enemies.Blinder : Enemies.Freezer; }
            if (tier >= 3 && r > 0.92f) return Enemies.Brute;
            if (tier >= 2 && r > 0.68f) return Enemies.Runner;
            if (r > 0.56f) return Enemies.Crawler;
            // La tropa comun tambien viene variada.
            int form = Random.Range(0, 6);
            return form < 2 ? Enemies.Walker : Enemies.Common + form - 2;
        }

        internal bool Spawn(int specialsAlive)
        {
            if (FreeSlot() < 0 || !TryEntrance(out Vector3 at)) return false;
            int kind;
            if (_o._bosses > 0 && (_o._queue <= 6 || _o._chapter != null)) { _o._bosses--; kind = BossKind; }
            else if (_o._extra.Count > 0) kind = _o._extra.Dequeue();
            else if (_o._queue > 0) { _o._queue--; kind = Roll(specialsAlive); }
            else return false;
            // Cazando brutos: cada tanto entra otro mientras falten.
            if (_o._chapter != null && _o._chapter.Goal == Goal.Hunt && kind != Enemies.Brute && Random.value < 0.12f && !Has(Enemies.Brute)) kind = Enemies.Brute;
            // Para probar un enemigo: -zombi=N (o ?zombi=N) hace que todos salgan de ese tipo.
            if (int.TryParse(Redes.Core.RedesLog.ReadArgument("-zombi"), out int forced) && forced > 0 && forced < Enemies.Count) kind = forced;
            Place(kind, at);
            return true;
        }

        private int FreeSlot()
        {
            for (int i = 0; i < Zombies.Slots; i++) if (_o._match.ZombieKinds[i] == 0) return i;
            return -1;
        }

        internal void Place(int kind, Vector3 at)
        {
            int slot = FreeSlot();
            if (slot < 0) return;
            _o._ready[slot] = _o._match.Elapsed + 1.5f;
            _o._stun[slot] = 0f;
            _o._rush[slot] = 0f;
            _o._victim[slot] = null;
            _o._awake[slot] = false;
            _o._match.ZombieSpots.Set(slot, Zombies.Flat(at));
            _o._match.ZombieHealth.Set(slot, _o.SpawnHealth(kind));
            _o._match.ZombieKinds.Set(slot, kind);
        }

        private bool Has(int kind)
        {
            for (int i = 0; i < Zombies.Slots; i++) if (_o._match.ZombieKinds[i] == kind) return true;
            return false;
        }

        /// <summary>Entran por las puertas del mapa, preferentemente una que no tenga a nadie encima.</summary>
        public bool TryEntrance(out Vector3 spot)
        {
            Vector3[] doors = Entrances.Of(MapDefs.Active);
            Vector3 center = MapDefs.Center(MapDefs.Active), farthest = default;
            float best = 4f;
            int first = Random.Range(0, doors.Length);
            for (int i = 0; i < doors.Length; i++)
            {
                Vector3 door = doors[(first + i) % doors.Length], inward = Zombies.Flat(center - door).normalized;
                Vector3 p = door + inward * 0.6f + new Vector3(-inward.z, 0f, inward.x) * Random.Range(-1f, 1f);
                if (Physics.CheckSphere(p + Vector3.up * 1.4f, 0.7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float distance = Zombies.Nearest(p, out float away) != null ? away : 99f;
                if (distance >= 10f) { spot = p; return true; }
                if (distance > best) { best = distance; farthest = p; }
            }
            spot = farthest;
            return best > 4f;
        }
    }
}
