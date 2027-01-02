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
    /// <summary>Los agarres: quien tiene atrapado a quien y como se suelta.</summary>
    public class HordeGrabs
    {
        private readonly Zombies _o;

        public HordeGrabs(Zombies owner) => _o = owner;

        private readonly float[] _heldFor = new float[Zombies.Slots];

        /// <summary>Alguien lo agarro: queda fuera de combate hasta que lo suelten.</summary>
        /// <summary>Toques que hacen falta para sacarse un perro de encima.</summary>
        public const int MashNeeded = 8;

        private readonly System.Collections.Generic.Dictionary<NetworkPlayer, float> _freeUntil = new System.Collections.Generic.Dictionary<NetworkPlayer, float>();

        internal void Grab(int i, NetworkPlayer p)
        {
            if (p.HeldBy != 0) return;
            // Recien soltado tiene un respiro: si no, lo encadenaban sin dejarlo jugar.
            if (_freeUntil.TryGetValue(p, out float until) && _o._match.Elapsed < until) return;
            p.Escape = 0;
            p.HeldBy = i + 1;
            p.Pull = Vector3.zero;
            _o._victim[i] = p;
            _o._hurtWhileHolding[i] = 0;
            _heldFor[i] = 0f;
            _o.Say(4);
        }

        internal void Release(int i, float stun)
        {
            NetworkPlayer p = _o._victim[i];
            _o._victim[i] = null;
            if (p != null && p.IsSpawned && p.HeldBy == i + 1) { p.HeldBy = 0; p.Pull = Vector3.zero; _freeUntil[p] = _o._match.Elapsed + 3.5f; }
            _o._stun[i] = _o._match.Elapsed + stun;
            _o._ready[i] = _o._match.Elapsed + stun + 4f;
        }

        internal void Holding(int i, Enemy e, float time, Vector3 at)
        {
            NetworkPlayer p = _o._victim[i];
            if (p == null || !p.IsSpawned || !p.Health.IsAlive || p.HeldBy != i + 1) { Release(i, 1f); return; }
            _heldFor[i] += _o._match.Runner.DeltaTime;
            if (p.Escape >= MashNeeded)   // se sacudio solo: y todo alrededor explota
            {
                Release(i, 2.5f);
                Vector3 center = p.transform.position;
                for (int k = 0; k < Zombies.Slots; k++)
                    if (_o._match.ZombieKinds[k] > 0 && (_o._match.ZombieSpots[k] - center).sqrMagnitude < 4.5f * 4.5f) _o.Damage(k, 120, p.Seat, false);
                return;
            }
            // Solo se suelta despues de un rato; si no, hace falta un companero.
            bool alone = ChapterMechanics.Standing <= 1;
            if (e.Trait == Trait.Bite)
            {
                // El perro clava los dientes: no se puede caminar hasta sacudirselo (o hasta que se canse).
                if (_heldFor[i] >= 10f) { Release(i, 2.5f); return; }
                p.Pull = Vector3.zero;
                _o._match.ZombieSpots.Set(i, Zombies.Flat(p.transform.position + p.transform.forward * 0.8f));
                if (time < _o._nextHit[i]) return;
                _o._nextHit[i] = time + 1f;
                _o.Floor.Hurt(p, Mathf.Max(1, _o.Behaviour.Blow(e) / 2), Vector3.up);
                return;
            }
            if (e.Trait == Trait.Lasso)
            {
                // Atrapado por el lazo: hay que forcejear (si no, suelta a los nueve segundos), arrastrado hacia el lazador.
                if (_heldFor[i] >= 9f) { Release(i, 2f); return; }
                p.Pull = Zombies.Flat(at - p.transform.position).magnitude > 2f ? Zombies.Flat(at - p.transform.position).normalized * 2.2f : Vector3.zero;
                if (time < _o._nextHit[i]) return;
                _o._nextHit[i] = time + 1f;
                _o.Floor.Hurt(p, Mathf.Max(1, _o.Behaviour.Blow(e) / 2), Vector3.up);
                return;
            }
            float free = alone ? 9f : float.MaxValue;
            if (_heldFor[i] >= free) { Release(i, 2.5f); return; }

            if (e.Trait == Trait.Tongue) p.Pull = Zombies.Flat(at - p.transform.position).magnitude > 1.8f ? Zombies.Flat(at - p.transform.position).normalized * 3f : Vector3.zero;
            else if (e.Trait == Trait.Ride)
            {
                p.Pull = Quaternion.Euler(0f, i * 67f + time * 40f, 0f) * Vector3.forward * 3f;
                _o._match.ZombieSpots.Set(i, Zombies.Flat(p.transform.position));
            }
            if (time < _o._nextHit[i]) return;
            _o._nextHit[i] = time + 1f;
            _o.Floor.Hurt(p, Mathf.Max(1, _o.Behaviour.Blow(e)), Vector3.up);
        }

        /// <summary>Agarrado y solo: apretar empujar varias veces tambien zafa.</summary>
        public void Struggle(NetworkPlayer p)
        {
            if (p.HeldBy < 0) return;   // lo tiene otro jugador: hay que golpearlo
            int i = p.HeldBy - 1;
            if (i < 0 || i >= Zombies.Slots || _o._victim[i] != p) { p.HeldBy = 0; return; }
            p.Escape++;
        }

        /// <summary>Disparar (o tocar) mientras un perro muerde tambien cuenta como sacudon.</summary>
        public void Mash(NetworkPlayer p)
        {
            int i = p.HeldBy - 1;
            if (i >= 0 && i < Zombies.Slots && _o._victim[i] == p) p.Escape++;
        }
    }
}
