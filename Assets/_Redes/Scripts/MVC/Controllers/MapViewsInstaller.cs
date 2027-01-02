using Redes.Core;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>Que vistas lleva cada modo. El mapa solo avisa que esta listo.</summary>
    public static class MapViewsInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen() => GameBus.On<MapBuilt>(Install);

        private static void Install(MapBuilt e)
        {
            GameObject go = e.Root;
            var match = e.Match;
            go.AddComponent<PickupView>().Bind(match);
            go.AddComponent<AlertsView>().Bind(match);
            go.AddComponent<MatchOverlayView>();
            go.AddComponent<ModeView>().Bind(match);
            go.AddComponent<WarView>().Bind(match);
            go.AddComponent<FxDirector>().Bind(match);
            if (MatchSetup.Active == Mode.Flags)
            {
                go.AddComponent<FlagView>().Bind(match);
                go.AddComponent<FlagWatcher>().Bind(match);
            }
            if (MatchSetup.Zombies)
            {
                go.AddComponent<SurvivalView>().Bind(match);
                go.AddComponent<DefenseView>().Bind(match);
                go.AddComponent<DoorView>().Bind(match);
                go.AddComponent<DownedView>();
            }
        }
    }
}
