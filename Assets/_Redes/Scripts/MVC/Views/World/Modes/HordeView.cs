using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Como se ven los infectados: cuerpos, barras de vida y caidos.</summary>
    public class HordeView
    {
        private readonly ModeView _o;

        public HordeView(ModeView owner) => _o = owner;

        private static IEnemyAnimator Motion => EnemyAnimators.Current;

        private readonly Transform[] _zombies = new Transform[Zombies.Slots];

        private readonly int[] _kinds = new int[Zombies.Slots], _health = new int[Zombies.Slots];

        private readonly Transform[] _bodies = new Transform[MatchSetup.MaxSoldiers];

        private readonly int[] _bodyKinds = new int[MatchSetup.MaxSoldiers];

        private readonly Redes.Player.NetworkPlayer[] _bodyOwners = new Redes.Player.NetworkPlayer[MatchSetup.MaxSoldiers];

        /// <summary>Al que juega de infectado se le esconde el soldado y se le pone el cuerpo del monstruo.</summary>
        internal void Infected()
        {
            for (int seat = 0; seat < MatchSetup.MaxSoldiers; seat++)
            {
                var p = Redes.Player.PlayerRegistry.BySeat(seat);
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                int kind = p.Infected;
                if (_bodyOwners[seat] == p && _bodyKinds[seat] == kind)
                {
                    if (_bodies[seat] != null) _bodies[seat].gameObject.SetActive(p.Health.IsAlive);
                    continue;
                }
                _bodyOwners[seat] = p;
                _bodyKinds[seat] = kind;
                if (_bodies[seat] != null) Object.Destroy(_bodies[seat].gameObject);
                SoldierAnimators.Of(p.gameObject).Show(kind == 0);
                if (kind == 0) continue;
                var go = new GameObject("Infected body");
                go.transform.SetParent(p.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = EnemyModels.Mesh(kind);
                go.AddComponent<MeshRenderer>().sharedMaterial = Motion.Paint(0f);
                go.transform.localScale = Vector3.one * Enemies.All[kind].Size;
                _bodies[seat] = go.transform;
            }
        }

        private readonly float[] _flash = new float[Zombies.Slots];

        private class Corpse { public Transform Body; public float At; public Quaternion From; public Vector3 Spot; public float Spin; }

        private readonly System.Collections.Generic.List<Corpse> _corpses = new System.Collections.Generic.List<Corpse>();

        private const int MaxCorpses = 16;

        private const float CorpseSeconds = 1.6f;

        /// <summary>El cuerpo que queda: sale despedido, cae girando y se hunde.</summary>
        private void Fall(Transform z)
        {
            if (_corpses.Count >= MaxCorpses) return;
            var go = new GameObject("Corpse");
            go.transform.SetParent(_o.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = z.GetComponent<MeshFilter>().sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MeshKit.Solid;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = z.localScale;
            go.transform.SetPositionAndRotation(z.position, z.rotation);
            _corpses.Add(new Corpse { Body = go.transform, At = Time.time, From = z.rotation, Spot = z.position, Spin = Random.Range(-160f, 160f) });
        }

        private void Corpses()
        {
            for (int i = _corpses.Count - 1; i >= 0; i--)
            {
                Corpse c = _corpses[i];
                float t = (Time.time - c.At) / CorpseSeconds;
                if (t >= 1f) { Object.Destroy(c.Body.gameObject); _corpses.RemoveAt(i); continue; }
                Motion.Die(c.Body, c.Spot, c.From, c.Spin, t);
            }
        }

        private readonly Transform[] _lives = new Transform[Zombies.Slots];

        private readonly int[] _full = new int[Zombies.Slots];

        /// <summary>Barra de vida finita sobre cada enemigo herido.</summary>
        private void Life(int i, Vector3 at, Enemy type, bool hidden)
        {
            float part = Mathf.Clamp01((float)_o._match.ZombieHealth[i] / _full[i]);
            bool show = part < 1f && !hidden && !type.Boss;
            if (_lives[i] == null)
            {
                if (!show) return;
                _lives[i] = new MeshKit().Box(Vector3.zero, new Vector3(1f, 0.05f, 0.09f), Color.white).Build("Life", _o.transform, MeshKit.Glow(new Color(1f, 0.3f, 0.2f))).transform;
            }
            _lives[i].gameObject.SetActive(show);
            float full = 1.4f * type.Size;
            _lives[i].position = at + new Vector3(-full * (1f - part) / 2f, 2.9f * type.Size, 0f);
            _lives[i].localScale = new Vector3(full * part, 1f, 1f);
        }

        internal void Horde()
        {
            Corpses();
            for (int i = 0; i < Zombies.Slots; i++)
            {
                int kind = _o._match.ZombieKinds[i];
                Transform z = _zombies[i];
                if (kind == 0)
                {
                    if (z != null && z.gameObject.activeSelf)
                    {
                        VFXManager.Instance?.PlayBlood(z.position + Vector3.up * 1.6f, Vector3.up, 1.5f);
                        Fall(z);
                        int was = _kinds[i];
                        if (was > 0 && was < Enemies.Count && was != Enemies.Nest) Gore.Burst(z.position, Enemies.All[was].Skin, Enemies.All[was].Size);
                        z.gameObject.SetActive(false);
                    }
                    if (_lives[i] != null) _lives[i].gameObject.SetActive(false);
                    _kinds[i] = 0;
                    continue;
                }

                Vector3 at = _o._match.ZombieSpots[i];
                if (z == null)
                {
                    var go = new GameObject("Zombie " + i);
                    go.transform.SetParent(_o.transform, false);
                    go.AddComponent<MeshFilter>();
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = Motion.Paint(0f);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    ZombieTarget.Attach(go, i);
                    _zombies[i] = z = go.transform;
                    _kinds[i] = 0;
                }
                if (kind >= Enemies.Count) continue;
                Enemy type = Enemies.All[kind];
                if (_kinds[i] != kind)
                {
                    _kinds[i] = kind;
                    _health[i] = _full[i] = Mathf.Max(1, _o._match.ZombieHealth[i]);
                    z.GetComponent<MeshFilter>().sharedMesh = EnemyModels.Mesh(kind);
                    z.localScale = Vector3.one * type.Size;
                    ZombieTarget.Fit(z, type);
                    z.gameObject.SetActive(true);
                    z.position = at;
                }

                if (kind == Enemies.Nest)
                {
                    Motion.Pulse(z, type.Size, i);
                    if (_o._match.ZombieHealth[i] < _health[i]) VFXManager.Instance?.PlayBlood(at + Vector3.up * 1.6f, Vector3.up, 0.7f);
                    _health[i] = _o._match.ZombieHealth[i];
                    continue;
                }

                Vector3 move = at - z.position;
                move.y = 0f;
                var shown = z.GetComponent<MeshRenderer>();
                bool hidden = type.Trait == Trait.Stalker && Redes.Player.PlayerRegistry.Local != null && (Redes.Player.PlayerRegistry.Local.transform.position - at).sqrMagnitude > Enemies.StalkerSightSqr;
                if (shown.enabled == hidden) shown.enabled = !hidden;
                Motion.Walk(z, move, at, type.Size, i, _flash[i] - Time.time);
                if (_o._match.ZombieHealth[i] < _health[i])
                {
                    VFXManager.Instance?.PlayHit(at + Vector3.up * 2f, Quaternion.identity);
                    _flash[i] = Time.time + EnemyAnimators.HitSeconds;
                }
                Life(i, at, type, hidden);
                Material wanted = Motion.Paint(_flash[i] - Time.time);
                if (shown.sharedMaterial != wanted) shown.sharedMaterial = wanted;
                _health[i] = _o._match.ZombieHealth[i];
            }
        }
    }
}
