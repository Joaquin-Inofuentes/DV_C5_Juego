using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>Efectos de la horda, el suelo, los sucesos y lo que se recoge.</summary>
    public class HordeEffects
    {
        private readonly FxDirector _o;

        public HordeEffects(FxDirector owner) => _o = owner;

        private readonly int[] _kinds = new int[Zombies.Slots], _health = new int[Zombies.Slots];

        private readonly Vector3[] _spots = new Vector3[Zombies.Slots];

        private readonly int[] _pools = new int[Zombies.Pools], _pickups = new int[Pickups.Slots];

        private readonly Vector3[] _poolSpots = new Vector3[Zombies.Pools];

        private int _mission = -1, _wave = -1;

        internal void Horde()
        {
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _o._match.ZombieKinds[i], health = _o._match.ZombieHealth[i];
                Vector3 at = _o._match.ZombieSpots[i];
                int before = _kinds[i];
                if (kind != before)
                {
                    if (before > 0 && before < Enemies.Count && _o._ready) Death(Enemies.All[before], _spots[i]);
                    if (kind > 0 && kind < Enemies.Count && _o._ready)
                    {
                        Enemy born = Enemies.All[kind];
                        Fx.SpawnDust(at, born.Size);
                        if (born.Boss)
                        {
                            Fx.Text(at + Vector3.up * 5f, "!!", new Color(1f, 0.25f, 0.2f), 2.2f, 2.5f);
                            Fx.Ring(at, new Color(1f, 0.1f, 0.1f), 3f, 1.2f);
                            CameraShake.Trigger(0.8f, 0.4f);
                        }
                    }
                }
                else if (kind > 0 && health < _health[i])
                {
                    Enemy e = Enemies.All[kind];
                    Vector3 chest = at + Vector3.up * 1.7f * e.Size;
                    Fx.Chips(chest, e.Skin, 3);
                    Fx.Flash(chest, new Color(1f, 1f, 1f, 0.8f), 1.2f * e.Size, 0.08f);
                    Fx.Sparks(chest, new Color(1f, 0.95f, 0.6f), 4);
                    Fx.Blood(chest, Random.insideUnitSphere, 0.5f, e.Skin);
                    Fx.Text(chest + Vector3.up + Random.insideUnitSphere * 0.5f, (_health[i] - health).ToString(), _health[i] - health >= 40 ? new Color(1f, 0.8f, 0.2f) : Color.white, _health[i] - health >= 40 ? 1.2f : 0.8f, 0.6f);
                    if (e.Trait == Trait.Armored) Fx.Sparks(chest, new Color(1f, 0.9f, 0.55f), 5);
                }
                else if (kind > 0 && health > _health[i]) Fx.Sparkle(at, new Color(0.3f, 1f, 0.7f), 5);
                _kinds[i] = kind;
                _health[i] = health;
                _spots[i] = at;
            }
        }

        private static void Death(Enemy e, Vector3 at)
        {
            Vector3 chest = at + Vector3.up * 1.4f * e.Size;
            Fx.Gibs(chest, e.Skin, e.Size);
            Fx.Gibs(chest + Vector3.up * 0.4f, e.Skin * 0.7f, e.Size * 0.8f);
            Fx.Blood(chest, Vector3.up, 1.6f, new Color(0.45f, 0.02f, 0.03f));
            Fx.Ring(at, new Color(e.Skin.r, e.Skin.g, e.Skin.b, 0.8f), 1.1f * e.Size, 0.45f);
            Fx.Flash(chest, new Color(1f, 0.95f, 0.8f), 2.2f * e.Size, 0.12f);
            Fx.Puff(chest, new Color(e.Skin.r, e.Skin.g, e.Skin.b, 0.55f), 1.5f * e.Size, 0.7f);
            switch (e.Trait)
            {
                case Trait.Bloat:
                    Fx.Blood(chest, Vector3.up, 3f, new Color(0.45f, 0.7f, 0.1f));
                    for (int i = 0; i < 8; i++) Fx.Puff(chest + Random.insideUnitSphere * 2f, new Color(0.5f, 0.75f, 0.15f, 0.7f), 1.4f, 1.2f);
                    break;
                case Trait.Bomber: Fx.Explosion(at, 3f); break;
                case Trait.Burn: for (int i = 0; i < 10; i++) Fx.Flame(at + Random.insideUnitSphere, 0.9f); break;
                case Trait.Blink: Fx.Sparkle(at, new Color(0.4f, 0.6f, 1f)); break;
            }
            if (!e.Boss) return;
            Fx.Explosion(at, 5f);
            for (int i = 0; i < 6; i++) Fx.Firework(chest + Random.insideUnitSphere * 4f);
            CameraShake.Trigger(1f, 0.8f);
        }

        /// <summary>Lo que hay en el piso respira: burbujas, llamas, avisos.</summary>
        internal void Ground()
        {
            bool beat = Time.time >= _o._poolAt;
            if (beat) _o._poolAt = Time.time + 0.09f;
            for (int i = 0; i < Zombies.Pools; i++)
            {
                int kind = _o._match.PoolKinds[i];
                Vector3 at = _o._match.PoolSpots[i];
                if (kind != _pools[i])
                {
                    var old = (PoolKind)_pools[i];
                    if (_o._ready && old == PoolKind.Warning) Fx.Explosion(_poolSpots[i], 2.4f);
                    if (_o._ready && (old == PoolKind.Ink || old == PoolKind.Stun)) { Color wet = old == PoolKind.Ink ? new Color(0.55f, 0.15f, 0.85f) : new Color(0.3f, 0.9f, 1f); Fx.Sparks(_poolSpots[i] + Vector3.up * 0.5f, wet, 30); Fx.Ring(_poolSpots[i], wet, 2.2f, 0.4f); }
                    if (_o._ready && (kind == (int)PoolKind.Flames || kind == (int)PoolKind.Fire)) { Fx.Flash(at + Vector3.up, new Color(1f, 0.6f, 0.2f), 6f, 0.2f); Fx.Sparks(at + Vector3.up, new Color(1f, 0.7f, 0.2f), 20); }
                    _pools[i] = kind;
                }
                _poolSpots[i] = at;
                if (kind == 0 || !beat) continue;
                float radius = Zombies.PoolRadius((PoolKind)kind);
                Vector2 c = Random.insideUnitCircle * radius;
                Vector3 p = at + new Vector3(c.x, 0.2f, c.y);
                switch ((PoolKind)kind)
                {
                    case PoolKind.Acid: Fx.Bubble(p, new Color(0.6f, 0.95f, 0.15f)); break;
                    case PoolKind.Fire:
                    case PoolKind.Flames: Fx.Flame(p, 0.8f); Fx.Flame(at + new Vector3(-c.x, 0.2f, -c.y), 0.6f); break;
                    case PoolKind.Warning: if (Random.value < 0.35f) Fx.Ring(at, new Color(1f, 0.2f, 0.1f, 0.6f), radius * 0.55f, 0.3f); break;
                    case PoolKind.Lure: if (Random.value < 0.4f) Fx.Ring(at, new Color(0.7f, 0.35f, 1f, 0.8f), 1f, 0.6f); Fx.Mote(p, Vector3.up * 3f, new Color(0.8f, 0.5f, 1f), 0.3f, 0.4f); break;
                    case PoolKind.Ink: Fx.Bubble(p, new Color(0.55f, 0.15f, 0.85f)); Fx.Mote(at + Vector3.up * 3f, Vector3.down * 5f, new Color(0.55f, 0.15f, 0.85f), 0.45f, 0.5f); break;
                    case PoolKind.Stun: Fx.Sparks(p, new Color(0.3f, 0.9f, 1f), 3); Fx.Mote(at + Vector3.up * 3f, Vector3.down * 5f, new Color(0.3f, 0.9f, 1f), 0.45f, 0.5f); break;
                    case PoolKind.Web: Fx.Mote(p, Vector3.zero, new Color(0.9f, 0.9f, 0.95f, 0.4f), 0.3f, 0.8f); break;
                }
            }
        }

        internal void Events()
        {
            if (_o._match.MissionDone != _mission)
            {
                if (_mission >= 0 && _o._match.MissionDone > _mission && PlayerRegistry.Local != null)
                {
                    Vector3 at = PlayerRegistry.Local.transform.position;
                    Fx.Sparkle(at, new Color(0.3f, 0.9f, 1f), 40);
                    Fx.Text(at + Vector3.up * 4.5f, "+1", new Color(0.4f, 0.9f, 1f), 1.5f, 1.3f);
                }
                _mission = _o._match.MissionDone;
            }
            if (MatchSetup.Active == Mode.Survival && _o._match.Wave != _wave)
            {
                if (_o._ready && PlayerRegistry.Local != null) Fx.Text(PlayerRegistry.Local.transform.position + Vector3.up * 4.5f, _o._match.Wave.ToString(), new Color(1f, 0.8f, 0.2f), 2f, 1.8f);
                _wave = _o._match.Wave;
            }
            if (_o._match.Refuge && PlayerRegistry.Local != null && Random.value < 0.35f)
            {
                Vector2 c = Random.insideUnitCircle * Zombies.RefugeRadius;
                Fx.Mote(_o._match.RefugeSpot + new Vector3(c.x, 0.2f, c.y), Vector3.up * 1.5f, new Color(0.35f, 1f, 0.55f, 0.8f), 0.3f, 1.2f);
            }
        }

        internal void Loot()
        {
            for (int i = 0; i < Pickups.Slots; i++)
            {
                int kind = _o._match.PickupKinds[i];
                if (kind == _pickups[i]) continue;
                Vector3 at = _o._match.PickupSpots[i];
                if (_o._ready && kind == 0) Fx.Sparkle(at, Pickups.ColorOf((PickupKind)_pickups[i]));
                else if (_o._ready) { Fx.Ring(at, Pickups.ColorOf((PickupKind)kind), 0.8f); Fx.Flash(at + Vector3.up, Pickups.ColorOf((PickupKind)kind), 2.5f, 0.2f); }
                _pickups[i] = kind;
            }
        }
    }
}
