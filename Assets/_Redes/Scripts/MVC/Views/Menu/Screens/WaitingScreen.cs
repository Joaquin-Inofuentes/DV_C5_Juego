using Redes.Controllers;
using UnityEngine;

namespace Redes.Views.Screens
{
    /// <summary>Se entro a una sala que todavia no empezo: aviso y un soldadito caminando y disparando.</summary>
    public class WaitingScreen : IMenuScreen
    {
        public bool Opaque => true;

        public void Build(RectTransform panel, MenuController menu)
        {
            string message = menu.JoinedWhileConfiguring ? "El dueño de la sala está configurando la partida, aguarde." : "Cargando la partida, aguarde.";
            UiKit.Label(panel, message, 30, new Vector2(0f, 170f), new Vector2(960f, 90f));
            SoldierDoodle.Add(panel, new Vector2(0f, -60f));
        }
    }
}
