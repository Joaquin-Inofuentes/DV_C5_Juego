using System.Collections.Generic;
using Redes.Core;
using Redes.Photon;
using Redes.Player;
using Redes.Views;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Maps
{
    /// <summary>
    /// Arma el mapa de la partida y mueve sus peligros. Todo lo que se mueve depende solo del tiempo de partida
    /// (que ya esta replicado), asi cada equipo lo dibuja igual sin mandar nada; el dano lo aplica solo el host.
    /// </summary>
    public class MapDirector : MonoBehaviour
    {
        private const float TrainPeriod = 14f, TrainWarning = 2.5f, TrainSpeed = 34f, TrainLength = 27f;
        private const float GeyserPeriod = 7f, GeyserWarning = 1.6f, GeyserBurst = 1.2f, GeyserRadius = 2.2f;
        private const float WindPeriod = 12f, WindSeconds = 4f, WindSpeed = 3.2f;
        private const float BarrelRespawn = 12f, BarrelBlast = 3.6f;
        private const float LaserLength = 9.5f;

        public static MapDirector Instance { get; private set; }

        public MapId Id { get; private set; }
        public MatchNetworkController Match => _match;
        public Weather Weather { get; private set; }
        public Traps Traps { get; private set; }
        private readonly List<Transform> _lavaMeshes = new List<Transform>();
        private float _nextShake;
        public bool Slippery => Id == MapId.FrozenLake || MapCatalog.HazardOf((int)Id) == MapHazard.Ice;
        private bool Windy => Id == MapId.FrozenLake || MapCatalog.HazardOf((int)Id) == MapHazard.Blizzard;

        private MatchNetworkController _match;
        private Vector3 _center;
        private Transform _train;
        private readonly List<GameObject> _warnings = new List<GameObject>();
        private readonly List<ExplosiveBarrel> _barrels = new List<ExplosiveBarrel>();
        private readonly List<float> _barrelBack = new List<float>();
        private readonly List<int> _detonations = new List<int>();
        private readonly List<Rect> _lava = new List<Rect>();
        private readonly List<Vector2> _geysers = new List<Vector2>();
        private readonly List<Transform> _geyserRings = new List<Transform>(), _geyserColumns = new List<Transform>();
        private readonly List<Transform> _lasers = new List<Transform>();
        private int _shownBarrels;
        private readonly List<MapProp> _props = new List<MapProp>();
        private readonly List<float> _propBack = new List<float>();
        private readonly List<int> _breaks = new List<int>();
        private long _shownProps;
        private const float PropRespawn = 25f;
        private bool _drawn, _breakable;
        private const int MaxWalls = 18;   // los objetos rompibles viajan como bits de un long (64)
        private readonly Dictionary<NetworkPlayer, float> _immuneUntil = new Dictionary<NetworkPlayer, float>();
        private static AudioClip _boom;

        public static void Create(MatchNetworkController match, MapId id)
        {
            if (Instance != null) Destroy(Instance.gameObject);
            MapDefs.Active = id;
            var go = new GameObject("[Map] " + MapDefs.Name((int)id));
            Instance = go.AddComponent<MapDirector>();
            Instance.Id = id;
            Instance._match = match;
            Instance._center = MapDefs.Center(id);
            Redes.Art.LightRig.Create(go, Instance._center, MapCatalog.IsNight((int)id));
            Instance.Build();
            Instance.Weather = Weather.Create(Instance, Instance._center);
            MapProps.Build(Instance, Instance._center, Instance._props);
            foreach (var _ in Instance._props) Instance._propBack.Add(0f);
            Instance.Traps = Traps.Create(Instance, Instance._center);
            go.AddComponent<PickupView>().Bind(match);
            go.AddComponent<AlertsView>().Bind(match);
            go.AddComponent<MatchOverlayView>();
            go.AddComponent<ModeView>().Bind(match);
            go.AddComponent<WarView>().Bind(match);
            go.AddComponent<FxDirector>().Bind(match);
            if (MatchSetup.Active == Mode.Flags)
            {
                go.AddComponent<FlagView>().Bind(match);
                go.AddComponent<Redes.Controllers.FlagWatcher>().Bind(match);
            }
            if (MatchSetup.Zombies)
            {
                go.AddComponent<SurvivalView>().Bind(match);
                go.AddComponent<DefenseView>().Bind(match);
                go.AddComponent<DoorView>().Bind(match);
            }
        }

        // ---------------------------------------------------------------- armado

        private Vector3 At(float x, float y, float z) => _center + new Vector3(x, y, z);

        private void Solid(float x, float z, float w, float d, float h)
        {
            var box = new GameObject("Block").AddComponent<BoxCollider>();
            box.transform.SetParent(transform, false);
            box.transform.position = At(x, h / 2f, z);
            box.size = new Vector3(w, h, d);
            box.gameObject.layer = 6;
        }

        private readonly List<Rect> _taken = new List<Rect>();

        /// <summary>Contra la horda: los mismos tabiques del catalogo, donde no pisan nada, para rodear y huir.</summary>
        private void Streets(MeshKit kit, Color color)
        {
            int added = 0;
            foreach (Vector2 lane in MapCatalog.Lanes)
            {
                bool upright = Mathf.Abs(lane.x) > Mathf.Abs(lane.y);
                float w = upright ? 1.1f : 3.8f, d = upright ? 3.8f : 1.1f;
                var room = new Rect(lane.x - w / 2f - 2.4f, lane.y - d / 2f - 2.4f, w + 4.8f, d + 4.8f);
                if (_taken.Exists(other => other.Overlaps(room))) continue;
                Block(kit, lane.x, lane.y, w, d, 1.6f, color);
                added++;
            }
            RedesLog.Info(RedesLog.SYNC, $"mapa {Id}: {added} tabiques nuevos contra la horda");
        }

        private void Block(MeshKit kit, float x, float z, float w, float d, float h, Color color)
        {
            if (Mathf.Abs(x) < 20f && Mathf.Abs(z) < 14f) _taken.Add(new Rect(x - w / 2f, z - d / 2f, w, d));   // el borde no cuenta
            if (_breakable && _props.Count < MaxWalls) { Wall(x, z, w, d, h, color); return; }
            Paint(kit, x, z, w, d, h, color);
            Solid(x, z, w, d, Mathf.Max(h, 2f));
        }

        /// <summary>Una pared propia: se puede romper a tiros, con explosiones o a golpes, y despues vuelve.</summary>
        private void Wall(float x, float z, float w, float d, float h, Color color)
        {
            var own = new MeshKit();
            Vector3 center = _center;
            _center = Vector3.zero;          // la malla se arma alrededor del origen para poder temblar y romperse
            Paint(own, 0f, 0f, w, d, h, color);
            _center = center;
            GameObject go = own.Build("Wall", transform);
            go.transform.position = At(x, 0f, z);
            go.layer = 6;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, Mathf.Max(h, 2f) / 2f, 0f);
            box.size = new Vector3(w, Mathf.Max(h, 2f), d);
            go.AddComponent<Redes.Art.Wobble>();
            var prop = go.AddComponent<MapProp>();
            prop.Index = _props.Count;
            prop.Kind = MapProp.Sort.Wall;
            prop.Health = prop.FullHealth = 350;
            _props.Add(prop);
        }

        /// <summary>El golpe cuerpo a cuerpo (F) tambien rompe el escenario y revienta barriles.</summary>
        public void Melee(NetworkPlayer p, Modes.MeleeWeapon weapon)
        {
            Vector3 from = p.transform.position, forward = p.transform.forward;
            foreach (MapProp prop in _props)
            {
                if (!prop.IsAlive) continue;
                var body = prop.GetComponent<Collider>();
                Vector3 near = body != null ? body.ClosestPoint(from + Vector3.up) : prop.transform.position;
                if (Modes.MeleeWeapons.Within(from, forward, near, weapon, 0.3f)) prop.TakeDamage(Mathf.Max(30, weapon.Damage * 3), p.Seat);
            }
            foreach (ExplosiveBarrel barrel in _barrels)
                if (barrel.IsAlive && Modes.MeleeWeapons.Within(from, forward, barrel.transform.position, weapon, 0.6f)) Detonate(barrel.Index);
            foreach (KickBall ball in KickBall.All)
                if (Modes.MeleeWeapons.Within(from, forward, ball.transform.position, weapon, ball.Radius)) ball.Push(from, 12f);
        }

        private void Paint(MeshKit kit, float x, float z, float w, float d, float h, Color color)
        {
            int body = Redes.Art.Pastel.Nearest(color), light = Redes.Art.Pastel.Nearest(Color.Lerp(color, Color.white, 0.4f));
            kit.Round(At(x, h / 2f, z), new Vector3(w, h, d), body, 0.24f);
            kit.Round(At(x, 0.14f, z), new Vector3(w + 0.16f, 0.28f, d + 0.16f), Redes.Art.Pastel.Slate, 0.1f);      // zocalo
            kit.Round(At(x, h, z), new Vector3(w + 0.1f, 0.22f, d + 0.1f), light, 0.1f);                              // cornisa
            kit.Round(At(x, h + 0.14f, z), new Vector3(w * 0.66f, 0.16f, d * 0.66f), body, 0.07f);
            if (h > 1.2f)
            {
                for (float u = -w / 2f + 0.8f; u <= w / 2f - 0.8f; u += 1.5f)   // ventanitas
                    kit.Round(At(x + u, h * 0.56f, z - d / 2f - 0.02f), new Vector3(0.55f, 0.42f, 0.1f), Redes.Art.Pastel.Sky, 0.05f);
                foreach (float s in new[] { -1f, 1f })
                    kit.Ball(At(x + s * (w / 2f - 0.25f), h + 0.14f, z - d / 2f + 0.25f), Vector3.one * 0.19f, Redes.Art.Pastel.Butter, 0f, 8, 3);
            }
        }

        private void Build()
        {
            if (Id == MapId.City) return;

            var kit = new MeshKit();
            Color floor, detail, wall;
            switch (Id)
            {
                case MapId.TrainYard: floor = Rgb(120, 108, 92); detail = Rgb(104, 93, 80); wall = Rgb(92, 62, 48); break;
                case MapId.FuelDepot: floor = Rgb(128, 130, 132); detail = Rgb(112, 114, 118); wall = Rgb(70, 80, 92); break;
                case MapId.Fields: floor = Rgb(158, 206, 118); detail = Rgb(126, 200, 120); wall = Rgb(120, 92, 60); break;
                case MapId.LavaForge: floor = Rgb(66, 52, 50); detail = Rgb(56, 43, 42); wall = Rgb(38, 28, 30); break;
                case MapId.FrozenLake: floor = Rgb(186, 214, 232); detail = Rgb(208, 232, 244); wall = Rgb(236, 244, 250); break;
                default: floor = Rgb(42, 48, 66); detail = Rgb(60, 72, 98); wall = Rgb(96, 108, 140); break;
            }
            if (MapCatalog.Is((int)Id))
            {
                MapTheme theme = MapCatalog.Theme((int)Id);
                floor = theme.Floor; detail = theme.Detail; wall = theme.Wall;
            }

            // Piso liso de un solo color, siempre oscuro y apagado: es lo que hace que soldados y objetos resalten.
            int tile = Redes.Art.Pastel.Ground(floor);
            kit.Round(At(0f, -0.6f, 0f), new Vector3(180f, 1f, 140f), tile, 0f, default, 0.05f);   // fuera del mapa, aun mas oscuro
            kit.Round(At(0f, -0.06f, 0f), new Vector3(MapDefs.HalfX * 2f - 0.2f, 0.12f, MapDefs.HalfZ * 2f), tile, 0f);
            var ground = new GameObject("Ground").AddComponent<BoxCollider>();
            ground.transform.SetParent(transform, false);
            ground.transform.position = At(0f, -0.5f, 0f);
            ground.size = new Vector3(MapDefs.HalfX * 2f + 16f, 1f, MapDefs.HalfZ * 2f + 16f);

            float hx = MapDefs.HalfX + 0.7f, hz = MapDefs.HalfZ + 0.7f;
            Block(kit, 0f, hz, hx * 2f + 1.4f, 1.4f, 1.6f, wall);
            Block(kit, 0f, -hz, hx * 2f + 1.4f, 1.4f, 1.6f, wall);
            Block(kit, -hx, 0f, 1.4f, hz * 2f, 1.6f, wall);
            Block(kit, hx, 0f, 1.4f, hz * 2f, 1.6f, wall);
            _breakable = true;   // lo de adentro se rompe; el borde no

            int[] party = { Redes.Art.Pastel.Pink, Redes.Art.Pastel.Lemon, Redes.Art.Pastel.Mint, Redes.Art.Pastel.Sky, Redes.Art.Pastel.Lavender };
            for (int i = 0; i < 22; i++)   // postes con banderin a lo largo del fondo y los costados
            {
                Vector3 post = i < 12 ? At((-22f + i * 4f) * MapDefs.ScaleX, 1.6f, hz) : At(i < 17 ? -hx : hx, 1.6f, (-12f + (i - 12) % 5 * 6f) * MapDefs.ScaleZ);
                kit.Tube(post, post + Vector3.up * 1.5f, 0.09f, 0.07f, Redes.Art.Pastel.Cream, 6);
                kit.Round(post + new Vector3(0.36f, 1.22f, 0f), new Vector3(0.68f, 0.44f, 0.07f), party[i % 5], 0.03f);
                kit.Ball(post + Vector3.up * 1.56f, Vector3.one * 0.14f, party[(i + 2) % 5]);
            }

            switch (Id)
            {
                case MapId.TrainYard: BuildTrainYard(kit); break;
                case MapId.FuelDepot: BuildFuelDepot(kit); break;
                case MapId.LavaForge: BuildLavaForge(kit); break;
                case MapId.FrozenLake: BuildFrozenLake(kit); break;
                case MapId.LaserLab: BuildLaserLab(kit); break;
                case MapId.Fields: BuildFields(kit); break;
                default: BuildCatalog(kit); break;
            }
            if (MatchSetup.Zombies && !MapCatalog.Is((int)Id)) Streets(kit, wall);
            kit.Build("Scenery", transform);
            Physics.SyncTransforms();
        }

        private void BuildCatalog(MeshKit kit)
        {
            int id = (int)Id;
            MapTheme theme = MapCatalog.Theme(id);
            var blocks = MapCatalog.Blocks(id);
            foreach (MapBlock b in blocks)
            {
                if (!b.Round) { Block(kit, b.X, b.Z, b.W, b.D, b.H, b.Color); continue; }
                int side = Redes.Art.Pastel.Nearest(b.Color), cap = Redes.Art.Pastel.Nearest(Color.Lerp(b.Color, Color.white, 0.4f));
                float r = b.W / 2f;
                kit.Cylinder(At(b.X, 0f, b.Z), r, b.H, b.Color, 14);
                kit.Tube(At(b.X, 0f, b.Z), At(b.X, 0.3f, b.Z), r + 0.12f, r + 0.06f, Redes.Art.Pastel.Slate, 14);
                foreach (float ring in new[] { 0.45f, 0.75f })
                    kit.Tube(At(b.X, b.H * ring, b.Z), At(b.X, b.H * ring + 0.16f, b.Z), r + 0.06f, r + 0.06f, Redes.Art.Pastel.Cream, 14);
                kit.Tube(At(b.X, b.H, b.Z), At(b.X, b.H + 0.18f, b.Z), r + 0.1f, r, cap, 14);
                kit.Ball(At(b.X, b.H + 0.16f, b.Z), new Vector3(r * 0.7f, r * 0.45f, r * 0.7f), side, 0f, 14, 4);
                Solid(b.X, b.Z, b.W * 0.85f, b.D * 0.85f, 2.5f);
            }

            var random = new System.Random(id * 31);
            for (int i = 0; i < 40; i++)   // detalles del piso
                kit.Box(At(random.Next(-200, 200) / 10f, 0.012f, random.Next(-150, 150) / 10f), new Vector3(0.3f + i % 3 * 0.4f, 0.02f, 0.12f), theme.Wall, i * 47 % 180);

            bool Free(float x, float z, float r)
            {
                foreach (MapBlock b in blocks)
                    if (Mathf.Abs(b.X - x) < b.W / 2f + r && Mathf.Abs(b.Z - z) < b.D / 2f + r) return false;
                return true;
            }

            if (theme.Hazard == MapHazard.Lava || theme.Hazard == MapHazard.Acid)
            {
                var pool = new MeshKit();
                for (int i = 0, made = 0; i < 40 && made < 3; i++)
                {
                    float x = random.Next(-12, 13), z = random.Next(-8, 9);
                    if (!Free(x, z, 2.2f) || (Mathf.Abs(x) < 4f && Mathf.Abs(z) < 4f)) continue;
                    var area = new Rect(x - 1.8f, z - 1.4f, 3.6f, 2.8f);
                    _lava.Add(area);
                    pool.Box(At(x, 0.04f, z), new Vector3(area.width, 0.06f, area.height), Color.white);
                    made++;
                }
                if (_lava.Count > 0) _lavaMeshes.Add(pool.Build("Pools", transform, MeshKit.Glow(theme.Hazard == MapHazard.Lava ? Rgb(255, 110, 20) : Rgb(130, 220, 40))).transform);
            }
            else if (theme.Hazard == MapHazard.Geysers)
                for (int i = 0, made = 0; i < 40 && made < 4; i++)
                {
                    float x = random.Next(-13, 14), z = random.Next(-10, 11);
                    if (!Free(x, z, 2.4f)) continue;
                    AddGeyser(kit, new Vector2(x, z));
                    made++;
                }
            else if (theme.Hazard == MapHazard.Barrels)
                for (int i = 0, made = 0; i < 60 && made < 8; i++)
                {
                    float x = random.Next(-15, 16), z = random.Next(-11, 12);
                    if (!Free(x, z, 1.2f)) continue;
                    AddBarrel(new Vector2(x, z));
                    made++;
                }
                    }

        private void BuildFields(MeshKit kit)
        {
            // Camino de tierra por donde pasa la limusina, con campos sembrados, fardos y arboles a los costados.
            var path = Modes.Objectives.Path;
            for (int i = 0; i + 1 < path.Length; i++)
            {
                Vector2 a = path[i], b = path[i + 1], mid = (a + b) / 2f;
                bool across = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.y - a.y);
                float length = Vector2.Distance(a, b) + 4f;
                kit.Box(At(mid.x, 0.02f + i * 0.002f, mid.y), across ? new Vector3(length, 0.05f, 4f) : new Vector3(4f, 0.05f, length), Rgb(240, 214, 170));
            }
            foreach (var field in new[] { new Vector2(-15f, 3f), new Vector2(-1f, -10f), new Vector2(14f, 8f), new Vector2(1f, 14f) })
            {
                if (MatchSetup.Active == Mode.Rts && Mathf.Abs(field.x) < 5f) continue;   // taparia los puntos de captura
                for (int row = -3; row <= 3; row++)
                    kit.Box(At(field.x, 0.2f, field.y + row * 0.8f), new Vector3(7f, 0.4f, 0.3f), Rgb(214, 186, 70));
            }
            foreach (var bale in new[] { new Vector2(-13f, -3f), new Vector2(-3f, 2f), new Vector2(2f, -3f), new Vector2(13f, -11f), new Vector2(14f, 1f), new Vector2(-14f, 12f), new Vector2(3f, 12f), new Vector2(-2f, -13f) })
                Block(kit, bale.x * MapDefs.ScaleX, bale.y * MapDefs.ScaleZ, 2.4f, 1.8f, 1.5f, Rgb(224, 190, 84));
            if (MatchSetup.War)   // campo grande: muros que separan tres caminos y puestos avanzados en las esquinas
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        Block(kit, sx * 11f, sz * 7f, 8f, 1.4f, 1.6f, Rgb(176, 72, 52));
                        Block(kit, sx * 22f, sz * 7f, 5f, 1.4f, 1.6f, Rgb(52, 110, 140));
                        Block(kit, sx * 19f, sz * 19f, 2.6f, 2.6f, 2.4f, Rgb(150, 105, 60));
                    }
            foreach (var tree in new[] { new Vector2(-19f, 13f), new Vector2(19f, 13f), new Vector2(-19f, -15f), new Vector2(19f, -15f), new Vector2(0f, -16f) })
            {
                kit.Cylinder(At(tree.x, 0f, tree.y), 0.4f, 1.4f, Rgb(110, 76, 50), 6);
                kit.Cylinder(At(tree.x, 1.2f, tree.y), 1.6f, 1.2f, Rgb(50, 120, 60), 8);
                kit.Cylinder(At(tree.x, 2.4f, tree.y), 1f, 1f, Rgb(62, 138, 70), 8);
                Solid(tree.x, tree.y, 1.4f, 1.4f, 2.5f);
            }
        }

        private void BuildTrainYard(MeshKit kit)
        {
            for (float x = -40f; x <= 40f; x += 1.4f) kit.Box(At(x, 0.03f, 0f), new Vector3(0.5f, 0.08f, 3.8f), Rgb(84, 56, 36));
            kit.Box(At(0f, 0.12f, 1.2f), new Vector3(84f, 0.14f, 0.18f), Rgb(170, 176, 186));
            kit.Box(At(0f, 0.12f, -1.2f), new Vector3(84f, 0.14f, 0.18f), Rgb(170, 176, 186));
            Block(kit, -9f, 7f, 6f, 2.4f, 2.2f, Rgb(176, 72, 52));
            Block(kit, 9f, -7f, 6f, 2.4f, 2.2f, Rgb(52, 110, 140));
            Block(kit, 4f, 10f, 2.4f, 5f, 2.2f, Rgb(200, 150, 40));
            Block(kit, -4f, -10f, 2.4f, 5f, 2.2f, Rgb(80, 130, 70));
            Block(kit, -16f, -5f, 2f, 2f, 1.4f, Rgb(150, 105, 60));
            Block(kit, 16f, 5f, 2f, 2f, 1.4f, Rgb(150, 105, 60));

            var train = new MeshKit();
            for (int car = 0; car < 4; car++)
            {
                float x = -car * 7f;
                Color body = car == 0 ? Rgb(190, 40, 40) : car % 2 == 0 ? Rgb(60, 100, 150) : Rgb(80, 120, 80);
                train.Box(new Vector3(x, 1.5f, 0f), new Vector3(6.4f, 2.2f, 2.8f), body);
                train.Box(new Vector3(x, 2.75f, 0f), new Vector3(5.8f, 0.3f, 2.4f), Rgb(50, 50, 56));
                for (int w = -1; w <= 1; w += 2)
                    train.Box(new Vector3(x + w * 2f, 0.4f, 0f), new Vector3(1.2f, 0.6f, 3f), Rgb(30, 30, 34));
            }
            train.Box(new Vector3(3.5f, 1f, 0f), new Vector3(0.6f, 1.2f, 2.6f), Rgb(240, 200, 40));
            _train = train.Build("Train", transform).transform;
            _train.gameObject.SetActive(false);

            for (float x = -18f; x <= 18f; x += 6f)
                foreach (float z in new[] { -2.5f, 2.5f })
                {
                    var lamp = new MeshKit().Box(Vector3.zero, new Vector3(2.4f, 0.1f, 0.5f), Color.white).Build("Warning", transform, MeshKit.Glow(Rgb(255, 40, 30)));
                    lamp.transform.position = At(x, 0.1f, z);
                    lamp.SetActive(false);
                    _warnings.Add(lamp);
                }
        }

        private void BuildFuelDepot(MeshKit kit)
        {
            foreach (var p in new[] { new Vector2(-10f, 6f), new Vector2(10f, -6f), new Vector2(0f, 0f) })
            {
                kit.Cylinder(At(p.x, 0f, p.y), 2.2f, 2.6f, Rgb(200, 200, 190), 14);
                kit.Cylinder(At(p.x, 2.6f, p.y), 1.5f, 0.4f, Rgb(150, 60, 50), 14);
                Solid(p.x, p.y, 3.8f, 3.8f, 3f);
            }
            Block(kit, -12f, -7f, 6f, 1.4f, 1.6f, Rgb(214, 170, 40));
            Block(kit, 12f, 7f, 6f, 1.4f, 1.6f, Rgb(214, 170, 40));
            Block(kit, 3f, 10f, 1.4f, 5f, 1.6f, Rgb(90, 110, 130));
            Block(kit, -3f, -10f, 1.4f, 5f, 1.6f, Rgb(90, 110, 130));
            foreach (float z in new[] { -13.5f, 13.5f }) kit.Box(At(0f, 0.25f, z), new Vector3(30f, 0.4f, 0.4f), Rgb(120, 140, 90));

            var spots = new[]
            {
                new Vector2(-4f, 3f), new Vector2(-2.8f, 3.6f), new Vector2(4f, -3f), new Vector2(2.8f, -3.6f),
                new Vector2(-15f, 2f), new Vector2(15f, -2f), new Vector2(-7f, -3f), new Vector2(7f, 3f),
                new Vector2(8f, 11f), new Vector2(9.2f, 11f), new Vector2(-8f, -11f), new Vector2(-9.2f, -11f),
                new Vector2(-16f, 6f), new Vector2(16f, -6f)
            };
            foreach (Vector2 s in spots) AddBarrel(s);
        }

        private void AddBarrel(Vector2 s)
        {
            var body = new MeshKit()
                .Cylinder(Vector3.zero, 0.55f, 1.3f, Rgb(214, 46, 36), 10)
                .Cylinder(new Vector3(0f, 0.45f, 0f), 0.58f, 0.28f, Rgb(250, 210, 40), 10)
                .Cylinder(new Vector3(0f, 1.3f, 0f), 0.2f, 0.1f, Rgb(60, 60, 60), 6)
                .Build("Barrel", transform);
            body.transform.position = At(s.x, 0f, s.y);
            body.layer = 6;
            var box = body.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.9f, 0f);
            box.size = new Vector3(1f, 1.8f, 1f);
            body.AddComponent<Redes.Art.Wobble>();
            var barrel = body.AddComponent<ExplosiveBarrel>();
            barrel.Index = _barrels.Count;
            _barrels.Add(barrel);
            _barrelBack.Add(0f);
        }

        private void BuildLavaForge(MeshKit kit)
        {
            var lava = new MeshKit();
            foreach (var r in new[] { new Rect(-12f, -3f, 7f, 6f), new Rect(5f, -3f, 7f, 6f), new Rect(-3f, 8f, 6f, 4f), new Rect(-3f, -12f, 6f, 4f) })
            {
                _lava.Add(r);
                lava.Box(At(r.center.x, 0.04f, r.center.y), new Vector3(r.width, 0.06f, r.height), Color.white);
                kit.Box(At(r.center.x, 0.02f, r.center.y), new Vector3(r.width + 0.7f, 0.06f, r.height + 0.7f), Rgb(30, 18, 16));
            }
            _lavaMeshes.Add(lava.Build("Lava", transform, MeshKit.Glow(Rgb(255, 110, 20))).transform);
            Block(kit, 0f, 0f, 3f, 3f, 2.4f, Rgb(90, 80, 84));
            Block(kit, -15f, 6f, 3f, 3f, 1.8f, Rgb(80, 62, 60));
            Block(kit, 15f, -6f, 3f, 3f, 1.8f, Rgb(80, 62, 60));
            Block(kit, 10f, 8f, 2f, 4f, 1.8f, Rgb(80, 62, 60));
            Block(kit, -10f, -8f, 2f, 4f, 1.8f, Rgb(80, 62, 60));

            foreach (var g in new[] { new Vector2(-8f, 9f), new Vector2(8f, -9f), new Vector2(-15f, -3f), new Vector2(15f, 3f), new Vector2(0f, 5f), new Vector2(0f, -5f) })
                AddGeyser(kit, g);
        }

        private void AddGeyser(MeshKit kit, Vector2 g)
        {
            _geysers.Add(g);
            var ring = new MeshKit().Cylinder(Vector3.zero, GeyserRadius, 0.08f, Color.white, 14).Build("GeyserRing", transform, MeshKit.Glow(Rgb(255, 190, 40)));
            ring.transform.position = At(g.x, 0.03f, g.y);
            var column = new MeshKit().Cylinder(Vector3.zero, GeyserRadius * 0.7f, 3.5f, Color.white, 8)
                .Build("GeyserColumn", transform, MeshKit.Glow(Rgb(255, 80, 10)));
            column.transform.position = At(g.x, 0f, g.y);
            ring.SetActive(false);
            column.SetActive(false);
            _geyserRings.Add(ring.transform);
            _geyserColumns.Add(column.transform);
            kit.Cylinder(At(g.x, 0f, g.y), 0.9f, 0.12f, Rgb(20, 12, 10), 10);
        }

        private void BuildFrozenLake(MeshKit kit)
        {
            Color ice = Rgb(130, 190, 228), snow = Rgb(240, 246, 252);
            Block(kit, 0f, 0f, 4f, 4f, 2f, ice);
            Block(kit, -10f, 5f, 3f, 2f, 1.6f, ice);
            Block(kit, 10f, -5f, 3f, 2f, 1.6f, ice);
            Block(kit, -6f, -9f, 2f, 2f, 1.3f, snow);
            Block(kit, 6f, 9f, 2f, 2f, 1.3f, snow);
            Block(kit, 14f, 4f, 2f, 3f, 1.6f, ice);
            Block(kit, -14f, -4f, 2f, 3f, 1.6f, ice);
            foreach (var p in new[] { new Vector2(-19f, 2f), new Vector2(19f, -2f), new Vector2(-2f, 14.5f), new Vector2(3f, -14.5f) })
            {
                kit.Cylinder(At(p.x, 0f, p.y), 0.3f, 1f, Rgb(110, 76, 50), 6);
                kit.Cylinder(At(p.x, 0.8f, p.y), 1.3f, 0.7f, Rgb(46, 112, 80), 8);
                kit.Cylinder(At(p.x, 1.5f, p.y), 0.9f, 0.7f, Rgb(56, 130, 92), 8);
                kit.Cylinder(At(p.x, 2.2f, p.y), 0.45f, 0.5f, snow, 8);
                Solid(p.x, p.y, 1.6f, 1.6f, 2.5f);
            }
            for (int i = 0; i < 26; i++)   // vetas en el hielo
                kit.Box(At((i * 17 % 38) - 19f, 0.012f, (i * 23 % 30) - 15f), new Vector3(2.6f, 0.02f, 0.09f), snow, i * 47 % 180);

        }

        private void BuildLaserLab(MeshKit kit)
        {
            Color neon = Rgb(60, 220, 255);
            var lines = new MeshKit();
            for (float x = -20f; x <= 20f; x += 8f) lines.Box(At(x, 0.015f, 0f), new Vector3(0.08f, 0.02f, MapDefs.HalfZ * 2f), Color.white);
            lines.Build("Grid", transform, MeshKit.Glow(Rgb(30, 90, 130)));
            Block(kit, 0f, 8f, 8f, 1.2f, 1.8f, Rgb(120, 130, 160));
            Block(kit, 0f, -8f, 8f, 1.2f, 1.8f, Rgb(120, 130, 160));
            Block(kit, -16f, 0f, 1.2f, 7f, 1.8f, Rgb(120, 130, 160));
            Block(kit, 16f, 0f, 1.2f, 7f, 1.8f, Rgb(120, 130, 160));

            foreach (float x in new[] { -8f, 8f })
            {
                kit.Cylinder(At(x, 0f, 0f), 0.9f, 2.2f, Rgb(170, 180, 205), 10);
                new MeshKit().Cylinder(At(x, 2.2f, 0f), 0.5f, 0.35f, Color.white, 8).Build("Core", transform, MeshKit.Glow(neon));
                Solid(x, 0f, 1.6f, 1.6f, 2.5f);
                var arm = new MeshKit()
                    .Box(new Vector3(0f, 0f, LaserLength / 2f + 0.6f), new Vector3(0.22f, 0.18f, LaserLength), Color.white)
                    .Box(new Vector3(0f, 0f, -LaserLength / 2f - 0.6f), new Vector3(0.22f, 0.18f, LaserLength), Color.white)
                    .Build("Laser", transform, MeshKit.Glow(Rgb(255, 40, 80)));
                arm.transform.position = At(x, 1.1f, 0f);
                _lasers.Add(arm.transform);
            }
        }

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        // ---------------------------------------------------------------- dibujo (todos los equipos)

        private float Elapsed => _match != null && _match.Object != null && _match.Object.IsValid ? _match.Elapsed : 0f;

        /// <summary>Posicion x del tren (relativa al centro) o NaN si no esta pasando. Alterna el sentido.</summary>
        private static float TrainX(float time, out bool warning, out float direction)
        {
            int pass = Mathf.FloorToInt(time / TrainPeriod);
            float t = time - pass * TrainPeriod - (TrainPeriod - TrainWarning - 3f);
            direction = pass % 2 == 0 ? 1f : -1f;
            warning = t >= 0f && t < TrainWarning;
            float run = t - TrainWarning;
            if (run < 0f || run > (70f + TrainLength) / TrainSpeed) return float.NaN;
            return (-35f + run * TrainSpeed) * direction;
        }

        private static float GeyserPhase(int index, float time) => Mathf.Repeat(time - index * GeyserPeriod / 3f, GeyserPeriod) - (GeyserPeriod - GeyserWarning - GeyserBurst);

        private const float WindRise = 1.2f, WindNotice = 2.5f;

        /// <summary>
        /// Cuanto sopla la ventisca ahora (0..1): entra y sale de a poco, nunca durante el refugio. warning avisa que
        /// esta por llegar y side dice hacia donde empuja.
        /// </summary>
        public float Storm(out float side, out bool warning)
        {
            side = 0f;
            warning = false;
            if (!Windy || _match == null || _match.Object == null || !_match.Object.IsValid || _match.Refuge) return 0f;
            float time = _match.Elapsed;
            int gust = Mathf.FloorToInt(time / WindPeriod);
            float into = time - gust * WindPeriod - (WindPeriod - WindSeconds);
            side = gust % 2 == 0 ? 1f : -1f;
            if (into < 0f) { warning = into > -WindNotice; return 0f; }
            return Mathf.Clamp01(Mathf.Min(into, WindSeconds - into) / WindRise);
        }

        /// <summary>Empuje del viento sobre los jugadores en este momento.</summary>
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void TabletVibrate(int milliseconds);

        /// <summary>La lava que esta quemando a alguien de este equipo tiembla, sacude la camara y hace vibrar el telefono.</summary>
        private void Burn(bool playing)
        {
            bool burning = false;
            foreach (NetworkPlayer p in PlayerRegistry.All)
            {
                if (!playing || p == null || p.Object == null || !p.Object.IsValid || p.IsBot || !p.Object.HasInputAuthority || !p.Health.IsAlive) continue;
                Vector3 at = p.transform.position - _center;
                foreach (Rect pool in _lava) burning |= pool.Contains(new Vector2(at.x, at.z));
            }
            Vector3 shake = burning ? new Vector3(Mathf.Sin(Time.time * 90f), 0f, Mathf.Sin(Time.time * 71f)) * 0.14f : Vector3.zero;
            foreach (Transform mesh in _lavaMeshes) if (mesh != null) mesh.localPosition = shake;
            if (!burning || Time.time < _nextShake) return;
            _nextShake = Time.time + 0.25f;
            CameraShake.Trigger(0.45f, 0.25f);
            DamageFlashView.Instance?.Flash();
#if UNITY_WEBGL && !UNITY_EDITOR
            TabletVibrate(180);
#endif
        }

        public Vector3 Wind()
        {
            float strength = Storm(out float side, out _);
            return strength > 0f ? Vector3.right * (side * WindSpeed * strength) : Vector3.zero;
        }

        private float LaserAngle(int i, float time) => (i == 0 ? 1f : -1f) * time * 19f + i * 90f;

        private void Update()
        {
            float time = Elapsed;
            if (time > 0f) time += _match.Runner.LocalAlpha * _match.Runner.DeltaTime;
            else if (_drawn) return;   // termino la pelea: todo queda donde estaba
            _drawn |= time > 0f;
            if (Weather != null && time > 0f) Weather.Draw(time);
            if (Traps != null && time > 0f) Traps.Draw(time);
            Burn(time > 0f);
            if (_train != null)
            {
                float x = TrainX(time, out bool warning, out float direction);
                bool passing = !float.IsNaN(x);
                if (_train.gameObject.activeSelf != passing)
                {
                    _train.gameObject.SetActive(passing);
                    if (passing) CameraShake.Trigger(0.35f, 1.4f);
                }
                if (passing)
                {
                    _train.position = At(x, 0f, 0f);
                    _train.localScale = new Vector3(direction, 1f, 1f);
                }
                bool blink = (warning || passing) && Mathf.Repeat(Time.time, 0.4f) < 0.25f;
                foreach (var lamp in _warnings) if (lamp.activeSelf != blink) lamp.SetActive(blink);
            }

            for (int i = 0; i < _geysers.Count; i++)
            {
                float t = time <= 0f ? -1f : GeyserPhase(i, time);
                bool warn = t >= 0f && t < GeyserWarning, burst = t >= GeyserWarning;
                _geyserRings[i].gameObject.SetActive(burst || (warn && Mathf.Repeat(t, 0.3f) < 0.2f));
                _geyserColumns[i].gameObject.SetActive(burst);
                if (burst) _geyserColumns[i].localScale = new Vector3(1f, Mathf.Clamp01((t - GeyserWarning) * 5f) * (1f + Mathf.Sin(t * 30f) * 0.1f), 1f);
            }

            for (int i = 0; i < _lasers.Count; i++) _lasers[i].rotation = Quaternion.Euler(0f, LaserAngle(i, time), 0f);

            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            if (_barrels.Count > 0) ShowBarrels(_match.BarrelsDown);
            ShowZaps();
            if (_match.PropsDown != _shownProps)
            {
                _shownProps = _match.PropsDown;
                for (int i = 0; i < _props.Count; i++) _props[i].Show((_shownProps & (1L << i)) == 0);
            }
        }

        private void ShowBarrels(int down)
        {
            if (down == _shownBarrels) return;
            for (int i = 0; i < _barrels.Count; i++)
            {
                bool was = (_shownBarrels & (1 << i)) != 0, now = (down & (1 << i)) != 0;
                if (was == now) continue;
                if (now) Explode(_barrels[i].transform.position, BarrelBlast);
                _barrels[i].Show(!now);
            }
            _shownBarrels = down;
        }

        /// <summary>Efecto de una explosion (barriles y cohetes).</summary>
        public static void Explode(Vector3 position, float radius)
        {
            Redes.Art.Wobble.HitAround(position, radius + 2f, 1.3f);
            Redes.Art.LightRig.Flash(position, radius * 3f, new Color(1.3f, 0.7f, 0.3f), 0.45f);
            foreach (KickBall ball in KickBall.All)
                if ((ball.transform.position - position).sqrMagnitude < (radius + 3f) * (radius + 3f)) ball.Push(position, 13f);
            Fx.Explosion(position, radius);
            CameraShake.Trigger(0.35f, 0.25f);
            if (_boom == null)
            {
                var bomb = FindAnyObjectByType<Redes.Combat.DestructibleBombObstacle>();
                if (bomb != null) _boom = bomb.ExplosionSound;
            }
            Sfx.Play(_boom, 0.6f, null, 0.06f);
        }

        // ---------------------------------------------------------------- dano (solo host)

        /// <summary>El punto mas cercano dentro de las paredes (la ciudad ya tiene las suyas).</summary>
        public Vector3 Inside(Vector3 position)
        {
            if (Id == MapId.City) return position;
            position.x = Mathf.Clamp(position.x, _center.x - MapDefs.HalfX + 0.8f, _center.x + MapDefs.HalfX - 0.8f);
            position.z = Mathf.Clamp(position.z, _center.z - MapDefs.HalfZ + 0.8f, _center.z + MapDefs.HalfZ - 0.8f);
            return position;
        }

        /// <summary>Lugares donde no conviene dejar un objeto ni teletransportar a alguien.</summary>
        public bool IsHazard(Vector3 position)
        {
            Vector3 at = position - _center;
            var flat = new Vector2(at.x, at.z);
            if (_train != null && Mathf.Abs(at.z) < 3f) return true;
            for (int i = 0; i < _lava.Count; i++)
                if (flat.x > _lava[i].xMin - 1f && flat.x < _lava[i].xMax + 1f && flat.y > _lava[i].yMin - 1f && flat.y < _lava[i].yMax + 1f) return true;
            for (int i = 0; i < _geysers.Count; i++)
                if ((flat - _geysers[i]).sqrMagnitude < (GeyserRadius + 0.6f) * (GeyserRadius + 0.6f)) return true;
            for (int i = 0; i < _lasers.Count; i++)
                if ((position - _lasers[i].position).sqrMagnitude < 9f) return true;
            return false;
        }

        public void Detonate(int barrel)
        {
            if (barrel >= 0 && barrel < _barrels.Count && !_detonations.Contains(barrel)) _detonations.Add(barrel);
        }

        public void BreakProp(int prop)
        {
            if (prop >= 0 && prop < _props.Count && !_breaks.Contains(prop)) _breaks.Add(prop);
        }

        private void PropsTick(float time)
        {
            foreach (NetworkPlayer p in PlayerRegistry.All)   // los globos se revientan al tocarlos
            {
                if (p == null || p.Object == null || !p.Object.IsValid || !p.Health.IsAlive) continue;
                foreach (MapProp prop in _props)
                    if (prop.IsAlive && prop.Kind == MapProp.Sort.Balloon && (prop.transform.position - p.transform.position).sqrMagnitude < 2.2f) BreakProp(prop.Index);
            }
            long down = _match.PropsDown;
            foreach (int i in _breaks)
            {
                if ((down & (1L << i)) != 0) continue;
                down |= 1L << i;
                _propBack[i] = time + PropRespawn;
            }
            _breaks.Clear();
            for (int i = 0; i < _props.Count; i++)
                if ((down & (1L << i)) != 0 && time >= _propBack[i] && !Occupied(_props[i].transform.position)) down &= ~(1L << i);
            _match.PropsDown = down;
        }

        public void HostTick(float deltaTime)
        {
            float time = Elapsed;
            PropsTick(time);

            // Barriles: explotan en el tick siguiente, asi la cadena se ve propagarse.
            if (_detonations.Count > 0)
            {
                var batch = _detonations.ToArray();
                _detonations.Clear();
                foreach (int i in batch)
                {
                    if ((_match.BarrelsDown & (1 << i)) != 0) continue;
                    _match.BarrelsDown |= 1 << i;
                    _barrelBack[i] = time + BarrelRespawn;
                    Blast(_barrels[i].transform.position, BarrelBlast, 45, -1);
                }
            }
            for (int i = 0; i < _barrels.Count; i++)
                if ((_match.BarrelsDown & (1 << i)) != 0 && time >= _barrelBack[i] && !Occupied(_barrels[i].transform.position))
                    _match.BarrelsDown &= ~(1 << i);

            TrainCrush(time);
            if (Weather != null) Weather.HostTick(time, deltaTime);
            if (Traps != null) Traps.HostTick(time, Hurt);

            foreach (NetworkPlayer p in PlayerRegistry.All)
            {
                if (p == null || p.Object == null || !p.Object.IsValid || !p.Health.IsAlive) continue;
                Vector3 at = p.transform.position - _center;

                if (_train != null)
                {
                    float x = TrainX(time, out _, out float direction);
                    if (!float.IsNaN(x) && Mathf.Abs(at.z) < 2f)
                    {
                        float behind = (x - at.x) * direction;   // 0 = la trompa
                        // El tren mata de una, sin inmunidad que valga.
                        if (behind > -3.5f && behind < TrainLength - 3f) p.Health.TakeHazard(TrainDamage, Vector3.right * direction);
                    }
                }

                foreach (Rect pool in _lava)
                    if (pool.Contains(new Vector2(at.x, at.z))) Hurt(p, 8, Vector3.up, 0.5f);

                for (int i = 0; i < _geysers.Count; i++)
                    if (GeyserPhase(i, time) >= GeyserWarning && (new Vector2(at.x, at.z) - _geysers[i]).sqrMagnitude < GeyserRadius * GeyserRadius)
                        Hurt(p, 30, Vector3.up, GeyserBurst);

                for (int i = 0; i < _lasers.Count; i++)
                {
                    Vector3 offset = p.transform.position - new Vector3(_lasers[i].position.x, p.transform.position.y, _lasers[i].position.z);
                    Vector3 local = Quaternion.Euler(0f, -LaserAngle(i, time), 0f) * offset;
                    if (Mathf.Abs(local.x) < 0.65f && Mathf.Abs(local.z) < LaserLength + 0.6f) Hurt(p, 20, offset.normalized, 0.8f);
                }
            }
        }

        private const int TrainDamage = 100000;

        /// <summary>Lo demas que este en las vias (zombies, tropas, cajas, barriles) tambien se lo lleva puesto.</summary>
        private void TrainCrush(float time)
        {
            if (_train == null) return;
            float x = TrainX(time, out _, out float direction);
            if (float.IsNaN(x)) return;
            for (float back = 0f; back < TrainLength - 3f; back += 3f)
            {
                Vector3 car = _center + new Vector3(x - back * direction, 0f, 0f);
                Modes.Zombies.Blast(car, 2f, TrainDamage, -1);
                Modes.War.Crush(car, 2f, TrainDamage);
                foreach (ExplosiveBarrel barrel in _barrels)
                    if (barrel.IsAlive && (barrel.transform.position - car).sqrMagnitude < 4f) Detonate(barrel.Index);
                foreach (MapProp prop in _props)
                    if (prop.IsAlive && (prop.transform.position - car).sqrMagnitude < 5f) BreakProp(prop.Index);
            }
        }

        // ---- torres electricas ----
        private const int Towers = 4;
        private readonly Dictionary<MapProp, float> _zapped = new Dictionary<MapProp, float>();
        private readonly int[] _zapsSeen = new int[Towers];

        private int TowerNumber(MapProp tower)
        {
            int n = 0;
            foreach (MapProp prop in _props)
            {
                if (prop == tower) return n;
                if (prop.Kind == MapProp.Sort.Tower) n++;
            }
            return -1;
        }

        /// <summary>Hacia donde salta el rayo numero i de la descarga: igual en todos los equipos.</summary>
        private static Vector3 ZapEnd(MapProp tower, int count, int i)
        {
            var random = new System.Random(tower.Index * 131 + count * 17 + i);
            float angle = (float)random.NextDouble() * Mathf.PI * 2f, far = 3f + (float)random.NextDouble() * 4f;
            return tower.transform.position + new Vector3(Mathf.Cos(angle) * far, 0f, Mathf.Sin(angle) * far);
        }

        /// <summary>Host: la torre recibio un golpe y descarga tres rayos alrededor.</summary>
        public void Zap(MapProp tower)
        {
            int n = TowerNumber(tower);
            if (_match == null || !_match.Object.HasStateAuthority || n < 0 || n >= Towers) return;
            if (_zapped.TryGetValue(tower, out float until) && Time.time < until) return;
            _zapped[tower] = Time.time + 1.1f;
            int count = _match.Zaps[n] + 1;
            _match.Zaps.Set(n, count);
            for (int i = 0; i < 3; i++) Blast(ZapEnd(tower, count, i), 1.6f, 22, -1);
        }

        private void ShowZaps()
        {
            int n = 0;
            foreach (MapProp prop in _props)
            {
                if (prop.Kind != MapProp.Sort.Tower || n >= Towers) continue;
                int count = _match.Zaps[n];
                if (count != _zapsSeen[n])
                {
                    _zapsSeen[n] = count;
                    Vector3 top = prop.transform.position + Vector3.up * 3.65f;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 end = ZapEnd(prop, count, i);
                        Bolts.Draw(top, end, 0.3f, 0.3f);
                        Fx.Sparks(end + Vector3.up * 0.3f, new Color(0.7f, 0.9f, 1f), 18);
                        Fx.Ring(end, new Color(0.6f, 0.85f, 1f, 0.8f), 3f, 0.3f);
                    }
                    Redes.Art.LightRig.Flash(prop.transform.position, 9f, new Color(0.7f, 1f, 1.5f), 0.25f);
                }
                n++;
            }
        }

        /// <summary>El tornado destroza lo que encuentra a su paso.</summary>
        public void Wreck(Vector3 at, float radius)
        {
            foreach (ExplosiveBarrel barrel in _barrels)
                if (barrel.IsAlive && (barrel.transform.position - at).sqrMagnitude < radius * radius) Detonate(barrel.Index);
            foreach (MapProp prop in _props)
                if (prop.IsAlive && (prop.transform.position - at).sqrMagnitude < radius * radius) BreakProp(prop.Index);
        }

        private bool Hurt(NetworkPlayer p, int damage, Vector3 direction, float immunity)
        {
            if (_immuneUntil.TryGetValue(p, out float until) && Time.time < until) return false;
            _immuneUntil[p] = Time.time + immunity;
            p.Health.TakeHazard(damage, direction);
            return true;
        }

        private static bool Occupied(Vector3 position)
        {
            foreach (NetworkPlayer p in PlayerRegistry.All)
                if (p != null && (p.transform.position - position).sqrMagnitude < 4f) return true;
            return false;
        }

        /// <summary>Explosion en el host: dano a jugadores (menos a quien disparo) y barriles.</summary>
        public static void Blast(Vector3 position, float radius, int damage, int owner)
        {
            foreach (NetworkPlayer p in PlayerRegistry.All)
            {
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                if (owner >= 0 && (p.Seat == owner || (p.Team != PlayerTeam.None && p.Team == MatchSetup.TeamOf(owner)))) continue;
                Vector3 away = p.transform.position - position;
                away.y = 0f;
                if (away.magnitude > radius + 0.5f) continue;
                if (owner >= 0) p.Health.TakeDamage(damage, owner);
                else p.Health.TakeHazard(damage, away.normalized);
            }
            Modes.Zombies.Blast(position, radius, damage, owner);
            Modes.War.Blast(position, radius, damage, owner);
            if (Instance == null) return;
            foreach (ExplosiveBarrel barrel in Instance._barrels)
                if (barrel.IsAlive && (barrel.transform.position - position).sqrMagnitude <= radius * radius) Instance.Detonate(barrel.Index);
            foreach (MapProp prop in Instance._props)
                if (prop.IsAlive && (prop.transform.position - position).sqrMagnitude <= radius * radius) Instance.BreakProp(prop.Index);
        }
    }
}
