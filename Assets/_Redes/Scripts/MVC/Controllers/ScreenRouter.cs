using Redes.Core;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>Lo que la red y la partida avisan y tiene que verse en pantalla: resultado, sala, historia y cargas.</summary>
    public static class ScreenRouter
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            StoryScene.Busy = () => CinematicView.Busy;
            GameBus.On<CinematicRequested>(e => CinematicView.Play(e.Lines, e.Center));
            GameBus.On<CinematicStopRequested>(_ => CinematicView.Stop());
            GameBus.On<RadioRequested>(e => RadioView.Say(e.Line));
            GameBus.On<LoadingRequested>(e => LoadingScreenView.Instance?.ShowLoading(e.Message));
            GameBus.On<ServersUnreachable>(_ => Find<GameFlowController>()?.ShowServersUnreachable());
            GameBus.On<ReturnToLobbyRequested>(_ => Find<GameFlowController>()?.TriggerReturnToLobby());
            GameBus.On<MatchEntered>(_ => Find<GameFlowController>()?.EnterMatch());
            GameBus.On<OpponentLeft>(_ => Find<ResultView>()?.MarkOpponentLeft());
            GameBus.On<RematchStatusChanged>(e => Find<MatchController>()?.UpdateRematchStatus(e.Text));
            GameBus.On<LocalSoldierSpawned>(e => Find<HudController>()?.Bind(e.Soldier));
            GameBus.On<ResultReady>(Close);
        }

        private static void Close(ResultReady e)
        {
            // Primero el cierre en camara lenta con fiesta o sangre; despues los puntajes.
            FinishFx.Play(e.Party, () =>
            {
                var match = Find<MatchController>();
                if (SplitScreen.Split) match?.NotifySplitResult(e.First, e.Second, e.Detail);
                else match?.NotifyResult(e.Result, e.Single, e.Detail);
            });
        }

        private static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>();
    }
}
