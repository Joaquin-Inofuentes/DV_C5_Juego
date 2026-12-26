using UnityEngine;

namespace Redes.Views
{
    /// <summary>Builds the blood, ground-splat and debris particle templates that VFXManager pools.</summary>
    public static class ParticleFactory
    {
        public static ParticleSystem CreateBloodBurst(Material material, Transform parent)
        {
            ParticleSystem system = Create("BloodBurstTemplate", material, parent, ParticleSystemRenderMode.Billboard);
            var main = system.main;
            main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.02f, 0.02f, 1f), new Color(0.35f, 0f, 0f, 1f));
            main.gravityModifier = 1.6f;

            Burst(system, 34);
            Shape(system, ParticleSystemShapeType.Cone, 32f, 0.08f);
            FadeOut(system, new Color(0.6f, 0f, 0f));
            return system;
        }

        public static ParticleSystem CreateGroundSplat(Material material, Transform parent)
        {
            ParticleSystem system = Create("BloodSplatTemplate", material, parent, ParticleSystemRenderMode.HorizontalBillboard);
            var main = system.main;
            main.duration = 0.2f;
            main.startLifetime = 7f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.45f, 0f, 0f, 0.8f);

            Burst(system, 5);
            Shape(system, ParticleSystemShapeType.Circle, 0f, 0.6f);
            FadeOut(system, new Color(0.3f, 0f, 0f), fadeStart: 0.8f);
            return system;
        }

        public static ParticleSystem CreateDebris(Material material, Transform parent)
        {
            ParticleSystem system = Create("DebrisTemplate", material, parent, ParticleSystemRenderMode.Billboard);
            var main = system.main;
            main.duration = 0.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.34f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.45f, 0.35f, 1f), new Color(0.3f, 0.28f, 0.26f, 1f));
            main.gravityModifier = 2.2f;

            Burst(system, 36);
            Shape(system, ParticleSystemShapeType.Sphere, 0f, 0.35f);
            FadeOut(system, new Color(0.4f, 0.4f, 0.4f));
            return system;
        }

        public static ParticleSystem CreateShockwave(Material material, Transform parent)
        {
            ParticleSystem system = Create("ShockwaveTemplate", material, parent, ParticleSystemRenderMode.HorizontalBillboard);
            var main = system.main;
            main.duration = 0.1f;
            main.startLifetime = 0.55f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.startColor = new Color(0.2f, 1f, 0.3f, 0.65f);

            Burst(system, 1);
            Shape(system, ParticleSystemShapeType.Circle, 0f, 0.01f);

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.6f, 0.95f), new Keyframe(1f, 1f)));

            FadeOut(system, new Color(0.1f, 0.8f, 0.2f), fadeStart: 0.1f);
            return system;
        }

        private static ParticleSystem Create(string name, Material material, Transform parent, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.SetActive(false);

            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = system.emission;
            emission.rateOverTime = 0f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.sharedMaterial = material;
            return system;
        }

        private static void Burst(ParticleSystem system, short count)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (count > 8) count = (short)(count * 2 / 5);   // la tablet simula las particulas en el mismo hilo que el juego
#endif
            var emission = system.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        }

        private static void Shape(ParticleSystem system, ParticleSystemShapeType type, float angle, float radius)
        {
            var shape = system.shape;
            shape.shapeType = type;
            shape.radius = radius;
            if (type == ParticleSystemShapeType.Cone) shape.angle = angle;
            if (type == ParticleSystemShapeType.Circle) shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void FadeOut(ParticleSystem system, Color end, float fadeStart = 0.45f)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeStart), new GradientAlphaKey(0f, 1f) });

            var colorOverLifetime = system.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = gradient;
        }
    }
}
