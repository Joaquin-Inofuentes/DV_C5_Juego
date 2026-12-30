using System.Collections.Generic;
using UnityEngine;
using Redes.Core;
using Redes.Maps;

namespace Redes.Art
{
    /// <summary>
    /// La animacion de fabrica del soldado: mueve los huesos de la malla (ver SoldierModels) a partir de puntos de
    /// articulacion. Las piernas caminan hacia donde se mueve y el torso sigue
    /// apuntando. Al morir, esos mismos puntos pasan a ser un muneco de trapo que cae y rebota.
    /// </summary>
    public class SoldierRig : MonoBehaviour, ISoldierAnimator
    {
        // Articulaciones
        private const int Pelvis = 0, Chest = 1, Head = 2, ShL = 3, ShR = 4, ElL = 5, ElR = 6, HaL = 7, HaR = 8,
                          HipL = 9, HipR = 10, KnL = 11, KnR = 12, FtL = 13, FtR = 14, GunA = 15, GunB = 16, Points = 17;

        private const float Size = 1.22f;   // se ven un poco mas grandes desde la camara
        private const float Thigh = SoldierBones.Thigh, Shin = SoldierBones.Shin, UpperArm = SoldierBones.UpperArm, Forearm = SoldierBones.Forearm;
        private const float Gravity = 24f, Bounce = 0.48f, Friction = 0.78f, Radius = 0.14f, Step = 1f / 60f;

        private readonly Vector3[] _at = new Vector3[Points], _was = new Vector3[Points];
        private readonly Transform[] _bones = new Transform[SoldierBones.Count];
        private SkinnedMeshRenderer _skin;
        private Transform _root;
        private SpriteRenderer _shadow;

        private Vector3 _lastPosition, _velocity;
        private float _phase, _legYaw, _recoil, _jolt, _reload = -1f, _idle;
        private Vector3 _joltDir;
        private bool _backwards, _dead;
        private float _clock, _floor;
        private int _lastStep;

        private struct Stick { public int A, B; public float Length, Give; }
        private static readonly List<Stick> Sticks = new List<Stick>();
        private static readonly Collider[] Walls = new Collider[4];
        private static Sprite _blob;

        public bool Dead => _dead;
        public void Show(bool visible) { if (_skin != null) _skin.enabled = visible; }

        // Lanzado por los aires (tornado): altura y vuelco del cuerpo entero alrededor de la cintura.
        private float _lift;
        private Quaternion _tumble = Quaternion.identity;
        public int TossState { get; set; }
        public void Toss(float lift, Quaternion tumble) { _lift = lift; _tumble = tumble; if (lift == 0f && tumble == Quaternion.identity) TossState = 0; }
        /// <summary>Sube en cada apoyo de un pie (para el sonido del paso).</summary>
        public int Steps { get; private set; }

        private void Build()
        {
            if (_root != null) return;
            // El modelo importado se apaga entero: el soldado nuevo lo reemplaza.
            var animator = GetComponentInChildren<Animator>(true);
            if (animator != null && animator.transform != transform) animator.gameObject.SetActive(false);
            else if (animator != null) { animator.enabled = false; foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.enabled = false; }

            _root = new GameObject("Soldier").transform;
            _root.SetParent(transform, false);
            Vector3 scale = transform.lossyScale;
            _root.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            for (int i = 0; i < SoldierBones.Count; i++)
            {
                _bones[i] = new GameObject("b" + i).transform;
                _bones[i].SetParent(_root, false);
            }
            _skin = _root.gameObject.AddComponent<SkinnedMeshRenderer>();
            _skin.sharedMaterials = MeshKit.Bright;
            _skin.bones = _bones;
            _skin.rootBone = _root;
            _skin.localBounds = new Bounds(new Vector3(0f, 1.5f, 0f), new Vector3(9f, 6f, 9f));
            _skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _skin.receiveShadows = false;

            var shadow = new GameObject("Blob");
            shadow.transform.SetParent(transform, false);
            _shadow = shadow.AddComponent<SpriteRenderer>();
            _shadow.sprite = Blob();
            _shadow.color = new Color(0.12f, 0.08f, 0.25f, 0.7f);
            _lastPosition = transform.position;
        }

        /// <summary>Uniforme del equipo (casco, hombreras, munequeras y piernas) y variedad segun el puesto.</summary>
        public void Dress(bool red, int seat)
        {
            Build();
            _skin.sharedMesh = SoldierModels.Mesh(red, seat);
            Animate(0f);
        }

        // ---------------------------------------------------------------- golpes

        public void Fire() => _recoil = 1f;

        public void Hurt(Vector3 direction)
        {
            _jolt = 1f;
            _joltDir = direction.sqrMagnitude > 0.01f ? direction.normalized : -transform.forward;
        }

        /// <summary>0..1 durante la recarga; -1 si no esta recargando.</summary>
        public void Reload(float progress) => _reload = progress;

        public void Die(Vector3 direction, float strength = 1f)
        {
            Build();
            if (_dead) return;
            _dead = true;
            _floor = transform.position.y;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : -transform.forward;
            for (int i = 0; i < Points; i++)
            {
                // Lo de arriba sale mas fuerte que los pies: el cuerpo gira en el aire antes de caer.
                float height = Mathf.Clamp01((_at[i].y - _floor) / 2.6f);
                // Los pies casi no se mueven y la cabeza sale fuerte: el cuerpo vuelca y queda tendido.
                Vector3 push = (direction * (0.5f + 12f * height) + Vector3.up * (4.5f + 1.5f * height) + Random.insideUnitSphere * 1.4f) * strength;
                if (i >= GunA) push = direction * 3f + Vector3.up * 7f + Random.insideUnitSphere * 3f;
                if (i == ElL || i == HaL) push += new Vector3(-direction.z, 0.6f, direction.x) * 5f;
                if (i == ElR || i == HaR) push -= new Vector3(-direction.z, -0.6f, direction.x) * 5f;
                _was[i] = _at[i] - push * Step;
            }
            if (Sticks.Count == 0) Link();
        }

        public void Revive()
        {
            _dead = false;
            _jolt = _recoil = 0f;
            _reload = -1f;
            _lastPosition = transform.position;
            _velocity = Vector3.zero;
            if (_root != null) Animate(0f);
        }

        // ---------------------------------------------------------------- animacion

        private void LateUpdate()
        {
            if (_root == null || _skin == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_dead) Fall(dt);
            else Animate(dt);
            _shadow.enabled = _skin.enabled;
            Vector3 center = (_at[Pelvis] + _at[Chest]) / 2f;
            float up = Mathf.Clamp01((center.y - transform.position.y - 0.5f) / 3f);
            _shadow.transform.SetPositionAndRotation(new Vector3(center.x, transform.position.y + 0.07f, center.z), Quaternion.Euler(90f, 0f, 0f));
            Vector3 parent = transform.lossyScale;
            _shadow.transform.localScale = Vector3.one * (2.3f - up) / parent.x;
        }

        /// <summary>Calcula las articulaciones de pie, caminando, apuntando, recargando o golpeado.</summary>
        public void Animate(float dt, Vector3? pretend = null)
        {
            Vector3 position = transform.position;
            if (dt > 0f)
            {
                Vector3 moved = (position - _lastPosition) / dt;
                moved.y = 0f;
                if (moved.magnitude > 30f) moved = Vector3.zero;   // teletransporte o reaparicion
                _velocity = Vector3.Lerp(_velocity, moved, 1f - Mathf.Exp(-14f * dt));
                _lastPosition = position;
            }
            Vector3 velocity = pretend ?? _velocity;
            float speed = velocity.magnitude;
            float run = Mathf.Clamp01(speed / 6f);
            _idle += dt;

            float target = 0f;
            if (speed > 0.4f)
            {
                float angle = Vector3.SignedAngle(transform.forward, velocity, Vector3.up);
                _backwards = Mathf.Abs(angle) > (_backwards ? 95f : 115f);
                target = !_backwards ? angle : angle > 0f ? angle - 180f : angle + 180f;
                _phase += dt * Mathf.Lerp(5.5f, 13f, Mathf.Clamp01(speed / 9f)) * (_backwards ? -1f : 1f);
            }
            else _phase = Mathf.MoveTowards(_phase, Mathf.Round(_phase / Mathf.PI) * Mathf.PI, dt * 8f);
            int step = Mathf.FloorToInt(Mathf.Abs(_phase) / Mathf.PI + 0.5f);
            if (step != _lastStep && speed > 0.4f) Steps++;
            _lastStep = step;
            _legYaw = Mathf.MoveTowardsAngle(_legYaw, target, 600f * dt);
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 7f);
            _jolt = Mathf.MoveTowards(_jolt, 0f, dt * 3.2f);

            Quaternion face = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Quaternion legs = face * Quaternion.Euler(0f, _legYaw, 0f);
            float bob = run * Mathf.Abs(Mathf.Cos(_phase)) * 0.12f - run * 0.05f + Mathf.Sin(_idle * 2.4f) * 0.018f * (1f - run);
            Vector3 lean = speed > 0.4f ? velocity / speed * (0.14f * run) : Vector3.zero;
            Vector3 hit = _joltDir * (Mathf.Sin(_jolt * Mathf.PI) * 0.22f) * _jolt + _joltDir * _jolt * 0.08f;
            hit.y = 0f;
            float side = Mathf.Sin(_phase) * 0.07f * run;

            Vector3 pelvis = position + Vector3.up * (1.14f + bob) + face * new Vector3(side * 0.5f, 0f, 0f);
            Vector3 chest = pelvis + Vector3.up * 0.66f + lean + hit * 0.7f - face * Vector3.forward * (_recoil * 0.05f);
            Quaternion torso = Quaternion.AngleAxis(Mathf.Sin(_phase) * 7f * run, Vector3.up) * face;
            _at[Pelvis] = pelvis;
            _at[Chest] = chest;
            _at[Head] = chest + Vector3.up * (0.62f - (_reload >= 0f ? 0.05f : 0f)) + lean * 0.4f + hit * 0.8f
                        + face * new Vector3(0f, 0f, _reload >= 0f ? 0.1f : 0.02f);
            _at[ShL] = chest + torso * new Vector3(-0.47f, 0.02f, 0f);
            _at[ShR] = chest + torso * new Vector3(0.47f, 0.02f, 0f);

            // Arma: apoyada en el hombro derecho; retrocede al disparar y se ladea al recargar.
            float r = _reload >= 0f ? Mathf.Sin(Mathf.Clamp01(_reload) * Mathf.PI) : 0f;
            Vector3 gun = chest + face * new Vector3(0.2f - r * 0.1f, -0.2f - r * 0.12f + Mathf.Sin(_phase * 2f) * 0.03f * run, 0.4f - _recoil * 0.22f);
            Quaternion aim = face * Quaternion.Euler(-_recoil * 9f + r * 24f, -r * 28f, r * 35f);
            _at[GunA] = gun;
            _at[GunB] = gun + aim * Vector3.forward * 0.9f;

            Vector3 grip = gun + aim * new Vector3(0f, -0.18f, 0.12f);
            Vector3 fore = gun + aim * new Vector3(-0.04f, -0.08f, 0.56f);
            if (_reload >= 0f)
            {
                // La mano izquierda baja al cinturon a buscar el cargador y lo mete.
                float t = Mathf.Clamp01(_reload);
                Vector3 belt = pelvis + face * new Vector3(-0.3f, 0.08f, 0.3f);
                Vector3 mag = gun + aim * new Vector3(0f, -0.3f, 0.4f);
                fore = t < 0.45f ? Vector3.Lerp(fore, belt, t / 0.45f) : t < 0.8f ? Vector3.Lerp(belt, mag, (t - 0.45f) / 0.35f) : Vector3.Lerp(mag, fore, (t - 0.8f) / 0.2f);
            }
            Limb(ShR, ElR, HaR, grip, UpperArm, Forearm + 0.07f, face * new Vector3(0.9f, -0.6f, -0.3f));
            Limb(ShL, ElL, HaL, fore, UpperArm, Forearm + 0.07f, face * new Vector3(-0.9f, -0.6f, 0f));

            _at[HipL] = pelvis + legs * new Vector3(-0.21f, -0.04f, 0f);
            _at[HipR] = pelvis + legs * new Vector3(0.21f, -0.04f, 0f);
            for (int s = 0; s < 2; s++)
            {
                float cycle = _phase + s * Mathf.PI;
                float stride = Mathf.Sin(cycle) * 0.52f * run, lift = Mathf.Max(0f, Mathf.Cos(cycle)) * 0.38f * run;
                float x = s == 0 ? -0.23f : 0.23f;
                Vector3 foot = position + legs * new Vector3(x, lift, stride + (s == 0 ? 0.07f : -0.07f) * (1f - run));
                Limb(s == 0 ? HipL : HipR, s == 0 ? KnL : KnR, s == 0 ? FtL : FtR, foot, Thigh, Shin, legs * Vector3.forward);
            }
            Pose(legs, face, false);
        }

        /// <summary>Cinematica inversa de dos huesos: rodilla o codo segun hacia donde se doblan.</summary>
        private void Limb(int root, int middle, int end, Vector3 target, float a, float b, Vector3 bend)
        {
            Vector3 from = _at[root], to = target - from;
            float distance = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.001f);
            Vector3 dir = to.normalized;
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            Vector3 out_ = Vector3.ProjectOnPlane(bend, dir).normalized;
            _at[middle] = from + dir * along + out_ * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            _at[end] = from + dir * distance;
        }

        private void Bone(int bone, Vector3 position, Quaternion rotation)
        {
            Vector3 feet = transform.position;
            feet.y = _dead ? _floor : feet.y;
            Vector3 placed = feet + (position - feet) * Size;
            if (_lift != 0f || _tumble != Quaternion.identity)
            {
                Vector3 waist = feet + Vector3.up * 1.2f;
                placed = waist + _tumble * (placed - waist) + Vector3.up * _lift;
                rotation = _tumble * rotation;
            }
            _bones[bone].SetPositionAndRotation(placed, rotation);
            float thick = bone == SoldierBones.Gun ? Size * 1.22f : Size;
            _bones[bone].localScale = new Vector3(thick, thick, Size);
        }

        private static Quaternion Along(Vector3 from, Vector3 to, Vector3 forward)
        {
            Vector3 up = (from - to).normalized;
            Vector3 f = Vector3.ProjectOnPlane(forward, up);
            if (f.sqrMagnitude < 0.001f) f = Vector3.ProjectOnPlane(Vector3.forward, up);
            return Quaternion.LookRotation(f.normalized, up);
        }

        private static Quaternion Frame(Vector3 right, Vector3 up)
        {
            Vector3 f = Vector3.Cross(right, up);
            return f.sqrMagnitude < 0.0001f ? Quaternion.identity : Quaternion.LookRotation(f.normalized, up.normalized);
        }

        private void Pose(Quaternion legs, Quaternion face, bool limp)
        {
            Quaternion hips = Frame(_at[HipR] - _at[HipL], _at[Chest] - _at[Pelvis]);
            Quaternion torso = Frame(_at[ShR] - _at[ShL], _at[Chest] - _at[Pelvis]);
            Bone(SoldierBones.Pelvis, _at[Pelvis], hips);
            Bone(SoldierBones.Torso, (_at[Pelvis] + _at[Chest]) / 2f + torso * new Vector3(0f, 0.05f, 0f), torso);
            Bone(SoldierBones.Head, _at[Head], limp ? Quaternion.LookRotation(torso * Vector3.forward, (_at[Head] - _at[Chest]).normalized)
                                        : face * Quaternion.Euler(_reload >= 0f ? 18f : -_jolt * 20f, 0f, 0f));
            Vector3 ahead = torso * Vector3.forward, walk = limp ? hips * Vector3.forward : legs * Vector3.forward;
            Bone(SoldierBones.ArmL, _at[ShL], Along(_at[ShL], _at[ElL], ahead));
            Bone(SoldierBones.ArmR, _at[ShR], Along(_at[ShR], _at[ElR], ahead));
            Bone(SoldierBones.ForeL, _at[ElL], Along(_at[ElL], _at[HaL], ahead));
            Bone(SoldierBones.ForeR, _at[ElR], Along(_at[ElR], _at[HaR], ahead));
            Bone(SoldierBones.ThighL, _at[HipL], Along(_at[HipL], _at[KnL], walk));
            Bone(SoldierBones.ThighR, _at[HipR], Along(_at[HipR], _at[KnR], walk));
            Bone(SoldierBones.ShinL, _at[KnL], Along(_at[KnL], _at[FtL], walk));
            Bone(SoldierBones.ShinR, _at[KnR], Along(_at[KnR], _at[FtR], walk));
            // En el suelo las botas siguen a la pierna; de pie van planas.
            Bone(SoldierBones.FootL, _at[FtL], limp ? Along(_at[KnL], _at[FtL], walk) : legs);
            Bone(SoldierBones.FootR, _at[FtR], limp ? Along(_at[KnR], _at[FtR], walk) : legs);
            Vector3 barrel = _at[GunB] - _at[GunA];
            Bone(SoldierBones.Gun, _at[GunA], barrel.sqrMagnitude > 0.001f ? Quaternion.LookRotation(barrel.normalized, limp ? Vector3.right : Vector3.up) : face);
        }

        // ---------------------------------------------------------------- trapo

        private void Link()
        {
            void S(int a, int b, float give = 1f) => Sticks.Add(new Stick { A = a, B = b, Length = Vector3.Distance(_at[a], _at[b]), Give = give });
            S(Pelvis, Chest); S(Chest, Head); S(Chest, ShL); S(Chest, ShR); S(ShL, ShR); S(Pelvis, ShL); S(Pelvis, ShR);
            S(Pelvis, HipL); S(Pelvis, HipR); S(HipL, HipR); S(Chest, HipL); S(Chest, HipR); S(Pelvis, Head, 0.35f);
            S(ShL, ElL); S(ElL, HaL); S(ShR, ElR); S(ElR, HaR);
            S(HipL, KnL); S(KnL, FtL); S(HipR, KnR); S(KnR, FtR);
            S(GunA, GunB);
            // Flojos: que las rodillas no se metan en el pecho ni se crucen las piernas.
            S(Chest, KnL, 0.06f); S(Chest, KnR, 0.06f); S(KnL, KnR, 0.05f); S(Pelvis, FtL, 0.04f); S(Pelvis, FtR, 0.04f);
            S(Chest, HaL, 0.02f); S(Chest, HaR, 0.02f);
        }

        private void Fall(float dt)
        {
            _clock = Mathf.Min(_clock + dt, 0.1f);
            while (_clock >= Step)
            {
                _clock -= Step;
                for (int i = 0; i < Points; i++)
                {
                    Vector3 v = (_at[i] - _was[i]) * 0.992f;
                    _was[i] = _at[i];
                    _at[i] += v + Vector3.down * (Gravity * Step * Step);
                }
                for (int pass = 0; pass < 6; pass++)
                {
                    foreach (Stick s in Sticks)
                    {
                        Vector3 d = _at[s.B] - _at[s.A];
                        float length = d.magnitude;
                        if (length < 0.001f) continue;
                        Vector3 fix = d * ((length - s.Length) / length * 0.5f * s.Give);
                        _at[s.A] += fix;
                        _at[s.B] -= fix;
                    }
                    for (int i = 0; i < Points; i++)
                    {
                        float low = _floor + (i == Head ? 0.36f : Radius);
                        if (_at[i].y >= low) continue;
                        Vector3 v = _at[i] - _was[i];
                        _at[i].y = low;
                        // Rebota: la velocidad de caida se devuelve hacia arriba, con roce en el piso.
                        float back = v.y < -2.2f * Step ? -v.y * Bounce : 0f;
                        _was[i] = _at[i] - new Vector3(v.x * Friction, back, v.z * Friction);
                    }
                }
                for (int i = 0; i < Points; i++) Wall(i);
            }
            Pose(Quaternion.identity, Quaternion.identity, true);
        }

        private void Wall(int i)
        {
            int found = Physics.OverlapSphereNonAlloc(_at[i], Radius, Walls, 1 << 6, QueryTriggerInteraction.Ignore);
            for (int w = 0; w < found; w++)
            {
                if (!(Walls[w] is BoxCollider || Walls[w] is SphereCollider || Walls[w] is CapsuleCollider)) continue;
                Vector3 near = Walls[w].ClosestPoint(_at[i]), away = _at[i] - near;
                Vector3 v = _at[i] - _was[i];
                if (away.sqrMagnitude < 0.0001f) { _at[i] = _was[i]; _was[i] = _at[i] + v * Bounce; continue; }
                Vector3 n = away.normalized;
                _at[i] = near + n * Radius;
                if (Vector3.Dot(v, n) < 0f) v = Vector3.Reflect(v, n) * Bounce;
                _was[i] = _at[i] - v;
            }
        }

        private static Sprite Blob()
        {
            if (_blob != null) return _blob;
            const int size = 64;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((1f - d) * 2f)));
                }
            t.SetPixels32(pixels);
            t.Apply(false, true);
            return _blob = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
