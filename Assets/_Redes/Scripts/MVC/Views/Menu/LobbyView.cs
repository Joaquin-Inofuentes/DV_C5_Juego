using UnityEngine;

namespace Redes.Views
{
    /// <summary>El lobby viejo de la escena: el menu por pasos lo reemplazo, asi que queda siempre apagado.</summary>
    public class LobbyView : MonoBehaviour
    {
        public void Hide() => gameObject.SetActive(false);
    }
}
