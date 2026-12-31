using System.Collections.Generic;
using Redes.Art;
using Redes.Player;
using Redes.Views;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Maps
{
    public enum TrapKind { Slime, Glue, Spikes }

    /// <summary>
    /// Trampas del piso: baba resbaladiza, pegamento que frena y puas que suben cada tanto. Salen del numero del
    /// mapa, asi todos los equipos las tienen en el mismo lugar sin mandar nada.
    /// </summary>
    public class Traps : MonoBehaviour
    {
        private class Trap { public TrapKind Kind; public Vector3 At; public Transform Spikes; public float Phase; }

        public const float Radius = 1.9f;
        private const float SpikeEvery = 3f, SpikeUp = 1f;
        private readonly List<Trap> _traps = new List<Trap>();

        public static Traps Create(MapDirector map, Vector3 center)
        {
            var traps = map.gameObject.AddComponent<Traps>();
            traps.Build((int)map.Id, center);
            return traps;
        }

        private void Build(int id, Vector3 center)
        {
            var random = new System.Random(id * 631 + 17);
            Physics.SyncTransforms();
            TrapKind[] wanted = { TrapKind.Slime, TrapKind.Spikes, TrapKind.Glue, TrapKind.Slime, TrapKind.Spikes, TrapKind.Glue, TrapKind.Slime };
            foreach (TrapKind kind in wanted)
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    float x = random.Next(-160, 161) / 10f * MapDefs.ScaleX, z = random.Next(id == 0 ? -90 : -120, 121) / 10f * MapDefs.ScaleZ;
                    Vector3 at = center + new Vector3(x, 0f, z);
                    if (Mathf.Abs(x) < 4f && Mathf.Abs(z) < 4f) continue;
                    if (Physics.CheckSphere(at + Vector3.up * 1.4f, Radius, 1 << 6, QueryTriggerInteraction.Ignore)) continue;
                    bool free = true;
                    foreach (Trap other in _traps) if ((other.At - at).sqrMagnitude < 30f) free = false;
                    foreach (Vector3 spawn in MapDefs.SpawnPoints((MapId)id)) if ((spawn - at).sqrMagnitude < 16f) free = false;
                    if (!free) continue;
                    _traps.Add(Make(kind, at, (float)random.NextDouble() * SpikeEvery));
                    break;
                }
        }

        private Trap Make(TrapKind kind, Vector3 at, float phase)
        {
            var trap = new Trap { Kind = kind, At = at, Phase = phase };
            // Colores vivos y sin sombreado: una trampa se tiene que ver venir.
            void Flat(Color color, System.Action<MeshKit> shape)
            {
                var kit = new MeshKit();
                shape(kit);
                kit.Build("Trap " + kind, transform, MeshKit.Glow(color)).transform.position = at;
            }
            if (kind == TrapKind.Slime)
            {
                Flat(new Color(0.05f, 0.75f, 0.65f), k => k.Cylinder(Vector3.zero, Radius, 0.05f, Color.white, 18));
                Flat(new Color(0.75f, 1f, 0.95f), k => k.Cylinder(new Vector3(0.5f, 0.02f, 0.4f), 0.5f, 0.05f, Color.white, 10).Cylinder(new Vector3(-0.6f, 0.02f, -0.3f), 0.3f, 0.05f, Color.white, 8));
            }
            else if (kind == TrapKind.Glue)
            {
                Flat(new Color(0.42f, 0.22f, 0.02f), k => k.Cylinder(Vector3.zero, Radius, 0.05f, Color.white, 14));
                Flat(new Color(0.85f, 0.55f, 0.08f), k =>
                {
                    for (int i = 0; i < 7; i++) k.Cylinder(new Vector3(Mathf.Cos(i * 2.4f) * i * 0.22f, 0.02f, Mathf.Sin(i * 2.4f) * i * 0.22f), 0.28f, 0.07f, Color.white, 8);
                });
            }
            else
            {
                Flat(new Color(0.85f, 0.1f, 0.08f), k => k.Box(new Vector3(0f, 0.03f, 0f), new Vector3(Radius * 1.7f, 0.06f, Radius * 1.7f), Color.white));
                Flat(new Color(0.16f, 0.17f, 0.22f), k => k.Box(new Vector3(0f, 0.065f, 0f), new Vector3(Radius * 1.45f, 0.02f, Radius * 1.45f), Color.white));
                var spikes = new MeshKit();
                for (int x = -2; x <= 2; x++)
                    for (int z = -2; z <= 2; z++)
                        spikes.Tube(new Vector3(x * 0.6f, 0f, z * 0.6f), new Vector3(x * 0.6f, 0.9f, z * 0.6f), 0.13f, 0.01f, Pastel.Snow, 6);
                trap.Spikes = spikes.Build("Spikes", transform).transform;
                trap.Spikes.position = at;
            }
            return trap;
        }

        private static bool Inside(Trap trap, Vector3 position)
        {
            Vector3 d = position - trap.At;
            d.y = 0f;
            return d.sqrMagnitude < Radius * Radius;
        }

        /// <summary>Lo que la trampa le hace al paso (igual en el anfitrion y en quien predice).</summary>
        public Vector3 Slow(Vector3 position, Vector3 current, Vector3 wish, float delta)
        {
            foreach (Trap trap in _traps)
            {
                if (trap.Kind == TrapKind.Spikes || !Inside(trap, position)) continue;
                if (trap.Kind == TrapKind.Glue) return wish * 0.45f;
                current.y = 0f;   // resbala: casi no se puede frenar ni girar
                return Vector3.MoveTowards(current, wish * 1.3f, 7f * delta);
            }
            return wish;
        }

        private bool Up(Trap trap, float time) => Mathf.Repeat(time + trap.Phase, SpikeEvery) < SpikeUp;

        public void HostTick(float time, System.Func<NetworkPlayer, int, Vector3, float, bool> hurt)
        {
            foreach (Trap trap in _traps)
            {
                if (trap.Kind != TrapKind.Spikes || !Up(trap, time)) continue;
                foreach (NetworkPlayer p in PlayerRegistry.All)
                    if (p != null && p.Object != null && p.Object.IsValid && p.Health.IsAlive && Inside(trap, p.transform.position)) hurt(p, 7, Vector3.up, 1f);
            }
        }

        public void Draw(float time)
        {
            foreach (Trap trap in _traps)
            {
                if (trap.Spikes == null) continue;
                float wanted = Up(trap, time) ? 1f : Mathf.Repeat(time + trap.Phase, SpikeEvery) > SpikeEvery - 0.5f ? 0.2f : 0.02f;
                trap.Spikes.localScale = new Vector3(1f, Mathf.MoveTowards(trap.Spikes.localScale.y, wanted, Time.deltaTime * 9f), 1f);
            }
        }
    }
}
