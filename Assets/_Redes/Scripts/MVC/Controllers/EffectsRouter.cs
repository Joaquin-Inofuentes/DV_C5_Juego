using Redes.Core;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>Traduce los pedidos de efectos de la simulacion a particulas, sacudidas y musica.</summary>
    public static class EffectsRouter
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            GameBus.On<FxRequested>(Show);
            GameBus.On<DamageTaken>(_ => DamageFlashView.Instance?.Flash());
            GameBus.On<VibrationRequested>(e => TabletPage.Vibrate(e.Milliseconds));
            GameBus.On<MusicDuckRequested>(e => MusicView.Duck(e.Seconds));
        }

        private static void Show(FxRequested e)
        {
            switch (e.Kind)
            {
                case FxKind.Sparks: Fx.Sparks(e.At, e.Color, e.Count); return;
                case FxKind.Ring: Fx.Ring(e.At, e.Color, e.Size, e.Life); return;
                case FxKind.Mote: Fx.Mote(e.At, e.Way, e.Color, e.Size, e.Life); return;
                case FxKind.Puff: Fx.Puff(e.At, e.Color, e.Size); return;
                case FxKind.Chips: Fx.Chips(e.At, e.Color, e.Count); return;
                case FxKind.Flash: Fx.Flash(e.At, e.Color, e.Size, e.Life); return;
                case FxKind.Explosion: Fx.Explosion(e.At, e.Size); return;
            }
            var vfx = VFXManager.Instance;
            if (vfx == null) return;
            Quaternion facing = e.Way != Vector3.zero ? Quaternion.LookRotation(e.Way) : Quaternion.identity;
            if (e.Kind == FxKind.Hit) vfx.PlayHit(e.At, facing);
            else if (e.Kind == FxKind.Blood) vfx.PlayBlood(e.At, e.Way, e.Size);
            else if (e.Kind == FxKind.Ouch) vfx.PlayOuch(e.At);
            else if (e.Kind == FxKind.Shockwave) vfx.PlayShockwave(e.At, e.Size);
            else if (e.Kind == FxKind.Debris) vfx.PlayDebris(e.At);
            else if (e.Kind == FxKind.Spark) vfx.PlaySpark(e.At, facing);
        }
    }
}
