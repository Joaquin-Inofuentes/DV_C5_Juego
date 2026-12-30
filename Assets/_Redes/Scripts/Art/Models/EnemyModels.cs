using System.Collections.Generic;
using UnityEngine;
using Redes.Maps;
using Redes.Modes;

namespace Redes.Art
{
    /// <summary>
    /// La forma de un enemigo: una sola malla, con los pies en el origen y mirando a +z. El tamano lo pone la vista
    /// (Enemy.Size), no el modelo.
    /// </summary>
    public interface IEnemyModel
    {
        void Build(MeshKit kit, Enemy enemy);
    }

    /// <summary>
    /// Que modelo usa cada enemigo (por su numero en Enemies.All). Para cambiar uno: una clase IEnemyModel y
    /// [RuntimeInitializeOnLoadMethod] static void Add() => EnemyModels.Register(Enemies.Walker, new MiZombie());
    /// </summary>
    public static class EnemyModels
    {
        private static readonly IEnemyModel Default = new BuiltInEnemy();
        private static readonly Dictionary<int, IEnemyModel> Custom = new Dictionary<int, IEnemyModel> { { Enemies.Nest, new BuiltInNest() } };
        private static Mesh[] _meshes;

        public static void Register(int kind, IEnemyModel model)
        {
            Custom[kind] = model;
            if (_meshes != null) _meshes[kind] = null;
        }

        /// <summary>Un solo dibujo por zombie: cuerpo entero en una malla compartida por tipo.</summary>
        public static Mesh Mesh(int kind)
        {
            if (_meshes == null) _meshes = new Mesh[Enemies.Count];
            if (_meshes[kind] != null) return _meshes[kind];
            var kit = new MeshKit();
            (Custom.TryGetValue(kind, out IEnemyModel model) ? model : Default).Build(kit, Enemies.All[kind]);
            return _meshes[kind] = kit.Mesh("Zombie");
        }
    }

    public class BuiltInNest : IEnemyModel
    {
        public void Build(MeshKit kit, Enemy e) =>
            kit.Cylinder(Vector3.zero, 1f, 0.5f, new Color(0.25f, 0.05f, 0.12f), 8)
                .Cylinder(Vector3.zero, 0.65f, 1.4f, e.Skin, 8)
                .Box(new Vector3(0f, 1.6f, 0f), new Vector3(0.6f, 0.6f, 0.6f), new Color(1f, 0.55f, 0.65f));
    }

    /// <summary>Todos los demas: cuerpo segun Enemy.Body y, encima, lo que lo distingue (Enemy.Gear).</summary>
    public class BuiltInEnemy : IEnemyModel
    {
        private static void Box(MeshKit kit, float x, float y, float z, float w, float h, float d, Color color) =>
            kit.Box(new Vector3(x, y, z), new Vector3(w, h, d), color);

        /// <summary>Cuerpo segun la forma y, encima, lo que lo distingue.</summary>
        public void Build(MeshKit kit, Enemy e)
        {
            Color skin = Color.Lerp(e.Skin, Color.white, 0.2f), cloth = Color.Lerp(e.Skin, Color.black, 0.18f), bone = new Color(0.9f, 0.86f, 0.74f), eye = e.Boss ? new Color(1f, 0.15f, 0.1f) : new Color(1f, 0.85f, 0.2f);
            float head = 2.68f, front = 0.18f, back = -0.35f, shoulder = 2.05f;
            switch (e.Body)
            {
                case Body.Crawler:
                    Box(kit, 0f, 0.9f, -0.1f, 0.9f, 0.6f, 1.5f, cloth);
                    for (int x = -1; x <= 1; x += 2) { Box(kit, x * 0.6f, 0.45f, 0.55f, 0.24f, 0.9f, 0.24f, skin); Box(kit, x * 0.55f, 0.4f, -0.75f, 0.28f, 0.8f, 0.3f, skin); }
                    head = 1.3f; front = 0.85f; back = -0.5f; shoulder = 1.3f;
                    break;
                case Body.Beast:
                    Box(kit, 0f, 1.1f, -0.1f, 0.6f, 0.6f, 1.8f, skin);
                    for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) Box(kit, x * 0.3f, 0.45f, z * 0.65f, 0.2f, 0.9f, 0.2f, cloth);
                    head = 1.55f; front = 1f; back = -0.9f; shoulder = 1.4f;
                    break;
                case Body.Fat:
                    Box(kit, -0.35f, 0.45f, 0f, 0.4f, 0.9f, 0.45f, cloth); Box(kit, 0.35f, 0.45f, 0f, 0.4f, 0.9f, 0.45f, cloth);
                    kit.Cylinder(new Vector3(0f, 0.8f, 0f), 0.85f, 1.5f, skin, 9);
                    Box(kit, -0.95f, 1.7f, 0.2f, 0.25f, 0.9f, 0.3f, cloth); Box(kit, 0.95f, 1.7f, 0.2f, 0.25f, 0.9f, 0.3f, cloth);
                    head = 2.55f; back = -0.75f; shoulder = 2.1f;
                    break;
                case Body.Tall:
                    Box(kit, -0.2f, 0.85f, 0f, 0.22f, 1.7f, 0.25f, cloth); Box(kit, 0.2f, 0.85f, 0f, 0.22f, 1.7f, 0.25f, cloth);
                    Box(kit, 0f, 2.25f, 0f, 0.65f, 1.2f, 0.4f, cloth);
                    Box(kit, -0.48f, 1.9f, 0.15f, 0.16f, 1.5f, 0.18f, skin); Box(kit, 0.48f, 1.9f, 0.15f, 0.16f, 1.5f, 0.18f, skin);
                    head = 3.15f; back = -0.25f; shoulder = 2.6f;
                    break;
                case Body.Hulk:
                    Box(kit, -0.4f, 0.55f, 0f, 0.5f, 1.1f, 0.55f, cloth); Box(kit, 0.4f, 0.55f, 0f, 0.5f, 1.1f, 0.55f, cloth);
                    Box(kit, 0f, 1.85f, 0f, 1.7f, 1.5f, 0.95f, skin);
                    Box(kit, -1.15f, 1.55f, 0.35f, 0.5f, 1.8f, 0.55f, cloth); Box(kit, 1.15f, 1.55f, 0.35f, 0.5f, 1.8f, 0.55f, cloth);
                    head = 2.85f; front = 0.4f; back = -0.55f; shoulder = 2.45f;
                    break;
                default:
                    Box(kit, -0.28f, 0.6f, 0f, 0.34f, 1.2f, 0.4f, cloth); Box(kit, 0.28f, 0.6f, 0.15f, 0.34f, 1.2f, 0.4f, cloth);
                    Box(kit, 0f, 1.75f, 0.05f, 1f, 1.15f, 0.6f, cloth);
                    Box(kit, -0.66f, 2.05f, 0.6f, 0.26f, 0.26f, 1.2f, skin); Box(kit, 0.66f, 1.95f, 0.55f, 0.26f, 0.26f, 1.15f, skin);
                    break;
            }
            Box(kit, 0f, head, front, 0.66f, 0.66f, 0.62f, skin);
            for (int x = -1; x <= 1; x += 2)
            {
                kit.Ball(new Vector3(x * 0.16f, head + 0.08f, front + 0.31f), new Vector3(0.15f, x < 0 ? 0.17f : 0.13f, 0.09f), Pastel.Snow);
                kit.Ball(new Vector3(x * 0.15f, head + 0.07f, front + 0.39f), new Vector3(0.07f, 0.08f, 0.05f), e.Boss ? Pastel.Berry : Pastel.Ink);
            }
            Box(kit, 0f, head - 0.18f, front + 0.31f, 0.34f, 0.12f, 0.06f, new Color(0.3f, 0.28f, 0.42f));
            for (int x = -1; x <= 1; x += 2) Box(kit, x * 0.09f, head - 0.15f, front + 0.34f, 0.09f, 0.1f, 0.05f, Color.white);
            switch (e.Gear)
            {
                case Gear.Horns:
                    for (int x = -1; x <= 1; x += 2) { Box(kit, x * 0.34f, head + 0.45f, front, 0.14f, 0.5f, 0.14f, bone); Box(kit, x * 0.48f, head + 0.72f, front, 0.14f, 0.3f, 0.14f, bone); }
                    break;
                case Gear.Spikes:
                    for (int i = -1; i <= 1; i++) Box(kit, i * 0.45f, shoulder + 0.35f, back, 0.18f, 0.7f, 0.18f, bone);
                    break;
                case Gear.Helmet:
                    Box(kit, 0f, head + 0.36f, front, 0.82f, 0.28f, 0.8f, new Color(0.95f, 0.75f, 0.1f));
                    break;
                case Gear.Sacks:
                    kit.Cylinder(new Vector3(-0.35f, shoulder - 0.7f, back - 0.15f), 0.34f, 0.8f, new Color(0.75f, 0.95f, 0.3f), 8)
                        .Cylinder(new Vector3(0.35f, shoulder - 0.45f, back - 0.15f), 0.28f, 0.65f, new Color(0.95f, 0.85f, 0.3f), 8);
                    break;
                case Gear.Hood:
                    Box(kit, 0f, head + 0.12f, front - 0.14f, 0.86f, 0.86f, 0.56f, cloth);
                    break;
                case Gear.Shield:
                    Box(kit, 0f, 1.5f, front + 0.85f, 1.5f, 2f, 0.14f, new Color(0.55f, 0.65f, 0.75f));
                    Box(kit, 0f, 2.1f, front + 0.93f, 0.8f, 0.22f, 0.05f, new Color(0.15f, 0.2f, 0.3f));
                    break;
                case Gear.Tail:
                    Box(kit, 0f, 1f, back - 0.5f, 0.18f, 0.18f, 1f, skin);
                    Box(kit, 0f, 0.7f, back - 1.1f, 0.14f, 0.14f, 0.6f, cloth);
                    break;
                case Gear.LongArm:
                    Box(kit, 0.85f, shoulder, 0.9f, 0.34f, 0.34f, 2.1f, skin);
                    Box(kit, 0.85f, shoulder, 2.05f, 0.55f, 0.55f, 0.4f, cloth);
                    break;
                case Gear.Bell:
                    kit.Cylinder(new Vector3(0f, shoulder + 0.3f, back - 0.2f), 0.55f, 0.9f, new Color(0.85f, 0.65f, 0.2f), 8);
                    break;
                case Gear.Crown:
                    for (int i = 0; i < 5; i++) Box(kit, -0.32f + i * 0.16f, head + 0.45f + (i % 2) * 0.12f, front, 0.1f, 0.32f, 0.1f, new Color(1f, 0.8f, 0.2f));
                    break;
                case Gear.Blades:
                    for (int x = -1; x <= 1; x += 2)
                    {
                        Box(kit, x * 0.85f, shoulder - 0.2f, 1.15f, 0.08f, 0.22f, 1.7f, new Color(0.92f, 0.95f, 1f));
                        Box(kit, x * 0.85f, shoulder + 0.05f, 1.95f, 0.08f, 0.5f, 0.2f, new Color(0.92f, 0.95f, 1f));
                    }
                    break;
                case Gear.Wings:
                    for (int x = -1; x <= 1; x += 2)
                    {
                        Box(kit, x * 0.85f, shoulder + 0.25f, back - 0.1f, 1.1f, 0.6f, 0.08f, cloth);
                        Box(kit, x * 1.55f, shoulder + 0.6f, back - 0.1f, 0.55f, 0.45f, 0.07f, skin);
                    }
                    break;
                case Gear.Lantern:
                    Box(kit, -0.8f, shoulder - 0.9f, 0.7f, 0.36f, 0.5f, 0.36f, new Color(1f, 0.9f, 0.4f));
                    break;
            }
        }
    }
}
