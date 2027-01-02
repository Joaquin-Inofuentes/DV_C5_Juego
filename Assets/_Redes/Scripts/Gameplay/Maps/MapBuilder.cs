using Redes.Art;
using System.Collections.Generic;
using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Maps
{
    /// <summary>Arma la geometria de cada mapa; no lleva reglas.</summary>
    public class MapBuilder
    {
        private readonly MapDirector _o;

        public MapBuilder(MapDirector owner) => _o = owner;

        private const int MaxWalls = 18;   // los objetos rompibles viajan como bits de un long (64)

        // ---------------------------------------------------------------- armado

        internal Vector3 At(float x, float y, float z) => _o._center + new Vector3(x, y, z);

        private void Solid(float x, float z, float w, float d, float h)
        {
            var box = new GameObject("Block").AddComponent<BoxCollider>();
            box.transform.SetParent(_o.transform, false);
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
            RedesLog.Info(RedesLog.SYNC, $"mapa {_o.Id}: {added} tabiques nuevos contra la horda");
        }

        private void Block(MeshKit kit, float x, float z, float w, float d, float h, Color color)
        {
            if (Mathf.Abs(x) < 20f && Mathf.Abs(z) < 14f) _taken.Add(new Rect(x - w / 2f, z - d / 2f, w, d));   // el borde no cuenta
            if (_o._breakable && _o._props.Count < MaxWalls) { Wall(x, z, w, d, h, color); return; }
            Paint(kit, x, z, w, d, h, color);
            Solid(x, z, w, d, Mathf.Max(h, 2f));
        }

        /// <summary>Una pared propia: se puede romper a tiros, con explosiones o a golpes, y despues vuelve.</summary>
        private void Wall(float x, float z, float w, float d, float h, Color color)
        {
            var own = new MeshKit();
            Vector3 center = _o._center;
            _o._center = Vector3.zero;          // la malla se arma alrededor del origen para poder temblar y romperse
            Paint(own, 0f, 0f, w, d, h, color);
            _o._center = center;
            GameObject go = own.Build("Wall", _o.transform);
            go.transform.position = At(x, 0f, z);
            go.layer = 6;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, Mathf.Max(h, 2f) / 2f, 0f);
            box.size = new Vector3(w, Mathf.Max(h, 2f), d);
            go.AddComponent<Redes.Art.Wobble>();
            var prop = go.AddComponent<MapProp>();
            prop.Index = _o._props.Count;
            prop.Kind = MapProp.Sort.Wall;
            prop.Health = prop.FullHealth = 350;
            _o._props.Add(prop);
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

        internal void Build()
        {
            if (_o.Id == MapId.City) return;

            var kit = new MeshKit();
            Color floor, detail, wall;
            switch (_o.Id)
            {
                case MapId.TrainYard: floor = Rgb(120, 108, 92); detail = Rgb(104, 93, 80); wall = Rgb(92, 62, 48); break;
                case MapId.FuelDepot: floor = Rgb(128, 130, 132); detail = Rgb(112, 114, 118); wall = Rgb(70, 80, 92); break;
                case MapId.Fields: floor = Rgb(158, 206, 118); detail = Rgb(126, 200, 120); wall = Rgb(120, 92, 60); break;
                case MapId.LavaForge: floor = Rgb(66, 52, 50); detail = Rgb(56, 43, 42); wall = Rgb(38, 28, 30); break;
                case MapId.FrozenLake: floor = Rgb(186, 214, 232); detail = Rgb(208, 232, 244); wall = Rgb(236, 244, 250); break;
                default: floor = Rgb(42, 48, 66); detail = Rgb(60, 72, 98); wall = Rgb(96, 108, 140); break;
            }
            if (MapCatalog.Is((int)_o.Id))
            {
                MapTheme theme = MapCatalog.Theme((int)_o.Id);
                floor = theme.Floor; detail = theme.Detail; wall = theme.Wall;
            }

            // Piso liso de un solo color, siempre oscuro y apagado: es lo que hace que soldados y objetos resalten.
            int tile = Redes.Art.Pastel.Ground(floor);
            kit.Round(At(0f, -0.6f, 0f), new Vector3(180f, 1f, 140f), tile, 0f, default, 0.05f);   // fuera del mapa, aun mas oscuro
            kit.Round(At(0f, -0.06f, 0f), new Vector3(MapDefs.HalfX * 2f - 0.2f, 0.12f, MapDefs.HalfZ * 2f), tile, 0f);
            var ground = new GameObject("Ground").AddComponent<BoxCollider>();
            ground.transform.SetParent(_o.transform, false);
            ground.transform.position = At(0f, -0.5f, 0f);
            ground.size = new Vector3(MapDefs.HalfX * 2f + 16f, 1f, MapDefs.HalfZ * 2f + 16f);

            float hx = MapDefs.HalfX + 0.7f, hz = MapDefs.HalfZ + 0.7f;
            Block(kit, 0f, hz, hx * 2f + 1.4f, 1.4f, 1.6f, wall);
            Block(kit, 0f, -hz, hx * 2f + 1.4f, 1.4f, 1.6f, wall);
            Block(kit, -hx, 0f, 1.4f, hz * 2f, 1.6f, wall);
            Block(kit, hx, 0f, 1.4f, hz * 2f, 1.6f, wall);
            _o._breakable = true;   // lo de adentro se rompe; el borde no

            int[] party = { Redes.Art.Pastel.Pink, Redes.Art.Pastel.Lemon, Redes.Art.Pastel.Mint, Redes.Art.Pastel.Sky, Redes.Art.Pastel.Lavender };
            for (int i = 0; i < 22; i++)   // postes con banderin a lo largo del fondo y los costados
            {
                Vector3 post = i < 12 ? At((-22f + i * 4f) * MapDefs.ScaleX, 1.6f, hz) : At(i < 17 ? -hx : hx, 1.6f, (-12f + (i - 12) % 5 * 6f) * MapDefs.ScaleZ);
                kit.Tube(post, post + Vector3.up * 1.5f, 0.09f, 0.07f, Redes.Art.Pastel.Cream, 6);
                kit.Round(post + new Vector3(0.36f, 1.22f, 0f), new Vector3(0.68f, 0.44f, 0.07f), party[i % 5], 0.03f);
                kit.Ball(post + Vector3.up * 1.56f, Vector3.one * 0.14f, party[(i + 2) % 5]);
            }

            switch (_o.Id)
            {
                case MapId.TrainYard: BuildTrainYard(kit); break;
                case MapId.FuelDepot: BuildFuelDepot(kit); break;
                case MapId.LavaForge: BuildLavaForge(kit); break;
                case MapId.FrozenLake: BuildFrozenLake(kit); break;
                case MapId.LaserLab: BuildLaserLab(kit); break;
                case MapId.Fields: BuildFields(kit); break;
                default: BuildCatalog(kit); break;
            }
            if (MatchSetup.Zombies && !MapCatalog.Is((int)_o.Id)) Streets(kit, wall);
            kit.Build("Scenery", _o.transform);
            Physics.SyncTransforms();
        }

        private void BuildCatalog(MeshKit kit)
        {
            int id = (int)_o.Id;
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
                    _o._lava.Add(area);
                    pool.Box(At(x, 0.04f, z), new Vector3(area.width, 0.06f, area.height), Color.white);
                    made++;
                }
                if (_o._lava.Count > 0) _o._lavaMeshes.Add(pool.Build("Pools", _o.transform, MeshKit.Glow(theme.Hazard == MapHazard.Lava ? Rgb(255, 110, 20) : Rgb(130, 220, 40))).transform);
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
            _o._train = train.Build("Train", _o.transform).transform;
            _o._train.gameObject.SetActive(false);

            for (float x = -18f; x <= 18f; x += 6f)
                foreach (float z in new[] { -2.5f, 2.5f })
                {
                    var lamp = new MeshKit().Box(Vector3.zero, new Vector3(2.4f, 0.1f, 0.5f), Color.white).Build("Warning", _o.transform, MeshKit.Glow(Rgb(255, 40, 30)));
                    lamp.transform.position = At(x, 0.1f, z);
                    lamp.SetActive(false);
                    _o._warnings.Add(lamp);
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
                .Build("Barrel", _o.transform);
            body.transform.position = At(s.x, 0f, s.y);
            body.layer = 6;
            var box = body.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.9f, 0f);
            box.size = new Vector3(1f, 1.8f, 1f);
            body.AddComponent<Redes.Art.Wobble>();
            var barrel = body.AddComponent<ExplosiveBarrel>();
            barrel.Index = _o._barrels.Count;
            _o._barrels.Add(barrel);
            _o._barrelBack.Add(0f);
        }

        private void BuildLavaForge(MeshKit kit)
        {
            var lava = new MeshKit();
            foreach (var r in new[] { new Rect(-12f, -3f, 7f, 6f), new Rect(5f, -3f, 7f, 6f), new Rect(-3f, 8f, 6f, 4f), new Rect(-3f, -12f, 6f, 4f) })
            {
                _o._lava.Add(r);
                lava.Box(At(r.center.x, 0.04f, r.center.y), new Vector3(r.width, 0.06f, r.height), Color.white);
                kit.Box(At(r.center.x, 0.02f, r.center.y), new Vector3(r.width + 0.7f, 0.06f, r.height + 0.7f), Rgb(30, 18, 16));
            }
            _o._lavaMeshes.Add(lava.Build("Lava", _o.transform, MeshKit.Glow(Rgb(255, 110, 20))).transform);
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
            _o._geysers.Add(g);
            var ring = new MeshKit().Cylinder(Vector3.zero, MapDirector.GeyserRadius, 0.08f, Color.white, 14).Build("GeyserRing", _o.transform, MeshKit.Glow(Rgb(255, 190, 40)));
            ring.transform.position = At(g.x, 0.03f, g.y);
            var column = new MeshKit().Cylinder(Vector3.zero, MapDirector.GeyserRadius * 0.7f, 3.5f, Color.white, 8)
                .Build("GeyserColumn", _o.transform, MeshKit.Glow(Rgb(255, 80, 10)));
            column.transform.position = At(g.x, 0f, g.y);
            ring.SetActive(false);
            column.SetActive(false);
            _o._geyserRings.Add(ring.transform);
            _o._geyserColumns.Add(column.transform);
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
            lines.Build("Grid", _o.transform, MeshKit.Glow(Rgb(30, 90, 130)));
            Block(kit, 0f, 8f, 8f, 1.2f, 1.8f, Rgb(120, 130, 160));
            Block(kit, 0f, -8f, 8f, 1.2f, 1.8f, Rgb(120, 130, 160));
            Block(kit, -16f, 0f, 1.2f, 7f, 1.8f, Rgb(120, 130, 160));
            Block(kit, 16f, 0f, 1.2f, 7f, 1.8f, Rgb(120, 130, 160));

            foreach (float x in new[] { -8f, 8f })
            {
                kit.Cylinder(At(x, 0f, 0f), 0.9f, 2.2f, Rgb(170, 180, 205), 10);
                new MeshKit().Cylinder(At(x, 2.2f, 0f), 0.5f, 0.35f, Color.white, 8).Build("Core", _o.transform, MeshKit.Glow(neon));
                Solid(x, 0f, 1.6f, 1.6f, 2.5f);
                var arm = new MeshKit()
                    .Box(new Vector3(0f, 0f, MapDirector.LaserLength / 2f + 0.6f), new Vector3(0.22f, 0.18f, MapDirector.LaserLength), Color.white)
                    .Box(new Vector3(0f, 0f, -MapDirector.LaserLength / 2f - 0.6f), new Vector3(0.22f, 0.18f, MapDirector.LaserLength), Color.white)
                    .Build("Laser", _o.transform, MeshKit.Glow(Rgb(255, 40, 80)));
                arm.transform.position = At(x, 1.1f, 0f);
                _o._lasers.Add(arm.transform);
            }
        }

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
    }
}
