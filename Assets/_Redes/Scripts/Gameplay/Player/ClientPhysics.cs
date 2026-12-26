using UnityEngine;

namespace Redes.Gameplay
{
    /// <summary>
    /// El cliente tactil no decide ninguna colision (manda el host): su simulacion de fisica es costo puro.
    /// Solo vuelve a correr cuando un ragdoll tiene que caer.
    /// </summary>
    public static class ClientPhysics
    {
        private static bool _idle;

        public static void SetIdle(bool idle)
        {
            _idle = idle;
            Physics.simulationMode = idle ? SimulationMode.Script : SimulationMode.FixedUpdate;
        }

        public static void Ragdoll(bool active)
        {
            if (_idle) Physics.simulationMode = active ? SimulationMode.FixedUpdate : SimulationMode.Script;
        }
    }
}
