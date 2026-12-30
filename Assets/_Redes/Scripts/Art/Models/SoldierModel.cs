using System.Collections.Generic;
using UnityEngine;
using Redes.Maps;

namespace Redes.Art
{
    /// <summary>
    /// El esqueleto que comparten la geometria y la animacion del soldado: que hueso es cada parte y cuanto miden
    /// brazos y piernas. Cada hueso tiene su propio origen (hombro, codo, cadera...) y los miembros cuelgan hacia -y.
    /// </summary>
    public static class SoldierBones
    {
        public const int Pelvis = 0, Torso = 1, Head = 2, ArmL = 3, ArmR = 4, ForeL = 5, ForeR = 6,
                         ThighL = 7, ThighR = 8, ShinL = 9, ShinR = 10, FootL = 11, FootR = 12, Gun = 13, Count = 14;
        public const float Thigh = 0.56f, Shin = 0.56f, UpperArm = 0.46f, Forearm = 0.44f;
    }

    /// <summary>La forma del soldado. Solo agrega piezas al kit, pegando cada una a su hueso (kit.Bone).</summary>
    public interface ISoldierModel
    {
        /// <summary>team es la muestra del uniforme (Pastel.TeamRed o TeamBlue); variant va de 0 a 7 segun el puesto.</summary>
        void Build(MeshKit k, int team, int variant);
    }

    /// <summary>
    /// Que modelo de soldado se usa. Para cambiarlo: una clase ISoldierModel y
    /// [RuntimeInitializeOnLoadMethod] static void Add() => SoldierModels.Use(new MiSoldado());
    /// </summary>
    public static class SoldierModels
    {
        private static ISoldierModel _current = new BuiltInSoldier();
        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();

        public static void Use(ISoldierModel model)
        {
            _current = model;
            Meshes.Clear();
        }

        /// <summary>La malla con huesos de ese bando y puesto; se arma una vez y se comparte.</summary>
        public static Mesh Mesh(bool red, int seat)
        {
            int variant = ((seat % 8) + 8) % 8, key = variant * 2 + (red ? 1 : 0);
            if (Meshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            var kit = new MeshKit();
            _current.Build(kit, red ? Pastel.TeamRed : Pastel.TeamBlue, variant);
            return Meshes[key] = kit.Skinned("soldier", SoldierBones.Count);
        }
    }

    /// <summary>El soldado de fabrica: casco, botas, chaleco, mochila y arma.</summary>
    public class BuiltInSoldier : ISoldierModel
    {
        public void Build(MeshKit k, int team, int variant)
        {
            int[] vests = { Pastel.Cream, Pastel.Mint, Pastel.Butter, Pastel.Lavender };
            int[] packs = { Pastel.Butter, Pastel.Pink, Pastel.Mint, Pastel.Peach };
            int[] skins = { Pastel.Peach, Pastel.Tan, Pastel.Sand, Pastel.Cocoa };
            int vest = vests[variant % 4], pack = packs[(variant + variant / 4) % 4], skin = skins[(variant * 3 + 1) % 4];
            int helmet = variant % 4, gun = (variant + variant / 4 * 2) % 4;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

            k.Bone = SoldierBones.Pelvis;
            k.Round(V(0f, 0f, 0f), V(0.6f, 0.3f, 0.42f), Pastel.Slate, 0.1f);
            k.Round(V(0f, 0.12f, 0f), V(0.66f, 0.12f, 0.48f), Pastel.Ink, 0.04f);
            k.Round(V(0f, 0.12f, 0.25f), V(0.14f, 0.1f, 0.05f), Pastel.Butter, 0.02f);
            foreach (float s in new[] { -1f, 1f }) k.Round(V(s * 0.3f, 0.02f, 0.16f), V(0.16f, 0.2f, 0.2f), Pastel.Tan, 0.05f);

            k.Bone = SoldierBones.Torso;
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

            k.Bone = SoldierBones.Head;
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
                k.Bone = left ? SoldierBones.ArmL : SoldierBones.ArmR;
                k.Tube(V(0f, 0f, 0f), V(0f, -SoldierBones.UpperArm, 0f), 0.14f, 0.12f, vest);
                k.Ball(V(0f, -SoldierBones.UpperArm, 0f), V(0.12f, 0.12f, 0.12f), vest);
                k.Bone = left ? SoldierBones.ForeL : SoldierBones.ForeR;
                k.Tube(V(0f, 0f, 0f), V(0f, -SoldierBones.Forearm, 0f), 0.115f, 0.095f, vest);
                k.Tube(V(0f, -SoldierBones.Forearm + 0.17f, 0f), V(0f, -SoldierBones.Forearm + 0.02f, 0f), 0.14f, 0.14f, team, 10);   // munequera
                k.Ball(V(0f, -SoldierBones.Forearm - 0.07f, 0f), V(0.12f, 0.13f, 0.12f), Pastel.Ink);                    // guante

                k.Bone = left ? SoldierBones.ThighL : SoldierBones.ThighR;
                k.Tube(V(0f, 0.02f, 0f), V(0f, -SoldierBones.Thigh, 0f), 0.19f, 0.15f, team);
                k.Round(V(left ? -0.17f : 0.17f, -0.26f, 0f), V(0.09f, 0.24f, 0.2f), Pastel.Tan, 0.035f);    // bolsillo
                k.Bone = left ? SoldierBones.ShinL : SoldierBones.ShinR;
                k.Ball(V(0f, 0f, 0f), V(0.15f, 0.15f, 0.15f), team);
                k.Tube(V(0f, 0f, 0f), V(0f, -SoldierBones.Shin + 0.14f, 0f), 0.15f, 0.13f, team);
                k.Round(V(0f, -0.02f, 0.13f), V(0.2f, 0.2f, 0.1f), Pastel.Pebble, 0.045f);                   // rodillera

                k.Bone = left ? SoldierBones.FootL : SoldierBones.FootR;
                k.Round(V(0f, 0.16f, 0f), V(0.32f, 0.26f, 0.34f), Pastel.Navy, 0.1f);                        // bota
                k.Round(V(0f, 0.11f, 0.13f), V(0.33f, 0.18f, 0.34f), Pastel.Navy, 0.085f);
                k.Round(V(0f, 0.035f, 0.07f), V(0.36f, 0.08f, 0.5f), Pastel.Ink, 0.03f);
                k.Round(V(0f, 0.28f, 0f), V(0.35f, 0.07f, 0.36f), Pastel.Cream, 0.025f);
            }

            k.Bone = SoldierBones.Gun;   // +z hacia la boca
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
        }
    }
}
