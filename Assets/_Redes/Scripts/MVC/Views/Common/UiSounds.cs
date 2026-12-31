using System.Collections.Generic;
using Redes.Balance;
using UnityEngine;

namespace Redes.Views
{
    public enum Cue { Fail, Punch, Spree, Tick, LevelUp, RankUp, RankDown, Go, Stab, Agh, Shot }

    /// <summary>
    /// Sonidos hechos por codigo (las formas estan en Balance/SoundShapes).
    /// Para cambiar uno sin tocar codigo: poner un clip en Resources/Skins/Sounds/ con el nombre del Cue.
    /// </summary>
    public static class UiSounds
    {
        private static readonly Dictionary<Cue, AudioClip> Clips = new Dictionary<Cue, AudioClip>();
        private const int Rate = 22050;

        public static void Fail() => Play(Cue.Fail);
        public static void Punch() => Play(Cue.Punch);
        public static void Spree() => Play(Cue.Spree);

        public static void Play(Cue cue)
        {
            if (!Clips.TryGetValue(cue, out AudioClip clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>("Skins/Sounds/" + cue);
                if (clip == null) clip = Make(cue.ToString(), Shape(cue));
                Clips[cue] = clip;
            }
            Sfx.Play(clip, cue == Cue.Punch ? 0.85f : 0.7f, null, cue == Cue.Punch ? 0.12f : 0f, true);
        }

        private static float[] Shape(Cue cue)
        {
            switch (cue)
            {
                case Cue.Punch: return SoundShapes.Punch(Rate);
                case Cue.Spree: return SoundShapes.Spree(Rate);
                case Cue.Tick: return SoundShapes.Tick(Rate);
                case Cue.LevelUp: return SoundShapes.LevelUp(Rate);
                case Cue.RankUp: return SoundShapes.RankUp(Rate);
                case Cue.RankDown: return SoundShapes.RankDown(Rate);
                case Cue.Go: return SoundShapes.Go(Rate);
                case Cue.Stab: return SoundShapes.Stab(Rate);
                case Cue.Shot: return SoundShapes.Shot(Rate);
                case Cue.Agh: return SoundShapes.Punch(Rate);
                default: return SoundShapes.Fail(Rate);
            }
        }

        private static AudioClip Make(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
