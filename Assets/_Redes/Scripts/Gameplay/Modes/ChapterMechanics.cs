using Redes.Core;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Modes
{
    /// <summary>Lo unico que las mecanicas de un capitulo necesitan saber de la horda.</summary>
    public interface IHorde
    {
        Chapter Chapter { get; }
        int Size { get; }
        int Round { get; }
        void AdvanceRound();
        int SpawnHealth(int kind);
        void Say(int call);
        void Reinforce(int kind, int count);
    }

    /// <summary>
    /// Las mecanicas de equipo de la campana (solo anfitrion): muestras, placas, consolas, bidones y escape,
    /// y donde se colocan. La horda decide cuando; aca esta el como.
    /// </summary>
    public class ChapterMechanics
    {
        private const float SampleSeconds = 4.5f;
        private readonly MatchNetworkController _match;
        private readonly IHorde _horde;
        private readonly float[] _taking = new float[4];
        private readonly bool[] _standing = new bool[4];
        private float _plates;

        public bool Evacuation { get; private set; }

        public ChapterMechanics(MatchNetworkController match, IHorde horde)
        {
            _match = match;
            _horde = horde;
        }

        /// <summary>Muestras: un soldado parado encima las va extrayendo.</summary>
        public void Collect()
        {
            for (int s = 0; s < 3; s++)
            {
                Vector3 spot = _match.MissionSpots[s];
                if (spot == Vector3.zero) continue;
                bool standing = Someone(spot, 2f, false) != null;
                _taking[s] = standing ? _taking[s] + _match.Runner.DeltaTime : Mathf.Max(0f, _taking[s] - _match.Runner.DeltaTime);
                if (_taking[s] < SampleSeconds * 2.5f) continue;   // en campana extraer lleva mas
                _match.MissionSpots.Set(s, Vector3.zero);
                _match.MissionDone++;
            }
        }

        private static NetworkPlayer Someone(Vector3 spot, float radius, bool humansOnly)
        {
            var all = PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i].Infected > 0 || !all[i].Health.IsAlive || (humansOnly && all[i].IsBot)) continue;
                Vector3 to = all[i].transform.position - spot;
                to.y = 0f;
                if (to.magnitude < radius) return all[i];
            }
            return null;
        }

        internal static int Standing
        {
            get
            {
                int n = 0;
                var all = PlayerRegistry.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].Infected == 0 && all[i].Health.IsAlive) n++;
                return n;
            }
        }

        /// <summary>Cuantas placas hay que pisar a la vez: una por soldado en pie, hasta tres.</summary>
        private int PlatesNeeded => Mathf.Clamp(_horde.Size, 1, 3);

        /// <summary>Todas las placas pisadas al mismo tiempo durante unos segundos.</summary>
        public bool Plates()
        {
            int needed = PlatesNeeded, pressed = 0, shown = 0;
            for (int s = 0; s < needed; s++)
            {
                Vector3 spot = _match.MissionSpots[s];
                if (spot == Vector3.zero) continue;
                shown++;
                // Si quedan menos en pie que placas, las pisadas quedan trabadas un momento.
                if (Someone(spot, 1.8f, false) != null) { pressed++; _taking[s] = _match.Elapsed + (Standing < needed ? 9f : 0.2f); }
                else if (_match.Elapsed < _taking[s]) pressed++;
            }
            _plates = shown > 0 && pressed == shown ? _plates + _match.Runner.DeltaTime : 0f;
            _match.PuzzleStep = pressed;
            if (_plates < Zombies.PlateSeconds) return false;
            _plates = 0f;
            _match.MissionDone++;
            _horde.Say(6);
            if (_match.MissionDone >= _horde.Chapter.Target) return true;
            _horde.AdvanceRound();
            PlaceTargets();
            _horde.Reinforce(Enemies.Walker, 2 + _horde.Size);
            return false;
        }

        /// <summary>Los colores (0..3) en el orden pedido por la semilla.</summary>
        public static int CodeColor(int seed, int step)
        {
            var order = new[] { 0, 1, 2, 3 };
            var random = new System.Random(seed);
            for (int i = 3; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order[step % 4];
        }

        /// <summary>Cuatro consolas de colores que pisan las personas en el orden que muestra la pantalla.</summary>
        public bool Code()
        {
            for (int s = 0; s < 4; s++)
            {
                bool now = Someone(_match.MissionSpots[s], 1.6f, true) != null;
                bool entered = now && !_standing[s];
                _standing[s] = now;
                if (!entered) continue;
                int done = -1;
                for (int k = 0; k < _match.PuzzleStep; k++) if (CodeColor(_match.PuzzleSeed, k) == s) done = k;
                if (done >= 0) continue;   // ya estaba bien puesta
                if (CodeColor(_match.PuzzleSeed, _match.PuzzleStep) == s) _match.PuzzleStep++;
                else
                {
                    _match.PuzzleStep = 0;
                    _horde.Say(5);
                    _horde.Reinforce(Enemies.Walker, 3 + _horde.Size);
                    _horde.Reinforce(Enemies.Runner, 2);
                }
            }
            if (_match.PuzzleStep < 4) return false;
            _match.MissionDone++;
            _match.PuzzleStep = 0;
            _match.PuzzleSeed = Random.Range(1, 1000000);
            _horde.Say(6);
            return _match.MissionDone >= _horde.Chapter.Target;
        }

        /// <summary>Bidones al generador. El que carga camina lento y no dispara: los otros lo cubren.</summary>
        public bool Deliveries()
        {
            var all = PlayerRegistry.All;
            Vector3 generator = _match.MissionSpots[3];
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || !p.Carrying) continue;
                Vector3 to = p.transform.position - generator;
                to.y = 0f;
                if (to.magnitude > 2.4f) continue;
                p.Carrying = false;
                _match.MissionDone++;
                _horde.Say(6);
                _horde.Reinforce(Enemies.Walker, 1 + _horde.Size);
            }
            return _match.MissionDone >= _horde.Chapter.Target;
        }

        public void Carrying()
        {
            if (_horde.Chapter == null || _horde.Chapter.Goal != Goal.Carry) return;
            var all = PlayerRegistry.All;
            int held = 0;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer p = all[i];
                if (p == null || !p.Carrying) continue;
                if (!p.Health.IsAlive)   // se le cae: queda donde cayo
                {
                    p.Carrying = false;
                    for (int s = 0; s < 3; s++)
                        if (_match.MissionSpots[s] == Vector3.zero) { _match.MissionSpots.Set(s, Zombies.Flat(p.transform.position)); break; }
                    continue;
                }
                held++;
            }
            int loose = 0;
            for (int s = 0; s < 3; s++)
            {
                Vector3 can = _match.MissionSpots[s];
                if (can == Vector3.zero) continue;
                NetworkPlayer taker = Someone(can, 1.5f, true) ?? Someone(can, 1.5f, false);
                if (taker != null && !taker.Carrying && taker.HeldBy == 0)
                {
                    taker.Carrying = true;
                    _match.MissionSpots.Set(s, Vector3.zero);
                    held++;
                }
                else loose++;
            }
            if (loose == 0 && held == 0 && _match.MissionDone < _horde.Chapter.Target) PlaceTargets();
        }

        /// <summary>Final: aguantar hasta que llegue el helicoptero y subir todos juntos.</summary>
        public bool Escape(float time)
        {
            _match.ObjectiveSeconds = Mathf.Max(0f, _horde.Chapter.Target - time);
            if (time < _horde.Chapter.Target) return false;
            if (!Evacuation)
            {
                Evacuation = true;
                _match.MissionSpots.Set(0, Zombies.Free(MapDefs.Center(MapDefs.Active)));
                _horde.Say(8);
                _horde.Reinforce(Enemies.Walker, 4 + 2 * _horde.Size);
                _horde.Reinforce(Enemies.Runner, _horde.Size);
            }
            Vector3 zone = _match.MissionSpots[0];
            var all = PlayerRegistry.All;
            int inside = 0, standing = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                if (!all[i].Health.IsAlive) { if (!all[i].IsBot) return false; continue; }   // nadie se queda atras
                standing++;
                Vector3 to = all[i].transform.position - zone;
                to.y = 0f;
                if (to.magnitude < 4f) inside++;
            }
            _match.PuzzleStep = inside;
            return standing > 0 && inside == standing;
        }

        private static readonly Vector3[] Places =
        {
            new Vector3(-13f, 0f, 8f), new Vector3(13f, 0f, 9f), new Vector3(2f, 0f, -11f),
            new Vector3(13f, 0f, -8f), new Vector3(-13f, 0f, -8f), new Vector3(0f, 0f, 12f)
        };

        /// <summary>Nidos, muestras, placas, consolas o bidones; cada ronda rota las posiciones.</summary>
        public void PlaceTargets()
        {
            Vector3 center = MapDefs.Center(MapDefs.Active);
            if (_horde.Chapter.Goal == Goal.Code)
            {
                int[] corners = { 0, 1, 4, 3 };
                for (int s = 0; s < 4; s++) _match.MissionSpots.Set(s, Zombies.Free(center + Places[corners[s]]));
                return;
            }
            if (_horde.Chapter.Goal == Goal.Plates)
            {
                for (int s = 0; s < 3; s++)
                {
                    _taking[s] = 0f;
                    _match.MissionSpots.Set(s, s < PlatesNeeded ? Zombies.Free(center + Places[(_horde.Round * 2 + s) % Places.Length]) : Vector3.zero);
                }
                return;
            }
            if (_horde.Chapter.Goal == Goal.Carry)
            {
                _match.MissionSpots.Set(3, Zombies.Free(center + Places[3]));
                int missing = Mathf.Min(3, _horde.Chapter.Target - _match.MissionDone);
                for (int s = 0; s < 3; s++) _match.MissionSpots.Set(s, s < missing ? Zombies.Free(center + Places[s == 0 ? 4 : s - 1]) : Vector3.zero);
                return;
            }

            float side = _horde.Round % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = _horde.Round == 2 ? Places[i] * 0.6f : new Vector3(Places[i].x * side, 0f, Places[i].z * side);
                Vector3 at = Zombies.Free(center + offset);
                if (_horde.Chapter.Goal == Goal.Samples) { _taking[i] = 0f; _match.MissionSpots.Set(i, at); continue; }
                int slot = i;
                for (int k = Zombies.Slots - 1; k >= 0; k--) if (_match.ZombieKinds[k] == 0) slot = k;
                _match.ZombieSpots.Set(slot, at);
                _match.ZombieHealth.Set(slot, _horde.SpawnHealth(Enemies.Nest));
                _match.ZombieKinds.Set(slot, Enemies.Nest);
                _match.MissionSpots.Set(i, at);
            }
        }
    }
}
