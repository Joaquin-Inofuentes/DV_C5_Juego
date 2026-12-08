using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using Redes.Core;

namespace Redes.Photon
{
    /// <summary>
    /// Single responsibility: spawn and despawn the player NetworkObjects. In the Host topology only the
    /// server may call Spawn. Each new player gets a random spawn point that is far from the ones already taken.
    /// </summary>
    public class PlayerSpawner : MonoBehaviour
    {
        private const float FallbackSpacing = 3f;

        [SerializeField] private Transform[] _spawnPoints;

        private readonly Dictionary<PlayerRef, NetworkObject> _spawned = new Dictionary<PlayerRef, NetworkObject>();

        public bool IsPlayerSpawned(PlayerRef player)
        {
            return _spawned.TryGetValue(player, out NetworkObject obj) && obj != null;
        }

        public void SpawnPlayer(NetworkRunner runner, PlayerRef player, NetworkObject prefab)
        {
            Vector3 position = GetSpawnPosition(runner, player);
            NetworkObject obj = runner.Spawn(prefab, position, Quaternion.identity, player);
            if (obj == null)
            {
                RedesLog.Error(RedesLog.NET, $"Spawn returned null for player {player}. Is the prefab registered in NetworkProjectConfig?");
                return;
            }

            _spawned[player] = obj;
            runner.SetPlayerObject(player, obj);
            RedesLog.Info(RedesLog.SYNC, $"spawned player {player} at {position}");
        }

        public void DespawnPlayer(NetworkRunner runner, PlayerRef player)
        {
            if (!_spawned.TryGetValue(player, out NetworkObject obj)) return;

            if (obj != null && obj.IsValid) runner.Despawn(obj);
            _spawned.Remove(player);
        }

        public void DespawnAllActivePlayers(NetworkRunner runner)
        {
            foreach (NetworkObject obj in _spawned.Values.ToList())
            {
                if (obj != null && obj.IsValid) runner.Despawn(obj);
            }
            _spawned.Clear();
        }

        public void ClearSpawned()
        {
            _spawned.Clear();
        }

        /// <summary>
        /// Picks a random spawn point that is at least MIN_SPAWN_SEPARATION away from every occupied position.
        /// When none qualifies it returns the point farthest from the others, so two players never share a spawn.
        /// </summary>
        public Vector3 PickSeparatedPoint(IReadOnlyCollection<Vector3> occupied)
        {
            RefreshSpawnPoints();
            if (_spawnPoints == null || _spawnPoints.Length == 0) return Vector3.zero;

            var qualifying = new List<Vector3>();
            Vector3 farthest = Vector3.zero;
            float farthestDistance = -1f;

            foreach (Transform point in _spawnPoints)
            {
                if (point == null) continue;

                float nearest = float.MaxValue;
                foreach (Vector3 other in occupied) nearest = Mathf.Min(nearest, FlatDistance(point.position, other));

                if (nearest >= GameConstants.MIN_SPAWN_SEPARATION) qualifying.Add(point.position);
                if (nearest > farthestDistance)
                {
                    farthestDistance = nearest;
                    farthest = point.position;
                }
            }

            return qualifying.Count > 0 ? qualifying[Random.Range(0, qualifying.Count)] : farthest;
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
            RedesLog.Info(RedesLog.SYNC, $"spawn points refreshed after scene load: {_spawnPoints.Length}");
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private Vector3 GetSpawnPosition(NetworkRunner runner, PlayerRef player)
        {
            RefreshSpawnPoints();
            if (_spawnPoints == null || _spawnPoints.Length == 0)
                return new Vector3(player.PlayerId * FallbackSpacing, 0f, player.PlayerId * FallbackSpacing);

            var occupied = new List<Vector3>();
            foreach (NetworkObject spawned in _spawned.Values)
                if (spawned != null && spawned.IsValid) occupied.Add(spawned.transform.position);

            return PickSeparatedPoint(occupied);
        }
    }
}
