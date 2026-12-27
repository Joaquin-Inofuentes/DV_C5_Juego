using Redes.Maps;
using UnityEngine;
using UnityEngine.UI;

namespace Redes.Views
{
    /// <summary>Boton que muestra el modo elegido y abre la preparacion de la partida. Todas las copias muestran la misma eleccion.</summary>
    public class MapButton : MonoBehaviour
    {
        private Text _label;
        private int _shown = -1, _size;

        public static void Attach(Button button)
        {
            var self = button.gameObject.AddComponent<MapButton>();
            self._label = button.GetComponentInChildren<Text>(true);
            if (self._label != null) self._size = self._label.fontSize;
            button.onClick.AddListener(() => MapSelectView.Show(null));
        }

        private void Update()
        {
            int state = (int)Core.MatchSetup.Selected * 100 + Core.MatchSetup.SelectedSize;
            if (_shown == state || _label == null) return;
            _shown = state;
            _label.text = "MODE: " + Core.MatchSetup.Name(Core.MatchSetup.Selected);
            _label.fontSize = _size;
            UiFxInstaller.StabilizeText(_label);   // el nombre cambia despues de la instalacion: se vuelve a ajustar al boton
        }
    }
}
