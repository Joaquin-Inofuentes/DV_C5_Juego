using System;
using System.Collections.Generic;

namespace Redes.Models
{
    public enum MenuStep { None, Color, Home, Play, Online, Rooms, Mode, Team, Setup, Waiting, Room }

    /// <summary>En que pantalla del menu se esta y por donde se llego (para volver atras).</summary>
    public class MenuModel
    {
        private readonly Stack<MenuStep> _history = new Stack<MenuStep>();

        public MenuStep Step { get; private set; }
        public bool CanGoBack => _history.Count > 0;
        public event Action Changed;

        public void Go(MenuStep step)
        {
            if (step == Step) return;
            _history.Push(Step);
            Step = step;
            Changed?.Invoke();
        }

        /// <summary>Salta a una pantalla olvidando el camino (salvo el que se indique).</summary>
        public void Reset(MenuStep step, params MenuStep[] behind)
        {
            _history.Clear();
            foreach (MenuStep previous in behind) _history.Push(previous);
            Step = step;
            Changed?.Invoke();
        }

        public void Back()
        {
            if (_history.Count == 0) return;
            Step = _history.Pop();
            Changed?.Invoke();
        }
    }
}
