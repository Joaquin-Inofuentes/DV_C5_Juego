using UnityEngine;
using Redes.Maps;

namespace Redes.Art
{
    /// <summary>
    /// Como se mueve un enemigo. La posicion viaja por la red: la animacion solo acomoda el transform del cuerpo.
    /// Ojo: ese transform tambien lleva la capsula de impacto, asi que girarlo o escalarlo mueve el blanco.
    /// El balanceo de patas y brazos esta en el sombreador (Tablet/VertexColor, _Walk).
    /// </summary>
    public interface IEnemyAnimator
    {
        /// <summary>Material del cuerpo; flashLeft es lo que queda del aviso de golpe (0 o menos = sin golpe).</summary>
        Material Paint(float flashLeft);
        /// <summary>Cada cuadro en pie: move es el paso pendiente (sin y) hasta target.</summary>
        void Walk(Transform body, Vector3 move, Vector3 target, float size, int slot, float flashLeft);
        /// <summary>Los que no caminan (nidos).</summary>
        void Pulse(Transform body, float size, int slot);
        /// <summary>El cuerpo caido; t va de 0 a 1.</summary>
        void Die(Transform body, Vector3 spot, Quaternion from, float spin, float t);
    }

    /// <summary>
    /// Que animacion usan los enemigos. Para cambiarla: una clase IEnemyAnimator y
    /// [RuntimeInitializeOnLoadMethod] static void Add() => EnemyAnimators.Use(new MiAnimacion());
    /// </summary>
    public static class EnemyAnimators
    {
        public const float HitSeconds = 0.18f;

        public static IEnemyAnimator Current { get; private set; } = new BuiltInEnemyMotion();

        public static void Use(IEnemyAnimator animator) => Current = animator;
    }

    /// <summary>La de fabrica: bamboleo al andar, aplaston y destello al recibir un tiro, caida con rebotes.</summary>
    public class BuiltInEnemyMotion : IEnemyAnimator
    {
        // Titila en blanco al recibir un golpe.
        public Material Paint(float flashLeft) =>
            flashLeft > 0f && Mathf.Repeat(flashLeft, 0.09f) < 0.05f ? MeshKit.Glow(Color.white) : MeshKit.Walker;

        public void Walk(Transform z, Vector3 move, Vector3 at, float size, int slot, float flashLeft)
        {
            if (move.sqrMagnitude > 0.02f) z.forward = Vector3.Slerp(z.forward, move.normalized, Time.deltaTime * 8f);
            float yaw = z.eulerAngles.y;
            z.position = Vector3.Lerp(z.position, at, Time.deltaTime * 10f);
            z.rotation = Quaternion.Euler(6f, yaw, Mathf.Sin(Time.time * 7f + slot) * 7f);
            float squash = Mathf.Clamp01(flashLeft / EnemyAnimators.HitSeconds);
            z.localScale = Vector3.Scale(Vector3.one * size, new Vector3(1f + 0.22f * squash, 1f - 0.2f * squash, 1f + 0.22f * squash));
        }

        public void Pulse(Transform body, float size, int slot) =>
            body.localScale = Vector3.one * size * (1f + Mathf.Sin(Time.time * 4f + slot) * 0.07f);

        public void Die(Transform body, Vector3 spot, Quaternion from, float spin, float t)
        {
            float fall = Mathf.Clamp01(t * 3f);
            body.rotation = from * Quaternion.Euler(-92f * fall * fall, spin * fall, 0f);
            Vector3 back = from * Vector3.back;
            back.y = 0f;
            body.position = spot + back * (1.6f * (1f - (1f - fall) * (1f - fall))) + Vector3.up * (Bounce(fall) * 1.3f - Mathf.Clamp01(t * 2f - 1f) * 1.4f);
        }

        /// <summary>Un salto grande y dos rebotes cada vez mas chicos.</summary>
        private static float Bounce(float t) =>
            t < 0.55f ? Mathf.Sin(t / 0.55f * Mathf.PI) : t < 0.82f ? Mathf.Sin((t - 0.55f) / 0.27f * Mathf.PI) * 0.4f : Mathf.Sin((t - 0.82f) / 0.18f * Mathf.PI) * 0.15f;
    }
}
