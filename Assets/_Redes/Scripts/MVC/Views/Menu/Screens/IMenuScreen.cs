using Redes.Controllers;
using UnityEngine;

namespace Redes.Views.Screens
{
    /// <summary>Una pantalla del menu. Se dibuja entera cada vez: lo marcado siempre coincide con lo elegido.</summary>
    public interface IMenuScreen
    {
        /// <summary>Tapa el fondo del menu (las que tienen mucho contenido).</summary>
        bool Opaque { get; }
        void Build(RectTransform panel, MenuController menu);
    }
}
