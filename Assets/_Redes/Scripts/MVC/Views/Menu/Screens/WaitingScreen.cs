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
            UiKit.Label(panel, message, 30, Tall.At(new Vector2(0f, 170f), new Vector2(0f, 260f)), Tall.At(new Vector2(960f, 90f), new Vector2(580f, 130f)));
            SoldierDoodle.Add(panel, new Vector2(0f, -60f));
            if (Tall.Now) panel.GetChild(panel.childCount - 1).localScale = Vector3.one * 0.75f;
        }
    }
}
