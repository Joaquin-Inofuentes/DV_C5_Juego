using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Lo que cada modo agrega al escenario (banderas, limusina, zombies), dibujado desde el estado del arbitro.</summary>
    public class ModeView : MonoBehaviour
    {
        private GroundView _groundView;
        internal GroundView Floor => _groundView ?? (_groundView = new GroundView(this));

        private HordeView _hordeView;
        internal HordeView Bodies => _hordeView ?? (_hordeView = new HordeView(this));

        private ObjectiveView _objectiveView;
        internal ObjectiveView Targets => _objectiveView ?? (_objectiveView = new ObjectiveView(this));

        internal static readonly Color Blue = new Color(0.25f, 0.55f, 1f), Red = new Color(1f, 0.2f, 0.15f);

        internal MatchNetworkController _match;

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            if (MatchSetup.Active == Mode.Flags) Targets.Flags();
            else if (MatchSetup.Active == Mode.Escort) Targets.Limo();
            else if (MatchSetup.Zombies)
            {
                Bodies.Horde();
                Floor.Ground();
                Targets.Refuge();
                if (MatchSetup.Active == Mode.Versus) Bodies.Infected();
                if (MatchSetup.Active == Mode.Campaign)
                {
                    Goal goal = Campaign.At(_match.Level).Goal;
                    if (goal == Goal.Samples) Targets.Samples();
                    else if (goal >= Goal.Plates) Targets.Puzzle(goal);
                }
            }
        }




        internal Transform Disc(string name, float radius, float height, Color color)
        {
            var disc = new MeshKit().Cylinder(Vector3.zero, radius, height, color, 16).Build(name, transform, MeshKit.Glow(color));
            return disc.transform;
        }


















    }
}
