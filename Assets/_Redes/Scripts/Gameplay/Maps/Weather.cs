using Redes.Art;
using System.Collections.Generic;
using Redes.Core;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Maps
{
    /// <summary>
    /// Clima de los mapas armados: rios que frenan y arrastran, rayos con aviso y tornados. Donde y cuando sale del
    /// numero del mapa y del reloj de la partida, asi todos los equipos ven lo mismo sin mandar nada; el dano y el
    /// agarre los decide solo el anfitrion.
    /// </summary>
    public class Weather : MonoBehaviour
    {
        /// <summary>Estados de NetworkPlayer.HeldBy que pone el clima (los zombies usan positivos).</summary>
        public const int Whirled = -100, Thrown = -101, Floored = -102;
        public static bool Carries(int heldBy) => heldBy <= Whirled;

        private const float StrikeEvery = 5.5f, StrikeWarning = 1.4f, StrikeRadius = 2.4f;
        private const float TwisterEvery = 24f, TwisterFirst = 9f, TwisterLasts = 11f, TwisterGrab = 2.2f;
        private const float HoldSeconds = 4f, FlightSeconds = 0.75f, FloorSeconds = 0.9f;
        private const float RiverWide = 4.4f;

        private int _seed;
        private bool _river, _storm, _twister;
        private float _riverX;
        private Vector3 _center;

        private class Grip { public float Since, NextHurt; public Vector3 Away; }
        private readonly Dictionary<NetworkPlayer, Grip> _grips = new Dictionary<NetworkPlayer, Grip>();
        private readonly Dictionary<NetworkPlayer, float> _safe = new Dictionary<NetworkPlayer, float>();
        private int _struck = -1, _flashed = -1;
        private float _nextWreck;
        private Transform _funnel, _warn, _warnFill;

        public static Weather Create(MapDirector map, Vector3 center)
        {
            int id = (int)map.Id;
            bool forced = int.TryParse(RedesLog.ReadArgument("-clima"), out int kind);
            if (!forced)
            {
                Mode mode = MatchSetup.Active;
                if (map.Id == MapId.City || map.Id == MapId.TrainYard || MatchSetup.War || mode == Mode.Escort) return null;
                kind = 1 + id % 3;
            }
            var weather = map.gameObject.AddComponent<Weather>();
            weather._seed = id * 7919 + 31;
            weather._center = center;
            weather._river = kind == 1;
            weather._storm = kind == 1 || kind == 3;
            weather._twister = kind == 2;
            weather._riverX = (float)(new System.Random(weather._seed).NextDouble() * 2.0 - 1.0);
            if (weather._river) weather.BuildRiver();
            return weather;
        }

        // ---------------------------------------------------------------- rio

        private float RiverAt(float z) => _riverX + Mathf.Sin(z * 0.23f + _seed % 7) * 2.6f;

        public bool InRiver(Vector3 position)
        {
            if (!_river) return false;
            Vector3 at = position - _center;
            return Mathf.Abs(at.x - RiverAt(at.z)) < RiverWide / 2f;
        }

        /// <summary>El agua frena y arrastra hacia abajo de la corriente.</summary>
        public Vector3 Water(Vector3 position, Vector3 velocity) => InRiver(position) ? velocity * 0.6f + Vector3.back * 1.6f : velocity;

        private void BuildRiver()
        {
            var water = new MeshKit();
            var foam = new MeshKit();
            for (float z = -16f; z <= 16f; z += 1f)
            {
                float x = RiverAt(z), next = RiverAt(z + 1f), yaw = Mathf.Atan2(next - x, 1f) * Mathf.Rad2Deg;
                Vector3 at = _center + new Vector3((x + next) / 2f, 0.02f, z + 0.5f);
                water.Box(at, new Vector3(RiverWide, 0.04f, 1.25f), new Color(0.36f, 0.75f, 0.98f), yaw);
                for (int s = -1; s <= 1; s += 2) foam.Box(at + new Vector3(s * RiverWide / 2f, 0.03f, 0f), new Vector3(0.22f, 0.05f, 1.2f), Color.white, yaw);
            }
            water.Build("River", transform);
            foam.Build("Foam", transform);
        }

        // ---------------------------------------------------------------- calendario

        private Vector3 StrikeSpot(int n)
        {
            var random = new System.Random(_seed + n * 613);
            return _center + new Vector3((float)random.NextDouble() * 34f - 17f, 0f, (float)random.NextDouble() * 24f - 12f);
        }

        private bool Twister(float time, out Vector3 spot)
        {
            spot = default;
            if (!_twister || time < TwisterFirst) return false;
            int n = Mathf.FloorToInt((time - TwisterFirst) / TwisterEvery);
            float into = time - TwisterFirst - n * TwisterEvery;
            if (into > TwisterLasts) return false;
            var random = new System.Random(_seed + n * 977);
            float from = random.Next(2) == 0 ? -19f : 19f, z0 = random.Next(-10, 11), z1 = random.Next(-10, 11);
            float k = into / TwisterLasts;
            spot = _center + new Vector3(Mathf.Lerp(from, -from, k), 0f, Mathf.Lerp(z0, z1, k) + Mathf.Sin(into * 1.7f) * 2.5f);
            return true;
        }

        // ---------------------------------------------------------------- anfitrion

        public void HostTick(float time, float delta)
        {
            if (_storm)
            {
                int n = Mathf.FloorToInt(time / StrikeEvery);
                if (n > 0 && n != _struck && time - n * StrikeEvery >= StrikeWarning)
                {
                    _struck = n;
                    Vector3 spot = StrikeSpot(n);
                    MapDirector.Blast(spot, StrikeRadius, 40, -1);
                    if (InRiver(spot))   // en el agua la corriente electrica recorre todo el rio
                        foreach (NetworkPlayer p in PlayerRegistry.All)
                            if (Alive(p) && InRiver(p.transform.position)) p.Health.TakeHazard(18, Vector3.up);
                }
            }

            bool blowing = Twister(time, out Vector3 eye);
            if (blowing)
            {
                foreach (NetworkPlayer p in PlayerRegistry.All)
                {
                    if (!Alive(p) || p.HeldBy != 0 || Flat(p.transform.position - eye).sqrMagnitude > TwisterGrab * TwisterGrab) continue;
                    if (_safe.TryGetValue(p, out float until) && time < until) continue;
                    p.HeldBy = Whirled;
                    p.Escape = 0;
                    float angle = Random.value * Mathf.PI * 2f;
                    _grips[p] = new Grip { Since = time, Away = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) };
                }
                if (time >= _nextWreck)
                {
                    _nextWreck = time + 0.4f;
                    MapDirector.Instance?.Damage.Wreck(eye, 1.8f);
                    Modes.Zombies.Blast(eye, 1.8f, 8, -1);
                }
            }

            List<NetworkPlayer> free = null;
            foreach (var entry in _grips)
            {
                NetworkPlayer p = entry.Key;
                Grip grip = entry.Value;
                float held = time - grip.Since;
                bool shaken = Alive(p) && p.HeldBy == Whirled && p.Escape >= Modes.HordeGrabs.MashNeeded;
                if (shaken || !Alive(p) || !Carries(p.HeldBy) || held >= HoldSeconds + FlightSeconds + FloorSeconds) { (free ?? (free = new List<NetworkPlayer>())).Add(p); continue; }
                if (held < HoldSeconds && blowing)
                {
                    float spin = time * 7f + p.Seat * 1.7f;
                    Vector3 orbit = eye + new Vector3(Mathf.Cos(spin), 0f, Mathf.Sin(spin)) * 1.3f;
                    p.HeldBy = Whirled;
                    p.Pull = Vector3.ClampMagnitude(Flat(orbit - p.transform.position) * 9f, 16f);
                    if (time >= grip.NextHurt) { grip.NextHurt = time + 0.6f; p.Health.TakeHazard(5, Vector3.up); }
                }
                else if (held < HoldSeconds + FlightSeconds)
                {
                    p.HeldBy = Thrown;
                    p.Pull = grip.Away * 14f;
                }
                else
                {
                    p.HeldBy = Floored;
                    p.Pull = Vector3.zero;
                }
            }
            if (free == null) return;
            foreach (NetworkPlayer p in free)
            {
                _grips.Remove(p);
                _safe[p] = time + 5f;
                if (p != null && p.IsSpawned && Carries(p.HeldBy)) { p.HeldBy = 0; p.Pull = Vector3.zero; }
            }
        }

        private static bool Alive(NetworkPlayer p) => p != null && p.Object != null && p.Object.IsValid && p.Health.IsAlive;
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------------------------------------------------------------- dibujo (todos los equipos)

        private readonly Dictionary<NetworkPlayer, float> _since = new Dictionary<NetworkPlayer, float>();

        public void Draw(float time)
        {
            if (_river && Random.value < Time.deltaTime * 14f)
            {
                float z = Random.Range(-15f, 15f);
                GameBus.Emit(new FxRequested(FxKind.Mote, _center + new Vector3(RiverAt(z) + Random.Range(-1.8f, 1.8f), 0.15f, z), new Color(0.9f, 0.97f, 1f, 0.8f), 0.22f, 0.5f, way: Vector3.back * 2.5f));
            }
            if (_storm) Strikes(time);
            if (_twister) Funnel(time);
            Bodies();
        }

        private void Strikes(float time)
        {
            if (_warn == null)
            {
                _warn = new MeshKit().Cylinder(Vector3.zero, StrikeRadius, 0.04f, Color.white, 24).Build("Strike Warning", transform, MeshKit.Glow(new Color(0.55f, 0.5f, 0.1f))).transform;
                _warnFill = new MeshKit().Cylinder(Vector3.zero, StrikeRadius, 0.06f, Color.white, 24).Build("Strike Fill", transform, MeshKit.Glow(new Color(1f, 0.9f, 0.2f))).transform;
            }
            int n = Mathf.FloorToInt(time / StrikeEvery);
            float into = time - n * StrikeEvery;
            bool warning = n > 0 && into < StrikeWarning;
            _warn.gameObject.SetActive(warning);
            _warnFill.gameObject.SetActive(warning);
            if (warning)
            {
                Vector3 spot = StrikeSpot(n);
                _warn.position = spot + Vector3.up * 0.04f;
                _warnFill.position = spot + Vector3.up * 0.06f;
                float grow = into / StrikeWarning;
                _warnFill.localScale = new Vector3(grow, 1f, grow);
                if (Random.value < Time.deltaTime * 20f) GameBus.Emit(new FxRequested(FxKind.Sparks, spot + Vector3.up * 0.3f, new Color(1f, 0.95f, 0.5f), count: 2));
            }
            if (n > 0 && n != _flashed && into >= StrikeWarning && into < StrikeWarning + 0.5f)
            {
                _flashed = n;
                Vector3 spot = StrikeSpot(n);
                Bolts.Draw(spot + new Vector3(Random.Range(-3f, 3f), 18f, 3f), spot, 0.55f, 0.28f);
                GameBus.Emit(new FxRequested(FxKind.Sparks, spot + Vector3.up * 0.5f, new Color(0.8f, 0.9f, 1f), count: 40));
                GameBus.Emit(new FxRequested(FxKind.Ring, spot, new Color(1f, 1f, 0.7f, 0.9f), StrikeRadius * 2.4f, 0.4f));
                Redes.Art.LightRig.Flash(spot, 14f, new Color(1.2f, 1.2f, 1.6f), 0.3f);
                GameBus.Emit(new ShakeRequested(0.25f, 0.2f));
            }
        }

        private void Funnel(float time)
        {
            bool blowing = Twister(time, out Vector3 eye);
            if (_funnel == null)
            {
                if (!blowing) return;
                _funnel = new GameObject("Twister").transform;
                _funnel.SetParent(transform, false);
                for (int i = 0; i < 7; i++)
                {
                    float r = 0.45f + i * 0.3f;
                    var ring = new MeshKit();
                    for (int a = 0; a < 9; a++)
                    {
                        float angle = a * Mathf.PI * 2f / 9f;
                        ring.Box(new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r), new Vector3(r * 0.55f, 0.16f, 0.16f), i % 2 == 0 ? Color.white : new Color(0.7f, 0.75f, 0.85f), -angle * Mathf.Rad2Deg + 90f);
                    }
                    ring.Build("Ring " + i, _funnel).transform.localPosition = new Vector3(0f, 0.3f + i * 0.62f, 0f);
                }
            }
            _funnel.gameObject.SetActive(blowing);
            if (!blowing) return;
            _funnel.position = eye;
            for (int i = 0; i < _funnel.childCount; i++)
            {
                Transform ring = _funnel.GetChild(i);
                ring.localRotation = Quaternion.Euler(0f, Time.time * (620f - i * 50f), 0f);
                ring.localPosition = new Vector3(Mathf.Sin(Time.time * 4f + i * 0.6f) * 0.14f * i, ring.localPosition.y, 0f);
            }
            for (int i = 0; i < 3; i++)
            {
                float angle = Random.value * Mathf.PI * 2f, r = Random.Range(0.6f, 2.6f);
                Vector3 round = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                GameBus.Emit(new FxRequested(FxKind.Mote, eye + round * r + Vector3.up * Random.Range(0.2f, 4f), new Color(0.9f, 0.92f, 1f, 0.7f), Random.Range(0.15f, 0.4f), 0.35f, way: Vector3.Cross(Vector3.up, round) * 9f + Vector3.up * 2f));
            }
            if (Random.value < Time.deltaTime * 25f) GameBus.Emit(new FxRequested(FxKind.Puff, eye + Random.insideUnitSphere, new Color(0.85f, 0.85f, 0.9f, 0.5f), 1.2f));
            if (Random.value < Time.deltaTime * 12f) GameBus.Emit(new FxRequested(FxKind.Chips, eye + Vector3.up, new Color(0.85f, 0.65f, 0.4f), count: 3));
        }

        /// <summary>El soldado atrapado gira en el aire, sale volando, cae y se levanta.</summary>
        private void Bodies()
        {
            foreach (NetworkPlayer p in PlayerRegistry.All)
            {
                if (p == null || p.Object == null || !p.Object.IsValid) continue;
                var rig = p.GetComponentInChildren<Redes.Art.ISoldierAnimator>();
                if (rig == null) continue;
                int state = p.HeldBy;
                if (!Carries(state) || !p.Health.IsAlive) { _since.Remove(p); rig.Toss(0f, Quaternion.identity); continue; }
                int key = state;
                if (!_since.TryGetValue(p, out float since) || rig.TossState != key) { since = Time.time; _since[p] = since; rig.TossState = key; }
                float t = Time.time - since;
                if (state == Whirled)
                    rig.Toss(Mathf.Min(2.2f, t * 3f) + Mathf.Sin(Time.time * 9f) * 0.25f, Quaternion.Euler(Mathf.Sin(Time.time * 6f) * 40f, Time.time * 620f, Mathf.Cos(Time.time * 5f) * 55f));
                else if (state == Thrown)
                {
                    float k = Mathf.Clamp01(t / FlightSeconds);
                    rig.Toss((1f - k * k) * 2.2f + Mathf.Sin(k * Mathf.PI) * 0.8f - k * 0.7f, Quaternion.AngleAxis(k * 450f, Vector3.right));
                }
                else
                {
                    float up = Mathf.Clamp01((t - FloorSeconds * 0.45f) / (FloorSeconds * 0.55f));
                    rig.Toss(Mathf.Lerp(-0.7f, 0f, up), Quaternion.AngleAxis(Mathf.Lerp(90f, 0f, up * up), Vector3.right));
                }
            }
        }
    }

    /// <summary>Un rayo quebrado que dura un instante.</summary>
    public class Bolts : MonoBehaviour
    {
        // Pool: los rayos se apagan y se vuelven a usar, sin crear ni destruir objetos en plena tormenta.
        private static readonly System.Collections.Generic.Stack<Bolts> Idle = new System.Collections.Generic.Stack<Bolts>();
        private const int Points = 10;

        private float _until, _width;
        private LineRenderer _line;

        private static Bolts Rent()
        {
            while (Idle.Count > 0)
            {
                Bolts old = Idle.Pop();
                if (old != null) { old.gameObject.SetActive(true); return old; }
            }
            var go = new GameObject("Bolt");
            var bolt = go.AddComponent<Bolts>();
            bolt._line = go.AddComponent<LineRenderer>();
            bolt._line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bolt._line.sharedMaterial = MeshKit.Glow(new Color(0.75f, 0.9f, 1f));
            bolt._line.positionCount = Points;
            return bolt;
        }

        public static void Draw(Vector3 from, Vector3 to, float width, float seconds)
        {
            Bolts bolt = Rent();
            LineRenderer line = bolt._line;
            line.widthMultiplier = width;
            float jag = (to - from).magnitude * 0.07f;
            for (int i = 0; i < Points; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (Points - 1f));
                if (i > 0 && i < Points - 1) p += Random.insideUnitSphere * jag;
                line.SetPosition(i, p);
            }
            bolt._width = width;
            bolt._until = Time.time + seconds;
        }

        private void Update()
        {
            _line.widthMultiplier = _width * (Random.value < 0.3f ? 0.35f : 1f);
            if (Time.time <= _until) return;
            gameObject.SetActive(false);
            Idle.Push(this);
        }
    }
}
