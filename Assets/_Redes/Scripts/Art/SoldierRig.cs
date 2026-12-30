using System.Collections.Generic;
using UnityEngine;
using Redes.Core;
using Redes.Maps;

namespace Redes.Art
{
    /// <summary>
    /// El soldado propio: una sola malla con huesos, armada por codigo (casco, botas, chaleco, mochila, arma) y
    /// animada a partir de puntos de articulacion. Las piernas caminan hacia donde se mueve y el torso sigue
    /// apuntando. Al morir, esos mismos puntos pasan a ser un muneco de trapo que cae y rebota.
    /// </summary>
    public class SoldierRig : MonoBehaviour
    {
        // Articulaciones
        private const int Pelvis = 0, Chest = 1, Head = 2, ShL = 3, ShR = 4, ElL = 5, ElR = 6, HaL = 7, HaR = 8,
                          HipL = 9, HipR = 10, KnL = 11, KnR = 12, FtL = 13, FtR = 14, GunA = 15, GunB = 16, Points = 17;
        // Huesos
        private const int BPelvis = 0, BTorso = 1, BHead = 2, BArmL = 3, BArmR = 4, BForeL = 5, BForeR = 6,
                          BThighL = 7, BThighR = 8, BShinL = 9, BShinR = 10, BFootL = 11, BFootR = 12, BGun = 13, Bones = 14;

        private const float Size = 1.22f;   // se ven un poco mas grandes desde la camara
        private const float Thigh = 0.56f, Shin = 0.56f, UpperArm = 0.46f, Forearm = 0.44f;
        private const float Gravity = 24f, Bounce = 0.48f, Friction = 0.78f, Radius = 0.14f, Step = 1f / 60f;

        private readonly Vector3[] _at = new Vector3[Points], _was = new Vector3[Points];
        private readonly Transform[] _bones = new Transform[Bones];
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
        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();
        private static readonly Collider[] Walls = new Collider[4];
        private static Sprite _blob;

        public bool Dead => _dead;
        public Renderer Body => _skin;

        // Lanzado por los aires (tornado): altura y vuelco del cuerpo entero alrededor de la cintura.
        private float _lift;
        private Quaternion _tumble = Quaternion.identity;
        public int TossState;
        public void Toss(float lift, Quaternion tumble) { _lift = lift; _tumble = tumble; if (lift == 0f && tumble == Quaternion.identity) TossState = 0; }
        /// <summary>Sube en cada apoyo de un pie (para el sonido del paso).</summary>
        public int Steps { get; private set; }

        public static SoldierRig Of(GameObject player) =>
            player.TryGetComponent(out SoldierRig rig) ? rig : player.AddComponent<SoldierRig>();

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
            for (int i = 0; i < Bones; i++)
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
            int variant = ((seat % 8) + 8) % 8, key = variant * 2 + (red ? 1 : 0);
            if (!Meshes.TryGetValue(key, out Mesh mesh) || mesh == null) Meshes[key] = mesh = Model(red ? Pastel.TeamRed : Pastel.TeamBlue, variant);
            _skin.sharedMesh = mesh;
            Animate(0f);
        }

        // ---------------------------------------------------------------- modelo

        private static Mesh Model(int team, int variant)
        {
            int[] vests = { Pastel.Cream, Pastel.Mint, Pastel.Butter, Pastel.Lavender };
            int[] packs = { Pastel.Butter, Pastel.Pink, Pastel.Mint, Pastel.Peach };
            int[] skins = { Pastel.Peach, Pastel.Tan, Pastel.Sand, Pastel.Cocoa };
            int vest = vests[variant % 4], pack = packs[(variant + variant / 4) % 4], skin = skins[(variant * 3 + 1) % 4];
            int helmet = variant % 4, gun = (variant + variant / 4 * 2) % 4;
            var k = new MeshKit();
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

            k.Bone = BPelvis;
            k.Round(V(0f, 0f, 0f), V(0.6f, 0.3f, 0.42f), Pastel.Slate, 0.1f);
            k.Round(V(0f, 0.12f, 0f), V(0.66f, 0.12f, 0.48f), Pastel.Ink, 0.04f);
            k.Round(V(0f, 0.12f, 0.25f), V(0.14f, 0.1f, 0.05f), Pastel.Butter, 0.02f);
            foreach (float s in new[] { -1f, 1f }) k.Round(V(s * 0.3f, 0.02f, 0.16f), V(0.16f, 0.2f, 0.2f), Pastel.Tan, 0.05f);

            k.Bone = BTorso;
            k.Round(V(0f, 0.02f, 0f), V(0.74f, 0.66f, 0.46f), vest, 0.18f);
            k.Round(V(0f, -0.02f, 0.21f), V(0.56f, 0.42f, 0.12f), Pastel.Pebble, 0.05f);            // placa
            k.Round(V(0f, 0.1f, 0.28f), V(0.16f, 0.16f, 0.04f), team, 0.02f);                        // insignia
            foreach (float s in new[] { -1f, 1f })
            {
                k.Round(V(s * 0.17f, -0.16f, 0.29f), V(0.2f, 0.18f, 0.1f), Pastel.Sand, 0.035f);     // cartucheras
                k.Round(V(s * 0.24f, 0.22f, 0.22f), V(0.09f, 0.34f, 0.08f), Pastel.Slate, 0.03f);    // correas
                k.Ball(V(s * 0.46f, 0.26f, 0f), V(0.25f, 0.21f, 0.28f), team, -0.25f);               // hombreras
            }
            k.Round(V(0f, 0.36f, 0f), V(0.34f, 0.12f, 0.34f), Pastel.Slate, 0.05f);                  // cuello
            switch (variant % 4)
            {
                case 0:
                    k.Round(V(0f, 0.04f, -0.35f), V(0.54f, 0.54f, 0.28f), pack, 0.1f);
                    k.Round(V(0f, 0.34f, -0.35f), V(0.6f, 0.16f, 0.22f), Pastel.Moss, 0.08f);
                    break;
                case 1:
                    foreach (float s in new[] { -1f, 1f })
                    {
                        k.Tube(V(s * 0.15f, -0.24f, -0.35f), V(s * 0.15f, 0.26f, -0.35f), 0.14f, 0.14f, pack);
                        k.Ball(V(s * 0.15f, 0.26f, -0.35f), V(0.14f, 0.1f, 0.14f), Pastel.Snow, 0f);
                    }
                    break;
                case 2:
                    k.Round(V(0f, -0.02f, -0.34f), V(0.48f, 0.44f, 0.24f), pack, 0.1f);
                    k.Tube(V(0.18f, 0.18f, -0.36f), V(0.28f, 0.92f, -0.46f), 0.025f, 0.015f, Pastel.Ink, 5);
                    k.Ball(V(0.28f, 0.94f, -0.46f), V(0.07f, 0.07f, 0.07f), Pastel.Lemon);
                    break;
                default:
                    k.Round(V(0f, 0.06f, -0.33f), V(0.62f, 0.4f, 0.2f), pack, 0.09f);
                    k.Tube(V(-0.36f, -0.18f, -0.36f), V(0.36f, -0.18f, -0.36f), 0.13f, 0.13f, Pastel.Sand);
                    break;
            }

            k.Bone = BHead;
            k.Ball(V(0f, -0.04f, 0f), V(0.33f, 0.32f, 0.32f), skin);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Ball(V(s * 0.13f, -0.04f, 0.295f), V(0.07f, 0.09f, 0.05f), Pastel.Snow);
                k.Ball(V(s * 0.125f, -0.045f, 0.335f), V(0.038f, 0.052f, 0.028f), Pastel.Ink);
            }
            foreach (float s in new[] { -1f, 1f }) k.Round(V(s * 0.13f, 0.065f, 0.31f), V(0.13f, 0.035f, 0.04f), Pastel.Bark, 0.012f, Quaternion.Euler(0f, 0f, s * 8f));
            k.Round(V(0f, -0.19f, 0.29f), V(0.13f, 0.035f, 0.04f), Pastel.Berry, 0.012f);
            k.Ball(V(0f, 0.05f, -0.015f), V(0.43f, 0.4f, 0.43f), team, 0f);                           // casco
            k.Tube(V(0f, 0.02f, -0.015f), V(0f, 0.09f, -0.015f), 0.47f, 0.44f, team, 12);
            switch (helmet)
            {
                case 0:   // antiparras sobre el casco
                    k.Round(V(0f, 0.22f, 0.34f), V(0.5f, 0.14f, 0.12f), Pastel.Ink, 0.05f);
                    foreach (float s in new[] { -1f, 1f }) k.Ball(V(s * 0.12f, 0.22f, 0.4f), V(0.085f, 0.06f, 0.04f), Pastel.Sky);
                    break;
                case 1:   // auriculares y microfono
                    foreach (float s in new[] { -1f, 1f }) k.Ball(V(s * 0.42f, -0.02f, 0f), V(0.11f, 0.17f, 0.17f), Pastel.Slate);
                    k.Tube(V(0.42f, -0.1f, 0.06f), V(0.14f, -0.2f, 0.33f), 0.022f, 0.022f, Pastel.Ink, 5);
                    k.Ball(V(0.13f, -0.2f, 0.34f), V(0.05f, 0.04f, 0.04f), Pastel.Lemon);
                    break;
                case 2:   // cresta
                    for (int i = 0; i < 4; i++) k.Round(V(0f, 0.44f - Mathf.Abs(i - 1.2f) * 0.05f, 0.2f - i * 0.15f), V(0.1f, 0.14f, 0.13f), Pastel.Butter, 0.04f);
                    k.Round(V(0f, 0.08f, 0.42f), V(0.6f, 0.07f, 0.2f), team, 0.03f);
                    break;
                default:  // visera y luz
                    k.Round(V(0f, 0.1f, 0.4f), V(0.64f, 0.06f, 0.24f), Pastel.Slate, 0.025f);
                    k.Ball(V(0f, 0.3f, 0.37f), V(0.09f, 0.09f, 0.07f), Pastel.Lemon);
                    break;
            }

            foreach (bool left in new[] { true, false })
            {
                k.Bone = left ? BArmL : BArmR;
                k.Tube(V(0f, 0f, 0f), V(0f, -UpperArm, 0f), 0.14f, 0.12f, vest);
                k.Ball(V(0f, -UpperArm, 0f), V(0.12f, 0.12f, 0.12f), vest);
                k.Bone = left ? BForeL : BForeR;
                k.Tube(V(0f, 0f, 0f), V(0f, -Forearm, 0f), 0.115f, 0.095f, vest);
                k.Tube(V(0f, -Forearm + 0.17f, 0f), V(0f, -Forearm + 0.02f, 0f), 0.14f, 0.14f, team, 10);   // munequera
                k.Ball(V(0f, -Forearm - 0.07f, 0f), V(0.12f, 0.13f, 0.12f), Pastel.Ink);                    // guante

                k.Bone = left ? BThighL : BThighR;
                k.Tube(V(0f, 0.02f, 0f), V(0f, -Thigh, 0f), 0.19f, 0.15f, team);
                k.Round(V(left ? -0.17f : 0.17f, -0.26f, 0f), V(0.09f, 0.24f, 0.2f), Pastel.Tan, 0.035f);    // bolsillo
                k.Bone = left ? BShinL : BShinR;
                k.Ball(V(0f, 0f, 0f), V(0.15f, 0.15f, 0.15f), team);
                k.Tube(V(0f, 0f, 0f), V(0f, -Shin + 0.14f, 0f), 0.15f, 0.13f, team);
                k.Round(V(0f, -0.02f, 0.13f), V(0.2f, 0.2f, 0.1f), Pastel.Pebble, 0.045f);                   // rodillera

                k.Bone = left ? BFootL : BFootR;
                k.Round(V(0f, 0.16f, 0f), V(0.32f, 0.26f, 0.34f), Pastel.Navy, 0.1f);                        // bota
                k.Round(V(0f, 0.11f, 0.13f), V(0.33f, 0.18f, 0.34f), Pastel.Navy, 0.085f);
                k.Round(V(0f, 0.035f, 0.07f), V(0.36f, 0.08f, 0.5f), Pastel.Ink, 0.03f);
                k.Round(V(0f, 0.28f, 0f), V(0.35f, 0.07f, 0.36f), Pastel.Cream, 0.025f);
            }

            k.Bone = BGun;   // +z hacia la boca
            k.Round(V(0f, 0f, 0.3f), V(0.18f, 0.24f, 0.66f), Pastel.Slate, 0.06f);
            k.Round(V(0f, -0.02f, -0.08f), V(0.13f, 0.2f, 0.26f), Pastel.Bark, 0.05f);                        // culata
            k.Round(V(0f, -0.2f, 0.12f), V(0.11f, 0.22f, 0.14f), Pastel.Ink, 0.04f);                          // empunadura
            k.Round(V(0f, 0.04f, 0.3f), V(0.2f, 0.08f, 0.4f), team, 0.025f);
            switch (gun)
            {
                case 0:   // fusil con mira
                    k.Tube(V(0f, 0.02f, 0.6f), V(0f, 0.02f, 1.1f), 0.055f, 0.055f, Pastel.Ink);
                    k.Round(V(0f, -0.22f, 0.4f), V(0.1f, 0.32f, 0.16f), Pastel.Butter, 0.035f, Quaternion.Euler(-18f, 0f, 0f));
                    k.Tube(V(0f, 0.2f, 0.12f), V(0f, 0.2f, 0.46f), 0.06f, 0.075f, Pastel.Ink);
                    break;
                case 1:   // tambor
                    k.Tube(V(-0.11f, -0.17f, 0.42f), V(0.11f, -0.17f, 0.42f), 0.19f, 0.19f, Pastel.Butter, 10);
                    k.Tube(V(0f, 0.02f, 0.6f), V(0f, 0.02f, 0.95f), 0.09f, 0.09f, Pastel.Ink);
                    break;
                case 2:   // cano largo
                    k.Tube(V(0f, 0.02f, 0.6f), V(0f, 0.02f, 1.28f), 0.045f, 0.04f, Pastel.Ink);
                    k.Tube(V(0f, 0.22f, 0.05f), V(0f, 0.22f, 0.62f), 0.08f, 0.1f, Pastel.Teal);
                    k.Ball(V(0f, 0.22f, 0.63f), V(0.09f, 0.09f, 0.03f), Pastel.Sky);
                    break;
                default:  // boca ancha
                    k.Tube(V(0f, 0.02f, 0.6f), V(0f, 0.02f, 0.98f), 0.09f, 0.15f, Pastel.Peach, 10);
                    k.Ball(V(0f, 0.18f, 0.24f), V(0.11f, 0.11f, 0.15f), Pastel.Mint);
                    break;
            }
            return k.Skinned("soldier", Bones);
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
            float thick = bone == BGun ? Size * 1.22f : Size;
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
            Bone(BPelvis, _at[Pelvis], hips);
            Bone(BTorso, (_at[Pelvis] + _at[Chest]) / 2f + torso * new Vector3(0f, 0.05f, 0f), torso);
            Bone(BHead, _at[Head], limp ? Quaternion.LookRotation(torso * Vector3.forward, (_at[Head] - _at[Chest]).normalized)
                                        : face * Quaternion.Euler(_reload >= 0f ? 18f : -_jolt * 20f, 0f, 0f));
            Vector3 ahead = torso * Vector3.forward, walk = limp ? hips * Vector3.forward : legs * Vector3.forward;
            Bone(BArmL, _at[ShL], Along(_at[ShL], _at[ElL], ahead));
            Bone(BArmR, _at[ShR], Along(_at[ShR], _at[ElR], ahead));
            Bone(BForeL, _at[ElL], Along(_at[ElL], _at[HaL], ahead));
            Bone(BForeR, _at[ElR], Along(_at[ElR], _at[HaR], ahead));
            Bone(BThighL, _at[HipL], Along(_at[HipL], _at[KnL], walk));
            Bone(BThighR, _at[HipR], Along(_at[HipR], _at[KnR], walk));
            Bone(BShinL, _at[KnL], Along(_at[KnL], _at[FtL], walk));
            Bone(BShinR, _at[KnR], Along(_at[KnR], _at[FtR], walk));
            // En el suelo las botas siguen a la pierna; de pie van planas.
            Bone(BFootL, _at[FtL], limp ? Along(_at[KnL], _at[FtL], walk) : legs);
            Bone(BFootR, _at[FtR], limp ? Along(_at[KnR], _at[FtR], walk) : legs);
            Vector3 barrel = _at[GunB] - _at[GunA];
            Bone(BGun, _at[GunA], barrel.sqrMagnitude > 0.001f ? Quaternion.LookRotation(barrel.normalized, limp ? Vector3.right : Vector3.up) : face);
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
