using System.Collections.Generic;
using UnityEngine;
using Redes.Maps;
using Redes.Modes;

namespace Redes.Art
{
    /// <summary>
    /// La forma de una tropa o estructura de MOBA y RTS: pies en el origen, mirando a +z. team, dark y steel son los
    /// colores del bando (MeshKit los lleva a la tira).
    /// </summary>
    public interface IUnitModel
    {
        void Build(MeshKit kit, UnitType type, Color team, Color dark, Color steel);
    }

    /// <summary>
    /// Que modelo usa cada tipo. Para cambiar uno: una clase IUnitModel y
    /// [RuntimeInitializeOnLoadMethod] static void Add() => UnitModels.Register(UnitType.Tank, new MiTanque());
    /// </summary>
    public static class UnitModels
    {
        private static readonly IUnitModel Story = new BuiltInStoryUnit();
        private static readonly Dictionary<UnitType, IUnitModel> Models = new Dictionary<UnitType, IUnitModel>
        {
            { UnitType.Soldier, new BuiltInMinion() }, { UnitType.Tank, new BuiltInTank() },
            { UnitType.Tower, new BuiltInTower() }, { UnitType.Core, new BuiltInCore() }
        };

        public static void Register(UnitType type, IUnitModel model) => Models[type] = model;

        public static IUnitModel For(UnitType type) => Models.TryGetValue(type, out IUnitModel model) ? model : Story;
    }

    /// <summary>Subdito de cuerpo a cuerpo: cabezon, con casco del equipo, ojos, escudo y espada.</summary>
    public class BuiltInMinion : IUnitModel
    {
        public void Build(MeshKit kit, UnitType type, Color team, Color dark, Color steel)
        {
            for (int x = -1; x <= 1; x += 2)
                kit.Box(new Vector3(x * 0.18f, 0.24f, 0f), new Vector3(0.24f, 0.4f, 0.28f), dark)
                    .Box(new Vector3(x * 0.18f, 0.08f, 0.08f), new Vector3(0.3f, 0.16f, 0.46f), new Color(0.2f, 0.18f, 0.3f));
            kit.Ball(new Vector3(0f, 0.68f, 0f), new Vector3(0.42f, 0.36f, 0.34f), Pastel.Nearest(team));
            kit.Ball(new Vector3(0f, 1.24f, 0f), new Vector3(0.38f, 0.36f, 0.36f), Pastel.Peach);
            kit.Ball(new Vector3(0f, 1.44f, -0.02f), new Vector3(0.45f, 0.3f, 0.43f), Pastel.Nearest(team));
            for (int x = -1; x <= 1; x += 2)
            {
                kit.Ball(new Vector3(x * 0.14f, 1.22f, 0.34f), new Vector3(0.1f, 0.12f, 0.06f), Pastel.Snow);
                kit.Ball(new Vector3(x * 0.13f, 1.21f, 0.39f), new Vector3(0.05f, 0.07f, 0.04f), Pastel.Ink);
                kit.Tube(new Vector3(x * 0.3f, 1.55f, 0f), new Vector3(x * 0.55f, 1.85f, 0f), 0.09f, 0.01f, Pastel.Cream, 6);
            }
            kit.Box(new Vector3(-0.52f, 0.72f, 0.2f), new Vector3(0.12f, 0.66f, 0.56f), dark)
                .Box(new Vector3(-0.6f, 0.72f, 0.2f), new Vector3(0.05f, 0.24f, 0.24f), Color.white)
                .Box(new Vector3(0.52f, 0.72f, 0.45f), new Vector3(0.1f, 0.1f, 0.9f), new Color(0.85f, 0.88f, 0.95f))
                .Box(new Vector3(0.52f, 0.72f, 0.05f), new Vector3(0.32f, 0.1f, 0.1f), new Color(0.95f, 0.75f, 0.2f));
        }
    }

    /// <summary>Tanque: casco, torreta y canon.</summary>
    public class BuiltInTank : IUnitModel
    {
        public void Build(MeshKit kit, UnitType type, Color team, Color dark, Color steel)
        {
            kit.Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.7f, 0.8f, 2.1f), dark)
                .Box(new Vector3(0f, 1.2f, -0.1f), new Vector3(1.1f, 0.55f, 1.1f), team)
                .Box(new Vector3(0f, 1.25f, 1f), new Vector3(0.22f, 0.22f, 1.5f), steel);
        }
    }

    /// <summary>Torre, con el anillo de su alcance en el piso.</summary>
    public class BuiltInTower : IUnitModel
    {
        public void Build(MeshKit kit, UnitType type, Color team, Color dark, Color steel)
        {
            kit.Cylinder(Vector3.zero, 1.2f, 0.5f, steel, 8).Cylinder(Vector3.zero, 0.7f, 3f, dark, 8)
                .Box(new Vector3(0f, 3.4f, 0f), new Vector3(1.4f, 0.8f, 1.4f), team);
            // Anillo en el piso con el alcance de la torre.
            for (int a = 0; a < 28; a++)
            {
                float angle = a * Mathf.PI * 2f / 28f;
                kit.Box(new Vector3(Mathf.Cos(angle) * 8.5f, 0.06f, Mathf.Sin(angle) * 8.5f), new Vector3(0.7f, 0.04f, 0.2f), team, -angle * Mathf.Rad2Deg + 90f);
            }
        }
    }

    /// <summary>Base de cada bando.</summary>
    public class BuiltInCore : IUnitModel
    {
        public void Build(MeshKit kit, UnitType type, Color team, Color dark, Color steel)
        {
            kit.Cylinder(Vector3.zero, 2.2f, 0.8f, steel, 10).Cylinder(Vector3.zero, 1.4f, 2.2f, dark, 10)
                .Box(new Vector3(0f, 3f, 0f), new Vector3(1.6f, 1.6f, 1.6f), team, 45f);
        }
    }

    /// <summary>Las tropas de la historia: cada tipo con su silueta, para saber de lejos quien viene.</summary>
    public class BuiltInStoryUnit : IUnitModel
    {
        public void Build(MeshKit kit, UnitType type, Color team, Color dark, Color steel)
        {
            Color skin = new Color(0.95f, 0.8f, 0.6f), black = new Color(0.1f, 0.1f, 0.12f), yellow = new Color(1f, 0.85f, 0.15f), white = new Color(0.95f, 0.97f, 1f), olive = new Color(0.35f, 0.4f, 0.2f);
            void Box(float x, float y, float z, float w, float h, float d, Color c) => kit.Box(new Vector3(x, y, z), new Vector3(w, h, d), c);
            void Man(float wide, Color body, Color head)
            {
                // Piernas sueltas (se balancean), botas, torso y hombreras del equipo.
                for (int x = -1; x <= 1; x += 2)
                {
                    Box(x * 0.19f * wide, 0.33f, 0f, 0.27f * wide, 0.55f, 0.3f, team);
                    Box(x * 0.19f * wide, 0.09f, 0.07f, 0.32f * wide, 0.18f, 0.48f, black);
                    Box(x * 0.45f * wide, 1.02f, 0f, 0.3f, 0.24f, 0.4f, team);
                }
                Box(0f, 0.85f, 0f, 0.72f * wide, 0.56f, 0.46f, body);
                Box(0f, 1.4f, 0f, 0.55f, 0.55f, 0.55f, head);
                for (int x = -1; x <= 1; x += 2)
                {
                    kit.Ball(new Vector3(x * 0.13f, 1.45f, 0.27f), new Vector3(0.1f, 0.12f, 0.06f), Pastel.Snow);
                    kit.Ball(new Vector3(x * 0.125f, 1.44f, 0.325f), new Vector3(0.05f, 0.065f, 0.035f), Pastel.Ink);
                }
            }
            switch (type)
            {
                case UnitType.Rifleman: Man(1f, dark, team); Box(0.4f, 0.95f, 0.6f, 0.12f, 0.16f, 1.7f, black); Box(0f, 1.75f, 0f, 0.65f, 0.18f, 0.65f, olive); break;
                case UnitType.Grenadier: Man(1.3f, olive, team); for (int n = -1; n <= 1; n++) Box(n * 0.28f, 0.75f, 0.3f, 0.22f, 0.22f, 0.22f, black); Box(0.6f, 1.3f, 0.1f, 0.34f, 0.34f, 0.34f, yellow); break;
                case UnitType.Shotgunner: Man(1.2f, team, skin); Box(0f, 1.8f, 0f, 0.66f, 0.2f, 0.66f, dark); Box(0.32f, 0.95f, 0.75f, 0.14f, 0.14f, 1.2f, black); Box(0.5f, 0.95f, 0.75f, 0.14f, 0.14f, 1.2f, black); Box(0.41f, 0.9f, 0.25f, 0.34f, 0.22f, 0.4f, new Color(0.45f, 0.28f, 0.16f)); for (int n = -1; n <= 1; n++) Box(n * 0.2f, 0.85f + n * 0.1f, 0.27f, 0.12f, 0.2f, 0.06f, new Color(0.9f, 0.2f, 0.2f)); break;
                case UnitType.Medic: Man(1f, white, skin); Box(0f, 1.78f, 0f, 0.62f, 0.2f, 0.62f, white); Box(0f, 0.8f, 0.26f, 0.45f, 0.14f, 0.04f, Color.red); Box(0f, 0.8f, 0.26f, 0.14f, 0.45f, 0.04f, Color.red); Box(0f, 1.95f, 0f, 0.3f, 0.12f, 0.12f, team); break;
                case UnitType.Kamikaze: Man(0.8f, team, skin); Box(0f, 0.75f, 0.35f, 0.75f, 0.45f, 0.3f, yellow); Box(0f, 0.75f, 0.52f, 0.16f, 0.16f, 0.06f, Color.red); Box(-0.5f, 1.2f, 0.2f, 0.16f, 0.16f, 0.9f, skin); Box(0.5f, 1.2f, 0.2f, 0.16f, 0.16f, 0.9f, skin); break;
                case UnitType.Hound:
                    Box(0f, 0.6f, 0f, 0.45f, 0.45f, 1.3f, black); Box(0f, 0.95f, 0.75f, 0.4f, 0.4f, 0.5f, black); Box(0f, 0.88f, 1.1f, 0.2f, 0.18f, 0.3f, team); Box(0f, 0.95f, -0.8f, 0.12f, 0.12f, 0.6f, black);
                    for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) Box(x * 0.22f, 0.2f, z * 0.45f, 0.14f, 0.45f, 0.14f, dark);
                    break;
                case UnitType.Robot:
                    Box(-0.35f, 0.45f, 0f, 0.35f, 0.9f, 0.4f, steel); Box(0.35f, 0.45f, 0f, 0.35f, 0.9f, 0.4f, steel); Box(0f, 1.45f, 0f, 1.3f, 1.1f, 0.8f, steel); Box(0f, 2.25f, 0f, 0.6f, 0.45f, 0.55f, dark);
                    Box(0f, 2.28f, 0.3f, 0.45f, 0.1f, 0.05f, Color.red); Box(-0.85f, 1.4f, 0.3f, 0.3f, 0.3f, 1f, black); Box(0.85f, 1.4f, 0.3f, 0.3f, 0.3f, 1f, black); Box(0f, 1.5f, 0.42f, 0.4f, 0.4f, 0.05f, team);
                    break;
                case UnitType.Shielder: Man(1.1f, dark, team); Box(0f, 1f, 0.65f, 1.6f, 1.7f, 0.14f, new Color(0.6f, 0.75f, 0.85f)); Box(0f, 1.45f, 0.74f, 0.9f, 0.16f, 0.04f, black); Box(0f, 0.55f, 0.74f, 1.3f, 0.2f, 0.04f, team); break;
                case UnitType.Sniper: Man(0.75f, olive, olive); Box(0.3f, 1.1f, 0.9f, 0.1f, 0.1f, 2.6f, black); Box(0.3f, 1.3f, 0.5f, 0.16f, 0.16f, 0.4f, black); Box(0f, 1.45f, 0.29f, 0.4f, 0.1f, 0.03f, team); Box(0f, 0.9f, -0.3f, 0.9f, 1.2f, 0.12f, olive); break;
                case UnitType.Engineer: Man(1.1f, new Color(0.9f, 0.55f, 0.1f), skin); Box(0f, 1.78f, 0f, 0.7f, 0.22f, 0.7f, yellow); Box(0f, 0.9f, -0.45f, 0.65f, 0.7f, 0.35f, dark); Box(0.55f, 0.8f, 0.4f, 0.14f, 0.14f, 0.9f, steel); break;
                case UnitType.Mine: kit.Cylinder(Vector3.zero, 0.45f, 0.18f, black, 8); Box(0f, 0.25f, 0f, 0.18f, 0.14f, 0.18f, team); for (int n = 0; n < 4; n++) { float a = n * Mathf.PI / 2f; Box(Mathf.Cos(a) * 0.4f, 0.2f, Mathf.Sin(a) * 0.4f, 0.1f, 0.18f, 0.1f, yellow); } break;
                case UnitType.Drone:
                    Box(0f, 2.2f, 0f, 0.5f, 0.25f, 0.5f, steel); Box(0f, 2.2f, 0f, 1.7f, 0.06f, 0.12f, black); Box(0f, 2.2f, 0f, 0.12f, 0.06f, 1.7f, black); Box(0f, 2.05f, 0.3f, 0.14f, 0.14f, 0.3f, team);
                    for (int x = -1; x <= 1; x += 2) { Box(x * 0.85f, 2.3f, 0f, 0.55f, 0.03f, 0.55f, white); Box(0f, 2.3f, x * 0.85f, 0.55f, 0.03f, 0.55f, white); }
                    break;
                case UnitType.Officer: Man(1f, black, skin); Box(0f, 1.78f, 0f, 0.75f, 0.14f, 0.75f, team); Box(0f, 1.9f, 0f, 0.5f, 0.18f, 0.5f, black); Box(-0.5f, 1.6f, -0.2f, 0.08f, 2.2f, 0.08f, steel); Box(-0.5f, 2.45f, 0.15f, 0.04f, 0.45f, 0.7f, team); Box(0f, 1.1f, 0.25f, 0.2f, 0.2f, 0.04f, yellow); break;
                case UnitType.Carrier:
                    Box(0f, 1f, 0f, 1.5f, 1.1f, 2f, dark); Box(0f, 1.75f, -0.3f, 1.2f, 0.6f, 1.1f, team); Box(0f, 0.9f, 1.05f, 0.9f, 0.7f, 0.1f, black);
                    for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z++) Box(x * 0.95f, 0.3f, z * 0.7f, 0.22f, 0.6f, 0.3f, steel);
                    break;
                case UnitType.Mortar: kit.Cylinder(Vector3.zero, 0.9f, 0.35f, steel, 8); Box(0f, 0.9f, 0f, 0.45f, 1.2f, 0.45f, dark); Box(0f, 1.7f, 0.25f, 0.55f, 0.55f, 0.9f, black); Box(-0.7f, 0.6f, -0.3f, 0.3f, 0.9f, 0.3f, team); Box(-0.7f, 1.2f, -0.3f, 0.35f, 0.35f, 0.35f, skin); break;
                case UnitType.General:
                    Box(-0.5f, 0.6f, 0f, 0.5f, 1.2f, 0.55f, black); Box(0.5f, 0.6f, 0f, 0.5f, 1.2f, 0.55f, black); Box(0f, 1.95f, 0f, 1.8f, 1.5f, 1f, dark); Box(0f, 3.05f, 0f, 0.8f, 0.7f, 0.75f, steel);
                    Box(0f, 3.1f, 0.4f, 0.6f, 0.14f, 0.05f, Color.red); Box(-1.25f, 2.5f, 0f, 0.7f, 0.45f, 0.9f, yellow); Box(1.25f, 2.5f, 0f, 0.7f, 0.45f, 0.9f, yellow);
                    Box(1.15f, 1.6f, 0.7f, 0.5f, 0.5f, 1.8f, black); Box(0f, 1.9f, -0.6f, 1.6f, 2.2f, 0.12f, team); for (int n = -2; n <= 2; n++) Box(n * 0.18f, 3.55f + (n & 1) * 0.12f, 0f, 0.1f, 0.35f, 0.1f, yellow);
                    break;
            }
        }
    }
}
