using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace Redes.Photon
{
    /// <summary>Reusa las balas en vez de instanciar y destruir en cada disparo (menos tirones y basura).</summary>
    public class PooledObjectProvider : NetworkObjectProviderDefault
    {
        private readonly Dictionary<NetworkPrefabId, Stack<NetworkObject>> _free = new Dictionary<NetworkPrefabId, Stack<NetworkObject>>();
        private readonly Dictionary<NetworkObject, NetworkPrefabId> _ids = new Dictionary<NetworkObject, NetworkPrefabId>();
        private readonly Dictionary<NetworkObject, Stack<NetworkObject>> _byPrefab = new Dictionary<NetworkObject, Stack<NetworkObject>>();
        private readonly Dictionary<NetworkObject, NetworkObject> _origin = new Dictionary<NetworkObject, NetworkObject>();

        private static bool IsPoolable(NetworkObject o) => o.GetComponent<Combat.Projectile>() != null;

        protected override NetworkObject InstantiatePrefab(NetworkRunner runner, NetworkObject prefab)
        {
            if (!IsPoolable(prefab)) return base.InstantiatePrefab(runner, prefab);

            if (_byPrefab.TryGetValue(prefab, out var stack))
                while (stack.Count > 0)
                {
                    var reused = stack.Pop();
                    if (reused == null) continue;
                    reused.gameObject.SetActive(true);
                    return reused;
                }

            var created = base.InstantiatePrefab(runner, prefab);
            _origin[created] = prefab;
            return created;
        }

        protected override void DestroyPrefabInstance(NetworkRunner runner, NetworkPrefabId prefabId, NetworkObject instance)
        {
            if (instance == null || !_origin.TryGetValue(instance, out var prefab)) { base.DestroyPrefabInstance(runner, prefabId, instance); return; }

            instance.gameObject.SetActive(false);
            if (!_byPrefab.TryGetValue(prefab, out var stack)) _byPrefab[prefab] = stack = new Stack<NetworkObject>(16);
            stack.Push(instance);
        }
    }
}
