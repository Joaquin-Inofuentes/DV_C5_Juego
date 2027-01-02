using System.Collections.Generic;
using Redes.Art;
using Redes.Combat;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Maps
{
    /// <summary>
    /// Objetos del escenario: cajas, macetas, globos y faroles que se rompen (el anfitrion decide y la red replica
    /// un bit por objeto), honguitos de goma, arbustos que se mecen y pelotas que se patean. La semilla es el mapa,
    /// asi todos los equipos ponen exactamente lo mismo.
    /// </summary>
    public static class MapProps
    {
        private static readonly Vector2[] Keep =
        {
            new Vector2(-17f, -12f), new Vector2(17f, 12f), new Vector2(-17f, 12f), new Vector2(17f, -12f),
            new Vector2(-18.5f, 0f), new Vector2(18.5f, 0f), new Vector2(-6f, -13f), new Vector2(6f, 13f),
            new Vector2(0f, 0f), new Vector2(0f, 10f), new Vector2(0f, -10f), new Vector2(-14f, 0f), new Vector2(14f, 0f)
        };

        public static void Build(MapDirector director, Vector3 center, List<MapProp> breakables)
        {
            int id = (int)director.Id;
            var random = new System.Random(id * 101 + 7);
            var taken = new List<Vector2>();
            Physics.SyncTransforms();

            bool Spot(out Vector3 at, float room)
            {
                for (int i = 0; i < 40; i++)
                {
                    // En la ciudad la mitad de abajo es la calle: los objetos quedan en la vereda y el parque.
                    var p = new Vector2(random.Next(-190, 191) / 10f, random.Next(id == 0 ? -10 : -140, 141) / 10f);
                    bool free = !Physics.CheckSphere(center + new Vector3(p.x, 1.4f, p.y), room, 1 << 6, QueryTriggerInteraction.Ignore);
                    foreach (Vector2 k in Keep) if ((k - p).sqrMagnitude < 9f) free = false;
                    foreach (Vector2 k in taken) if ((k - p).sqrMagnitude < 6f) free = false;
                    if (!free) continue;
                    taken.Add(p);
                    at = center + new Vector3(p.x, 0f, p.y);
                    return true;
                }
                at = default;
                return false;
            }

            GameObject Make(MeshKit kit, string name, Vector3 at, float yaw)
            {
                GameObject go = kit.Build(name, director.transform);
                if (name != "Bush") go.GetComponent<MeshRenderer>().sharedMaterials = MeshKit.Outlined;   // lo que se rompe o se patea
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                return go;
            }

            void Solid(GameObject go, float radius, float height, bool block)
            {
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.radius = radius;
                capsule.height = height;
                capsule.center = new Vector3(0f, height / 2f, 0f);
                if (block) go.layer = 6;
            }

            void Breakable(GameObject go, MapProp.Sort sort, int health)
            {
                if (breakables.Count >= 64) return;
                var prop = go.AddComponent<MapProp>();
                prop.Index = breakables.Count;
                prop.Kind = sort;
                prop.Health = prop.FullHealth = health;
                go.AddComponent<Wobble>();
                breakables.Add(prop);
            }

            bool night = MapCatalog.IsNight(id);
            // Destruibles: aqui solo cuantos, donde y con que reglas; como se ven lo dice PropCatalog (se puede cambiar).
            void Scatter(MapProp.Sort sort, int count, float room, float radius, float height, bool block, int health)
            {
                for (int i = 0; i < count; i++)
                {
                    if (!Spot(out Vector3 at, room)) continue;
                    int pick = i + id * 3;
                    Props.PropSkin skin = Props.PropCatalog.Pick(sort, pick);
                    var k = new MeshKit();
                    skin.Build(k, pick);
                    GameObject go = Make(k, sort.ToString(), at, sort == MapProp.Sort.Crate ? random.Next(0, 90) : i * 60);
                    Solid(go, radius, height, block);
                    Breakable(go, sort, health);
                    skin.Dress(go, pick);
                    if (sort != MapProp.Sort.Lamp) continue;
                    new MeshKit().Round(new Vector3(0f, 2.75f, 0f), new Vector3(0.6f, 0.4f, 0.6f), Pastel.White, 0.16f)
                        .Build("Bulb", go.transform, MeshKit.Glow(night ? new Color(1f, 0.85f, 0.5f) : new Color(0.55f, 0.45f, 0.2f)));
                    LightRig rig = director.GetComponent<LightRig>();
                    if (rig != null) rig.AddLamp(go.transform);
                }
            }
            Scatter(MapProp.Sort.Tower, 3, 1.5f, 0.55f, 3.7f, true, 90);   // primero: son las que mas lugar necesitan
            Scatter(MapProp.Sort.Crate, 7, 1.1f, 0.62f, 1.6f, true, 60);
            Scatter(MapProp.Sort.Pot, 6, 0.8f, 0.45f, 1.4f, false, 20);
            Scatter(MapProp.Sort.Balloon, 6, 0.8f, 0.5f, 2.8f, false, 1);
            Scatter(MapProp.Sort.Lamp, night ? 8 : 4, 0.8f, 0.3f, 3f, true, 30);
            for (int i = 0; i < 4; i++)   // honguitos de goma: rebotan al recibir un golpe
            {
                if (!Spot(out Vector3 at, 1.2f)) continue;
                var k = new MeshKit();
                k.Tube(Vector3.zero, new Vector3(0f, 0.9f, 0f), 0.42f, 0.3f, Pastel.Cream, 10);
                k.Ball(new Vector3(0f, 0.85f, 0f), new Vector3(0.95f, 0.72f, 0.95f), i % 2 == 0 ? Pastel.Coral : Pastel.Lavender, 0f, 12, 5);
                for (int f = 0; f < 5; f++)
                    k.Ball(new Vector3(Mathf.Cos(f * 1.257f) * 0.52f, 1.42f, Mathf.Sin(f * 1.257f) * 0.52f), new Vector3(0.17f, 0.08f, 0.17f), Pastel.Snow);
                GameObject go = Make(k, "Jelly", at, i * 40);
                Solid(go, 0.6f, 1.6f, true);
                Breakable(go, MapProp.Sort.Pot, 60);
            }
            for (int i = 0; i < 12; i++)   // arbustos y matas: se mecen, no tapan el paso
            {
                if (!Spot(out Vector3 at, 0.8f)) continue;
                var k = new MeshKit();
                int leaf = i % 3 == 0 ? Pastel.Mint : i % 3 == 1 ? Pastel.Leaf : Pastel.Lime;
                k.Ball(new Vector3(0f, 0.25f, 0f), new Vector3(0.5f, 0.45f, 0.5f), leaf);
                k.Ball(new Vector3(0.4f, 0.15f, 0.15f), new Vector3(0.32f, 0.3f, 0.32f), leaf);
                k.Ball(new Vector3(-0.35f, 0.12f, -0.2f), new Vector3(0.28f, 0.26f, 0.28f), leaf);
                if (i % 2 == 0) k.Ball(new Vector3(0.1f, 0.7f, -0.1f), Vector3.one * 0.12f, Pastel.Pink);
                GameObject go = Make(k, "Bush", at, i * 33);
                Breakable(go, MapProp.Sort.Pot, 10);
                Wobble sway = go.GetComponent<Wobble>();
                (sway != null ? sway : go.AddComponent<Wobble>()).Sway = 3f;
            }
            for (int i = 0; i < 4; i++)   // pelotas de playa
            {
                if (!Spot(out Vector3 at, 0.8f)) continue;
                var k = new MeshKit();
                k.Ball(Vector3.zero, Vector3.one * 0.55f, new[] { Pastel.Pink, Pastel.Sky, Pastel.Lemon, Pastel.Mint, Pastel.Lavender, Pastel.Orange }[(i * 2 + 1) % 6], -1f, 12, 8);
                k.Ball(new Vector3(0f, 0.04f, 0f), new Vector3(0.57f, 0.14f, 0.57f), Pastel.Snow, -1f, 12, 4);
                GameObject go = Make(k, "Ball", at + Vector3.up * 0.55f, 0f);
                go.AddComponent<KickBall>().Radius = 0.55f;
            }
        }
    }

    /// <summary>Un objeto rompible del mapa.</summary>
    public class MapProp : MonoBehaviour, IDamageable
    {
        public enum Sort { Crate, Pot, Balloon, Lamp, Tower, Wall }
        public int Index, Health, FullHealth;
        public Sort Kind;
        public bool IsAlive { get; private set; } = true;

        public void TakeDamage(int amount, int attackerSeat)
        {
            if (!IsAlive) return;
            Health -= amount;
            if (Kind == Sort.Tower) MapDirector.Instance?.Zap(this);
            if (Health <= 0) MapDirector.Instance?.Damage.BreakProp(Index);
        }

        public void Show(bool alive)
        {
            if (alive == IsAlive) return;
            IsAlive = alive;
            Health = FullHealth;
            if (!alive)
            {
                FractureBuilder.Shatter(gameObject, transform.position);
                Redes.Core.GameBus.Emit(new Redes.Core.FxRequested(Redes.Core.FxKind.Debris, transform.position + Vector3.up));
                Wobble.HitAround(transform.position, 3f, 0.6f);
            }
            gameObject.SetActive(alive);
            if (alive) GetComponent<Wobble>().Hit(Vector3.right, 1f);   // vuelve con un saltito
        }
    }

    /// <summary>Pelota que se patea al pasar o con una explosion. Es solo de adorno: cada equipo mueve la suya.</summary>
    public class KickBall : MonoBehaviour
    {
        public static readonly List<KickBall> All = new List<KickBall>();
        public float Radius = 0.5f;
        private Vector3 _velocity;
        private static readonly Collider[] Near = new Collider[3];

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Push(Vector3 from, float strength)
        {
            Vector3 away = transform.position - from;
            away.y = 0f;
            _velocity = away.normalized * strength + Vector3.up * strength * 0.6f;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (NetworkPlayer p in PlayerRegistry.All)
            {
                if (p == null) continue;
                Vector3 d = transform.position - p.transform.position;
                if (d.x * d.x + d.z * d.z < 1.3f && d.y < 2.5f) { Push(p.transform.position, 9f); break; }
            }
            if (_velocity.sqrMagnitude < 0.02f && transform.position.y <= Radius + 0.02f) return;

            _velocity.y -= 18f * dt;
            Vector3 next = transform.position + _velocity * dt;
            if (next.y < Radius)
            {
                next.y = Radius;
                _velocity.y = Mathf.Abs(_velocity.y) > 1.5f ? -_velocity.y * 0.7f : 0f;
                _velocity.x *= 0.96f;
                _velocity.z *= 0.96f;
            }
            if (Physics.OverlapSphereNonAlloc(next, Radius, Near, 1 << 6, QueryTriggerInteraction.Ignore) > 0 &&
                (Near[0] is BoxCollider || Near[0] is SphereCollider || Near[0] is CapsuleCollider))
            {
                Vector3 n = next - Near[0].ClosestPoint(next);
                n.y = 0f;
                if (n.sqrMagnitude > 0.0001f) { _velocity = Vector3.Reflect(_velocity, n.normalized) * 0.8f; next = transform.position; }
            }
            transform.Rotate(new Vector3(_velocity.z, 0f, -_velocity.x) * (dt * 100f), Space.World);
            transform.position = next;
        }
    }
}
