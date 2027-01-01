using Redes.Core;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>Une los pedidos de efectos del bus con las vistas que los dibujan y los hacen sonar.</summary>
    public static class FeedbackController
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Wire()
        {
            GameBus.On<SoundRequested>(Play);
            GameBus.On<ShakeRequested>(Shake);
            GameBus.On<BulletFired>(Trace);
            GameBus.On<SoldierFaded>(Fade);
            GameBus.On<CameraFollowRequested>(Follow);
            GameBus.On<HitLanded>(Hit);
            GameBus.On<TeamShown>(Paint);
        }

        private static void Follow(CameraFollowRequested e) => FollowCamera.Follow(e.At);

        private static void Hit(HitLanded e)
        {
            var cursor = Object.FindAnyObjectByType<CustomCursorView>();
            if (cursor != null) cursor.TriggerHit();
        }

        private static void Paint(TeamShown e)
        {
            var visual = e.Soldier != null ? e.Soldier.GetComponent<TeamVisual>() : null;
            if (visual != null) visual.Apply(e.Team, e.Seat);
        }

        private static void Play(SoundRequested e) => Sfx.Play(e.Clip, e.Volume, null, e.Vary, e.Own);
        private static void Shake(ShakeRequested e) => CameraShake.Trigger(e.Strength, e.Seconds);
        private static void Trace(BulletFired e) => Fx.Tracer(e.Bullet, e.Heavy);
        private static void Fade(SoldierFaded e) => SoldierFade.Apply(e.Soldier, e.Alpha);
    }
}
