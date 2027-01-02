using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Lo que queda en el piso, las marcas y las explosiones.</summary>
    public class GroundView
    {
        private readonly ModeView _o;

        public GroundView(ModeView owner) => _o = owner;

        // ---------------------------------------------------------------- suelo y puzzles

        private static readonly Color[] PoolColors = { Color.clear, new Color(0.4f, 0.75f, 0.1f), new Color(0.9f, 0.35f, 0.05f), new Color(1f, 0.6f, 0.1f), new Color(0.95f, 0.15f, 0.1f), new Color(0.6f, 0.3f, 0.9f), new Color(0.75f, 0.75f, 0.8f), new Color(0.35f, 0.45f, 0.2f), new Color(0.45f, 0.1f, 0.7f), new Color(0.15f, 0.75f, 1f), Color.clear, Color.clear, Color.clear };

        public static readonly Color[] CodeColors = { new Color(0.2f, 0.45f, 1f), new Color(1f, 0.2f, 0.15f), new Color(0.2f, 0.85f, 0.3f), new Color(1f, 0.8f, 0.1f) };

        private readonly Transform[] _pools = new Transform[Zombies.Pools];

        private readonly int[] _poolKinds = new int[Zombies.Pools];

        private Transform _ping;

        private int _pings, _blasts;

        private float _pingUntil;

        /// <summary>El charco de acido llega volando desde la boca del que escupio.</summary>
        private void Glob(Vector3 at)
        {
            float best = 16f * 16f;
            Vector3? mouth = null;
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _o._match.ZombieKinds[i];
                if (kind <= 0 || kind >= Enemies.Count || (Enemies.All[kind].Trait != Trait.Spit && Enemies.All[kind].Trait != Trait.Ink && Enemies.All[kind].Trait != Trait.Shock)) continue;
                float d = (_o._match.ZombieSpots[i] - at).sqrMagnitude;
                if (d < best) { best = d; mouth = _o._match.ZombieSpots[i] + Vector3.up * 2.2f * Enemies.All[kind].Size; }
            }
            if (mouth.HasValue) Gore.Spit(mouth.Value, at, new Color(0.45f, 0.95f, 0.15f));
        }

        internal void Ground()
        {
            for (int i = 0; i < Zombies.Pools; i++)
            {
                int kind = _o._match.PoolKinds[i];
                if (kind != _poolKinds[i])
                {
                    if (_pools[i] != null) Object.Destroy(_pools[i].gameObject);
                    _pools[i] = null;
                    _poolKinds[i] = kind;
                    if (kind > 0 && kind < (int)PoolKind.Bear)   // las trampas y la torreta las dibuja DefenseView
                    {
                        _pools[i] = _o.Disc("Pool " + i, Zombies.PoolRadius((PoolKind)kind), 0.07f + i * 0.003f, PoolColors[kind]);
                        _pools[i].position = _o._match.PoolSpots[i];
                        if (kind == (int)PoolKind.Acid) Glob(_o._match.PoolSpots[i]);
                    }
                }
                if (_pools[i] == null) continue;
                _pools[i].position = _o._match.PoolSpots[i];
                float beat = kind >= (int)PoolKind.Ink || kind == (int)PoolKind.Warning || kind == (int)PoolKind.Lure ? 14f : 5f;
                _pools[i].localScale = Vector3.one * (0.92f + Mathf.Sin(Time.time * beat + i) * 0.08f);
            }

            if (_o._match.BlastCount != _blasts)
            {
                _blasts = _o._match.BlastCount;
                MapDirector.Explode(_o._match.BlastSpot, 4f);
            }

            // Marca compartida: la ve todo el equipo.
            if (_o._match.PingCount != _pings)
            {
                _pings = _o._match.PingCount;
                _pingUntil = Time.time + 5f;
                if (_ping == null)
                    _ping = new MeshKit().Box(new Vector3(0f, 4.6f, 0f), new Vector3(0.5f, 1.4f, 0.5f), Color.white)
                        .Box(new Vector3(0f, 3.5f, 0f), new Vector3(0.5f, 0.5f, 0.5f), Color.white)
                        .Build("Ping", _o.transform, MeshKit.Glow(new Color(1f, 0.9f, 0.2f))).transform;
            }
            if (_ping == null) return;
            _ping.gameObject.SetActive(Time.time < _pingUntil);
            _ping.position = _o._match.PingSpot + Vector3.up * Mathf.Sin(Time.time * 6f) * 0.25f;
        }
    }
}
