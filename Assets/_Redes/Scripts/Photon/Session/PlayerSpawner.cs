using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using Redes.Core;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Photon
{
    /// <summary>
    /// Single responsibility: spawn and despawn the soldiers. Only the server may call Spawn. Each soldier takes a
    /// seat (0..7); people first, and the AI fills the free seats. Teams start on opposite sides.
    /// </summary>
    public class PlayerSpawner : MonoBehaviour
    {
        [SerializeField] private Transform[] _spawnPoints;

        private readonly NetworkObject[] _seats = new NetworkObject[MatchSetup.MaxSoldiers];
        private readonly Dictionary<PlayerRef, int> _humans = new Dictionary<PlayerRef, int>();

        private bool Taken(int seat) => _seats[seat] != null && _seats[seat].IsValid;

        public bool IsPlayerSpawned(PlayerRef player) => _humans.TryGetValue(player, out int seat) && Taken(seat);

        /// <summary>Puesto libre; si la IA ocupa todos, el bot del puesto mas alto le deja el suyo a la persona.</summary>
        public void SpawnPlayer(NetworkRunner runner, PlayerRef player, NetworkObject prefab)
        {
            int seat = -1;
            PlayerTeam wanted = WantedTeam(runner, player);
            // Primero en el equipo pedido (libre o de la IA); si no hay lugar, en cualquiera.
            for (int round = wanted == PlayerTeam.None ? 1 : 0; round < 2 && seat < 0; round++)
            {
                bool Fits(int i) => round == 1 || MatchSetup.TeamOf(i) == wanted;
                for (int i = 0; i < MatchSetup.Size && seat < 0; i++) if (!Taken(i) && Fits(i)) seat = i;
                for (int i = MatchSetup.Size - 1; i >= 0 && seat < 0; i--)
                    if (Taken(i) && Fits(i) && _seats[i].GetComponent<NetworkPlayer>().IsBot)
                    {
                        Release(_seats[i]);
                        runner.Despawn(_seats[i]);
                        seat = i;
                    }
            }
            if (seat < 0 && MatchSetup.Size < MatchSetup.MaxSize(MatchSetup.Active))
            {
                seat = MatchSetup.Size;
                MatchSetup.Size += MatchSetup.SizeStep(MatchSetup.Active);   // en RTS se suma tambien el del otro bando
                if (MatchSetup.Bots) FillBots(runner, prefab, seat);
            }
            if (seat < 0) return;
            _humans[player] = seat;
            var obj = Spawn(runner, prefab, player, seat, false);
            if (obj != null) runner.SetPlayerObject(player, obj);
        }

        /// <summary>El equipo que eligio esa persona (viaja en su credencial de conexion).</summary>
        private static PlayerTeam WantedTeam(NetworkRunner runner, PlayerRef player)
        {
            if (!MatchSetup.HasSides(MatchSetup.Active) || SplitScreen.Split) return PlayerTeam.None;
            if (player == runner.LocalPlayer) return MatchSetup.PreferredTeam;
            byte[] token = runner.GetPlayerConnectionToken(player);
            return token != null && token.Length > 1 ? (token[1] == 1 ? PlayerTeam.Red : PlayerTeam.Blue) : PlayerTeam.None;
        }

        /// <summary>El segundo jugador de la pantalla partida: sin conexion propia, siempre en el puesto 1.</summary>
        public void SpawnSecondLocal(NetworkRunner runner, NetworkObject prefab)
        {
            if (!Taken(1)) Spawn(runner, prefab, PlayerRef.None, 1, false);
        }

        /// <summary>Soldados rojos del capitulo en curso (0 fuera de la historia).</summary>
        public static int StoryRivals
        {
            get
            {
                if (MatchSetup.Active != Mode.Rts || !(Modes.Story.At(MatchSetup.RtsLevel) is { } chapter)) return 0;
                // Para las pruebas de balance: -rivales=N cambia la cantidad del capitulo.
                // Bandos parejos: tantos soldados rojos como azules.
                return int.TryParse(RedesLog.ReadArgument("-rivales"), out int forced) ? Mathf.Clamp(forced, 0, 4) : Mathf.Min(MatchSetup.Size, Modes.Story.Allies);
            }
        }

        public void FillBots(NetworkRunner runner, NetworkObject prefab, int except = -1)
        {
            for (int seat = 0; MatchSetup.Bots && seat < MatchSetup.Size; seat++)
                if (!Taken(seat) && seat != except) Spawn(runner, prefab, PlayerRef.None, seat, true);
            // Los rivales de la historia son parte del capitulo: estan aunque se juegue sin aliados.
            for (int n = 0; n < StoryRivals; n++)
                if (!Taken(Modes.Story.Allies + n)) Spawn(runner, prefab, PlayerRef.None, Modes.Story.Allies + n, true);
        }

        private NetworkObject Spawn(NetworkRunner runner, NetworkObject prefab, PlayerRef owner, int seat, bool bot)
        {
            Vector3 position = SpawnPoint(seat);
            NetworkObject obj = runner.Spawn(prefab, position, Quaternion.identity, owner, (r, o) =>
            {
                var soldier = o.GetComponent<NetworkPlayer>();
                soldier.Seat = seat;
                soldier.IsBot = bot;
                soldier.Team = MatchSetup.TeamOf(seat);
            });
            if (obj == null)
            {
                RedesLog.Error(RedesLog.NET, $"Spawn returned null for seat {seat}. Is the prefab registered in NetworkProjectConfig?");
                return null;
            }
            _seats[seat] = obj;
            RedesLog.Info(RedesLog.SYNC, $"spawned seat {seat} (bot={bot}) at {position}");
            return obj;
        }

        /// <summary>Antes de quitar un soldado suelta lo que lleva: si no, quien ocupe su puesto aparece con la bandera.</summary>
        private static void Release(NetworkObject soldier)
        {
            var match = MatchNetworkController.Instance;
            if (match != null && match.Object != null && match.Object.IsValid) Modes.Objectives.Dropped(match, soldier.GetComponent<NetworkPlayer>());
        }

        public void DespawnPlayer(NetworkRunner runner, PlayerRef player)
        {
            if (!_humans.TryGetValue(player, out int seat)) return;
            if (Taken(seat)) { Release(_seats[seat]); runner.Despawn(_seats[seat]); }
            _seats[seat] = null;
            _humans.Remove(player);
        }

        public void DespawnAllActivePlayers(NetworkRunner runner)
        {
            for (int i = 0; i < _seats.Length; i++)
                if (Taken(i)) runner.Despawn(_seats[i]);
            ClearSpawned();
        }

        public void ClearSpawned()
        {
            System.Array.Clear(_seats, 0, _seats.Length);
            _humans.Clear();
        }

        /// <summary>
        /// Lugar para aparecer: del lado de su equipo, lo mas lejos posible de los demas, y corrido si todos los
        /// puntos ya estan ocupados.
        /// </summary>
        public Vector3 SpawnPoint(int seat)
        {
            PlayerTeam team = MatchSetup.TeamOf(seat);
            var others = new List<Vector3>();
            var enemies = new List<Vector3>();
            for (int i = 0; i < _seats.Length; i++)
            {
                if (!Taken(i) || i == seat) continue;
                others.Add(_seats[i].transform.position);
                if (team == PlayerTeam.None || MatchSetup.TeamOf(i) != team) enemies.Add(_seats[i].transform.position);
            }

            Vector3[] points = Points();
            if (points.Length == 0) return new Vector3(seat * 3f, 0.1f, seat * 3f);
            if (MatchSetup.Active == Mode.Escort) points = Modes.Objectives.EscortSpawns(team);
            else if (MatchSetup.War) points = Modes.War.Spawns(team);
            else if (team != PlayerTeam.None && !MatchSetup.Zombies && points.Length > 1)
            {
                var sorted = points.OrderBy(p => p.x).ToArray();
                int half = (sorted.Length + 1) / 2;
                points = team == PlayerTeam.Blue ? sorted.Take(half).ToArray() : sorted.Skip(sorted.Length - half).ToArray();
            }

            Vector3 best = points[0];
            float score = float.MinValue;
            foreach (Vector3 point in points)
            {
                float value = Mathf.Min(Nearest(point, others), 12f) + Mathf.Min(Nearest(point, enemies), 40f) + Random.value;
                if (value > score) { score = value; best = point; }
            }
            for (int ring = 0; ring < 16 && Nearest(best, others) < 2.5f; ring++)
            {
                Vector3 moved = best + Quaternion.Euler(0f, ring * 45f + seat * 20f, 0f) * Vector3.forward * (2.8f + ring / 8 * 2f);
                if (!Physics.CheckSphere(moved + Vector3.up * 1.2f, 0.7f, ~0, QueryTriggerInteraction.Ignore)
                    && Physics.Raycast(moved + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore)) best = moved;
            }
            return best;
        }

        private static float Nearest(Vector3 point, List<Vector3> others)
        {
            float nearest = 1000f;
            foreach (Vector3 other in others) nearest = Mathf.Min(nearest, FlatDistance(point, other));
            return nearest;
        }

        /// <summary>Puntos de aparicion del mapa en juego: los de la escena para la ciudad.</summary>
        public Vector3[] Points()
        {
            if (Maps.MapDefs.Active != Maps.MapId.City) return Maps.MapDefs.SpawnPoints(Maps.MapDefs.Active);
            RefreshSpawnPoints();
            if (_spawnPoints == null) return new Vector3[0];
            return _spawnPoints.Where(p => p != null).Select(p => p.position).ToArray();
        }

        // This component outlives scene reloads (rematch), so its serialized points can point at destroyed objects.
        private void RefreshSpawnPoints()
        {
            bool stale = _spawnPoints == null || _spawnPoints.Length == 0;
            if (!stale) foreach (Transform point in _spawnPoints) if (point == null) { stale = true; break; }
            if (!stale) return;

            var root = GameObject.Find("SpawnPoints");
            if (root == null) return;

            var points = new List<Transform>();
            foreach (Transform child in root.transform) points.Add(child);
            points.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            _spawnPoints = points.ToArray();
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
