using Redes.Core;
using Redes.Art;
using Redes.Maps;
using UnityEngine;

namespace Redes.Props
{
    public class WoodCrate : PropSkin
    {
        public override MapProp.Sort Sort => MapProp.Sort.Crate;

        public override void Build(MeshKit k, int pick)
        {
            Box(k, 0f, pick % 3 == 0 ? Pastel.Butter : Pastel.Tan);
            if (pick % 3 == 0) Box(k, 1.15f, Pastel.Peach);   // a veces apiladas
        }

        private static void Box(MeshKit k, float y, int wood)
        {
            k.Round(new Vector3(0f, y + 0.57f, 0f), new Vector3(1.12f, 1.12f, 1.12f), wood, 0.12f);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Round(new Vector3(0f, y + 0.57f + s * 0.45f, 0f), new Vector3(1.2f, 0.16f, 1.2f), Pastel.Cocoa, 0.05f);
                k.Round(new Vector3(s * 0.45f, y + 0.57f, 0f), new Vector3(0.16f, 1.2f, 1.2f), Pastel.Cocoa, 0.05f);
            }
        }
    }

    /// <summary>Variante de la caja: un tambor de chapa.</summary>
    public class MetalDrum : PropSkin
    {
        public override MapProp.Sort Sort => MapProp.Sort.Crate;

        public override void Build(MeshKit k, int pick)
        {
            int paint = pick % 3 == 0 ? Pastel.Teal : pick % 3 == 1 ? Pastel.Orange : Pastel.Periwinkle;
            k.Tube(Vector3.zero, new Vector3(0f, 1.35f, 0f), 0.6f, 0.6f, paint, 14);
            foreach (float y in new[] { 0.25f, 0.72f, 1.18f }) k.Tube(new Vector3(0f, y, 0f), new Vector3(0f, y + 0.1f, 0f), 0.66f, 0.66f, Pastel.Snow, 14);
            k.Tube(new Vector3(0.22f, 1.34f, 0f), new Vector3(0.22f, 1.44f, 0f), 0.12f, 0.12f, Pastel.Navy, 8);
        }
    }

    public class FlowerPot : PropSkin
    {
        public override MapProp.Sort Sort => MapProp.Sort.Pot;

        public override void Build(MeshKit k, int pick)
        {
            k.Tube(Vector3.zero, new Vector3(0f, 0.7f, 0f), 0.34f, 0.5f, pick % 2 == 0 ? Pastel.Coral : Pastel.Teal, 10);
            k.Tube(new Vector3(0f, 0.68f, 0f), new Vector3(0f, 0.82f, 0f), 0.56f, 0.56f, Pastel.Cream, 10);
            k.Ball(new Vector3(0f, 0.95f, 0f), new Vector3(0.44f, 0.38f, 0.44f), Pastel.Leaf);
            for (int f = 0; f < 4; f++)
                k.Ball(new Vector3(Mathf.Cos(f * 1.7f) * 0.3f, 1.25f + f % 2 * 0.12f, Mathf.Sin(f * 1.7f) * 0.3f), Vector3.one * 0.14f, f % 2 == 0 ? Pastel.Pink : Pastel.Lemon);
        }
    }

    /// <summary>Variante de la maceta: un cactus.</summary>
    public class CactusPot : PropSkin
    {
        public override MapProp.Sort Sort => MapProp.Sort.Pot;

        public override void Build(MeshKit k, int pick)
        {
            k.Tube(Vector3.zero, new Vector3(0f, 0.55f, 0f), 0.36f, 0.48f, Pastel.Orange, 10);
            k.Tube(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.5f, 0f), 0.24f, 0.2f, Pastel.Lime, 8);
            k.Ball(new Vector3(0f, 1.52f, 0f), Vector3.one * 0.2f, Pastel.Lime);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Tube(new Vector3(0f, 0.95f + s * 0.1f, 0f), new Vector3(s * 0.42f, 1f + s * 0.1f, 0f), 0.11f, 0.11f, Pastel.Lime, 6);
                k.Tube(new Vector3(s * 0.42f, 0.95f + s * 0.1f, 0f), new Vector3(s * 0.42f, 1.35f + s * 0.1f, 0f), 0.11f, 0.09f, Pastel.Lime, 6);
            }
            k.Ball(new Vector3(0f, 1.74f, 0f), Vector3.one * 0.13f, Pastel.Pink);
        }
    }

    public class Balloon : PropSkin
    {
        private static readonly int[] Colors = { Pastel.Pink, Pastel.Sky, Pastel.Lemon, Pastel.Mint, Pastel.Lavender, Pastel.Orange };
        public override MapProp.Sort Sort => MapProp.Sort.Balloon;

        public override void Build(MeshKit k, int pick)
        {
            int color = Colors[pick % Colors.Length];
            k.Tube(Vector3.zero, new Vector3(0f, 1.5f, 0f), 0.02f, 0.02f, Pastel.Snow, 4);
            k.Ball(new Vector3(0f, 2.1f, 0f), new Vector3(0.55f, 0.66f, 0.55f), color);
            k.Ball(new Vector3(-0.18f, 2.38f, -0.4f), new Vector3(0.12f, 0.16f, 0.08f), Pastel.Snow);
            k.Tube(new Vector3(0f, 1.4f, 0f), new Vector3(0f, 1.52f, 0f), 0.14f, 0.04f, color, 6);
            k.Round(new Vector3(0f, 0.1f, 0f), new Vector3(0.36f, 0.2f, 0.36f), Pastel.Slate, 0.08f);
        }

        public override void Dress(GameObject go, int pick) => go.GetComponent<Wobble>().Sway = 5f;
    }

    public class StreetLamp : PropSkin
    {
        public override MapProp.Sort Sort => MapProp.Sort.Lamp;

        public override void Build(MeshKit k, int pick)
        {
            k.Tube(Vector3.zero, new Vector3(0f, 0.25f, 0f), 0.42f, 0.3f, Pastel.Navy, 8);
            k.Tube(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 2.5f, 0f), 0.09f, 0.07f, Pastel.Slate, 6);
            k.Round(new Vector3(0f, 2.75f, 0f), new Vector3(0.55f, 0.55f, 0.55f), Pastel.Lemon, 0.18f);
            k.Tube(new Vector3(0f, 3f, 0f), new Vector3(0f, 3.28f, 0f), 0.46f, 0.08f, Pastel.Berry, 8);
        }
    }

    /// <summary>Torre electrica: chisporrotea sola y, al recibir un tiro, descarga rayos alrededor.</summary>
    public class PowerTower : PropSkin
    {
        public override MapProp.Sort Sort => MapProp.Sort.Tower;

        public override void Build(MeshKit k, int pick)
        {
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    k.Tube(new Vector3(x * 0.55f, 0f, z * 0.55f), new Vector3(x * 0.16f, 2.9f, z * 0.16f), 0.08f, 0.06f, Pastel.Pebble, 5);
            foreach (float y in new[] { 0.9f, 1.9f })
            {
                float w = Mathf.Lerp(1.1f, 0.4f, y / 2.9f);
                k.Round(new Vector3(0f, y, 0f), new Vector3(w, 0.1f, w), Pastel.Lemon, 0.03f);
            }
            k.Tube(new Vector3(0f, 2.8f, 0f), new Vector3(0f, 3.5f, 0f), 0.09f, 0.06f, Pastel.Navy, 6);
            for (int i = 0; i < 3; i++) k.Tube(new Vector3(0f, 2.95f + i * 0.17f, 0f), new Vector3(0f, 3.02f + i * 0.17f, 0f), 0.28f - i * 0.04f, 0.28f - i * 0.04f, Pastel.Sky, 10);
            k.Ball(new Vector3(0f, 3.65f, 0f), Vector3.one * 0.24f, Pastel.Ice);
        }

        public override void Dress(GameObject go, int pick) => go.AddComponent<Sparking>();
    }

    /// <summary>Animacion de la torre: chispas y, cada tanto, un arco corto.</summary>
    public class Sparking : MonoBehaviour
    {
        private float _next;

        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + Random.Range(0.08f, 0.45f);
            Vector3 top = transform.position + Vector3.up * 3.65f;
            GameBus.Emit(new FxRequested(FxKind.Sparks, top, new Color(0.6f, 0.85f, 1f), count: 3));
            GameBus.Emit(new FxRequested(FxKind.Flash, top, new Color(0.45f, 0.7f, 1f, 0.6f), 1.1f, 0.12f));
            if (Random.value < 0.35f) Bolts.Draw(top, top + Random.onUnitSphere * 1.1f, 0.09f, 0.1f);
        }
    }
}
