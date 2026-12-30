using System;
using UnityEngine;

namespace Redes.Art
{
    /// <summary>
    /// Todo lo que el juego le pide a la vista de un soldado. Lo implementa un componente puesto en el jugador, que
    /// lee la posicion y el giro de su transform y no escribe nada del estado de la partida.
    /// </summary>
    public interface ISoldierAnimator
    {
        /// <summary>Uniforme del bando y variedad segun el puesto. Se llama antes de mostrarlo.</summary>
        void Dress(bool red, int seat);
        void Fire();
        void Hurt(Vector3 direction);
        /// <summary>0..1 durante la recarga; -1 si no esta recargando.</summary>
        void Reload(float progress);
        void Die(Vector3 direction, float strength = 1f);
        void Revive();
        /// <summary>Lanzado por los aires: altura y vuelco del cuerpo entero. TossState lo usa quien lo lanza.</summary>
        void Toss(float lift, Quaternion tumble);
        int TossState { get; set; }
        /// <summary>Sube en cada apoyo de un pie (para el sonido del paso).</summary>
        int Steps { get; }
        /// <summary>Oculta el cuerpo (quien juega de infectado).</summary>
        void Show(bool visible);
        /// <summary>Avanza la pose a mano (solo para hornear imagenes en el editor).</summary>
        void Animate(float dt, Vector3? pretend = null);
    }

    /// <summary>
    /// Que animacion de soldado se usa. Para cambiarla: un MonoBehaviour que implemente ISoldierAnimator y
    /// [RuntimeInitializeOnLoadMethod] static void Add() => SoldierAnimators.Use(go => go.AddComponent&lt;MiAnimacion&gt;());
    /// </summary>
    public static class SoldierAnimators
    {
        private static Func<GameObject, ISoldierAnimator> _create = go => go.AddComponent<SoldierRig>();

        public static void Use(Func<GameObject, ISoldierAnimator> create) => _create = create;

        /// <summary>La del jugador; si todavia no tiene, se la crea.</summary>
        public static ISoldierAnimator Of(GameObject player) =>
            player.TryGetComponent(out ISoldierAnimator animator) ? animator : _create(player);
    }
}
