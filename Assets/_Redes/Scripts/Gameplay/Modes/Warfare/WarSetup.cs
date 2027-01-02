using Redes.Combat;
using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>El arranque de la batalla y el avance del capitulo de la historia.</summary>
    public class WarSetup
    {
        private readonly War _o;

        public WarSetup(War owner) => _o = owner;

        private float _holding;

        internal void Begin()
        {
            _o._started = true;
            for (int i = 0; i < War.Slots; i++) _o._match.UnitKinds.Set(i, 0);
            for (int i = 0; i < War.Points; i++) _o._match.PointHold.Set(i, 0);
            _o._match.GoldBlue = _o._match.GoldRed = 100;
            _o._match.LevelBlue = _o._match.LevelRed = 1;
            _o.Specials._pending.Clear();
            _o._nextAuto = 4f;
            _o._story = MatchSetup.Active == Mode.Rts ? Story.At(_o._match.Level) : null;
            _o._cap = _o._story != null ? _o._story.Cap + 2 : War.ArmyCap;
            if (_o._story != null) { Prepare(); return; }
            foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red })
            {
                _o.Add(UnitType.Core, team, War.CorePlace(team));
                if (War.Moba)
                {
                    _o.Add(UnitType.Tower, team, War.At(War.Sign(team) * 8f, War.LaneZ));
                    _o.Add(UnitType.Tower, team, War.At(War.Sign(team) * 8f, -War.LaneZ));
                }
                else _o.Add(UnitType.Tower, team, War.At(War.Sign(team) * 14f, 0f));
            }
            _o._nextWave = 2f;
        }

        /// <summary>El campo de un capitulo: la base propia de siempre y del otro lado quien defiende.</summary>
        private void Prepare()
        {
            _o.Add(UnitType.Core, PlayerTeam.Blue, War.CorePlace(PlayerTeam.Blue));
            _o.Add(UnitType.Tower, PlayerTeam.Blue, War.At(-14f, 0f));
            // En todos los capitulos hay base enemiga: derribarla tambien gana.
            _o.Add(UnitType.Core, PlayerTeam.Red, War.CorePlace(PlayerTeam.Red));
            for (int t = 0; t < _o._story.Towers; t++) _o.Add(UnitType.Tower, PlayerTeam.Red, War.At(14f, _o._story.Towers == 1 ? 0f : t == 0 ? -5f : 5f));
            // La guardia en dos filas; del jefe hay uno solo.
            for (int n = 0; n < _o._story.Guards.Length * 2; n++)
            {
                UnitType type = _o._story.Guards[n % _o._story.Guards.Length];
                bool back = n >= _o._story.Guards.Length;
                if (back && type == UnitType.General) continue;
                Vector3 post = War.At(type == UnitType.Mortar ? (back ? 17f : 16f) : (back ? 12.5f : 8f) + n % 2 * 2f, (n % _o._story.Guards.Length - (_o._story.Guards.Length - 1) / 2f) * 3.2f + (back ? 1.6f : 0f));
                post = Clear(post);
                int slot = _o.Add(type, PlayerTeam.Red, post);
                if (slot < 0) continue;
                _o._guard[slot] = true;
                _o._home[slot] = post;
            }
            _o._nextWave = 14f;
            _holding = 0f;
        }

        /// <summary>Los mapas de la historia tienen obstaculos: nadie aparece metido en uno.</summary>
        private static Vector3 Clear(Vector3 spot)
        {
            for (int n = 0; n < 16; n++)
            {
                Vector3 at = spot + new Vector3((n / 2 % 2 == 0 ? -1f : 1f) * (n / 4) * 1.4f, 0f, (n % 2 == 0 ? 1f : -1f) * ((n + 3) / 4) * 1.4f);
                if (!Physics.CheckSphere(at + Vector3.up * 1.2f, 0.6f, ~(1 << 13), QueryTriggerInteraction.Ignore)) return at;
            }
            return spot;
        }

        internal void Assault()
        {
            if (_o.Time_ < _o._nextWave) return;
            _o._nextWave = _o.Time_ + _o._story.Every * 0.8f;
            // Cuantos mas soldados hay del lado propio, mas enemigos vienen.
            int count = Mathf.RoundToInt(_o._story.Wave.Length * (0.6f + 0.15f * MatchSetup.Size) * 2f);
            for (int n = 0; n < count && _o.Troops(PlayerTeam.Red) < _o._cap * 2; n++)
                _o.Add(_o._story.Wave[n % _o._story.Wave.Length], PlayerTeam.Red, Clear(War.At(17f - n % 3 * 1.2f, Random.Range(-8f, 8f))));
        }

        internal void Progress()
        {
            if (_o._story.Goal == StoryGoal.Survive)
            {
                _o._match.StoryLeft = Mathf.Max(0, Mathf.CeilToInt(_o._story.Hold - _o.Time_));
                if (_o.Time_ >= _o._story.Hold) _o._match.Outcome.Finish(PlayerTeam.Blue, -1, false);
            }
            else if (_o._story.Goal == StoryGoal.Capture)
            {
                _holding = ControlPoints.Held(_o._match, PlayerTeam.Blue) >= War.ToWin ? _holding + _o._match.Runner.DeltaTime : 0f;
                _o._match.StoryLeft = Mathf.Max(0, Mathf.CeilToInt(_o._story.Hold - _holding));
                if (_holding >= _o._story.Hold) _o._match.Outcome.Finish(PlayerTeam.Blue, -1, false);
            }
        }
    }
}
