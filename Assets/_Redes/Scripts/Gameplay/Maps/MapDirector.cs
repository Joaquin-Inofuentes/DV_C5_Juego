using Redes.Art;
using System.Collections.Generic;
using Redes.Core;
using Redes.Photon;
using Redes.Player;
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
        private MapDamage _mapDamage;
        internal MapDamage Damage => _mapDamage ?? (_mapDamage = new MapDamage(this));

        private MapBuilder _mapBuilder;
        internal MapBuilder Builder => _mapBuilder ?? (_mapBuilder = new MapBuilder(this));

        internal const float TrainPeriod = 14f, TrainWarning = 2.5f, TrainSpeed = 34f, TrainLength = 27f;
        internal const float GeyserPeriod = 7f, GeyserWarning = 1.6f, GeyserBurst = 1.2f, GeyserRadius = 2.2f;
        private const float WindPeriod = 12f, WindSeconds = 4f, WindSpeed = 3.2f;
        internal const float BarrelRespawn = 12f, BarrelBlast = 3.6f;
        internal const float LaserLength = 9.5f;

        public static MapDirector Instance { get; private set; }

        public MapId Id { get; private set; }
        public MatchNetworkController Match => _match;
        public Weather Weather { get; private set; }
        public Traps Traps { get; private set; }
        internal readonly List<Transform> _lavaMeshes = new List<Transform>();
        private float _nextShake;
        public bool Slippery => Id == MapId.FrozenLake || MapCatalog.HazardOf((int)Id) == MapHazard.Ice;
        private bool Windy => Id == MapId.FrozenLake || MapCatalog.HazardOf((int)Id) == MapHazard.Blizzard;

        internal MatchNetworkController _match;
        internal Vector3 _center;
        internal Transform _train;
        internal readonly List<GameObject> _warnings = new List<GameObject>();
        internal readonly List<ExplosiveBarrel> _barrels = new List<ExplosiveBarrel>();
        internal readonly List<float> _barrelBack = new List<float>();
        internal readonly List<Rect> _lava = new List<Rect>();
        internal readonly List<Vector2> _geysers = new List<Vector2>();
        internal readonly List<Transform> _geyserRings = new List<Transform>(), _geyserColumns = new List<Transform>();
        internal readonly List<Transform> _lasers = new List<Transform>();
        private int _shownBarrels;
        internal readonly List<MapProp> _props = new List<MapProp>();
        private long _shownProps;
        internal bool _drawn, _breakable;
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
            Instance.Builder.Build();
            Instance.Weather = Weather.Create(Instance, Instance._center);
            MapProps.Build(Instance, Instance._center, Instance._props);
            foreach (var _ in Instance._props) Instance.Damage._propBack.Add(0f);
            Instance.Traps = Traps.Create(Instance, Instance._center);
            GameBus.Emit(new MapBuilt(go, match));   // las vistas se cuelgan solas del mapa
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
                if (barrel.IsAlive && Modes.MeleeWeapons.Within(from, forward, barrel.transform.position, weapon, 0.6f)) Damage.Detonate(barrel.Index);
            foreach (KickBall ball in KickBall.All)
                if (Modes.MeleeWeapons.Within(from, forward, ball.transform.position, weapon, ball.Radius)) ball.Push(from, 12f);
        }













        // ---------------------------------------------------------------- dibujo (todos los equipos)

        internal float Elapsed => _match != null && _match.Object != null && _match.Object.IsValid ? _match.Elapsed : 0f;

        /// <summary>Posicion x del tren (relativa al centro) o NaN si no esta pasando. Alterna el sentido.</summary>
        internal static float TrainX(float time, out bool warning, out float direction)
        {
            int pass = Mathf.FloorToInt(time / TrainPeriod);
            float t = time - pass * TrainPeriod - (TrainPeriod - TrainWarning - 3f);
            direction = pass % 2 == 0 ? 1f : -1f;
            warning = t >= 0f && t < TrainWarning;
            float run = t - TrainWarning;
            if (run < 0f || run > (70f + TrainLength) / TrainSpeed) return float.NaN;
            return (-35f + run * TrainSpeed) * direction;
        }

        internal static float GeyserPhase(int index, float time) => Mathf.Repeat(time - index * GeyserPeriod / 3f, GeyserPeriod) - (GeyserPeriod - GeyserWarning - GeyserBurst);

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
            GameBus.Emit(new ShakeRequested(0.45f, 0.25f));
            GameBus.Emit(new DamageTaken());
            GameBus.Emit(new VibrationRequested(180));
        }

        public Vector3 Wind()
        {
            float strength = Storm(out float side, out _);
            return strength > 0f ? Vector3.right * (side * WindSpeed * strength) : Vector3.zero;
        }

        internal float LaserAngle(int i, float time) => (i == 0 ? 1f : -1f) * time * 19f + i * 90f;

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
                    if (passing) GameBus.Emit(new ShakeRequested(0.35f, 1.4f));
                }
                if (passing)
                {
                    _train.position = Builder.At(x, 0f, 0f);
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
            Tesla.Show();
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
            GameBus.Emit(new FxRequested(FxKind.Explosion, position, size: radius));
            GameBus.Emit(new ShakeRequested(0.35f, 0.25f));
            if (_boom == null)
            {
                var bomb = FindAnyObjectByType<Redes.Combat.DestructibleBombObstacle>();
                if (bomb != null) _boom = bomb.ExplosionSound;
            }
            GameBus.Emit(new SoundRequested(_boom, 0.6f, 0.06f));
        }









        private TeslaGrid _tesla;
        private TeslaGrid Tesla => _tesla ?? (_tesla = new TeslaGrid(_match, _props));

        /// <summary>Host: la torre recibio un golpe y descarga.</summary>
        public void Zap(MapProp tower) => Tesla.Zap(tower);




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
            Modes.WarDamage.Blast(position, radius, damage, owner);
            if (Instance == null) return;
            foreach (ExplosiveBarrel barrel in Instance._barrels)
                if (barrel.IsAlive && (barrel.transform.position - position).sqrMagnitude <= radius * radius) Instance.Damage.Detonate(barrel.Index);
            foreach (MapProp prop in Instance._props)
                if (prop.IsAlive && (prop.transform.position - position).sqrMagnitude <= radius * radius) Instance.Damage.BreakProp(prop.Index);
        }
    }
}
