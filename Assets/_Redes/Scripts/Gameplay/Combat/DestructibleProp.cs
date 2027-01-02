using UnityEngine;
using Fusion;
using Redes.Core;
using Redes.Photon;

namespace Redes.Combat
{
    /// <summary>
    /// A scene prop that breaks after enough bullet hits. The host owns the health; when it reaches zero the host
    /// broadcasts one RPC and every peer breaks the same prop with debris, sound and a log line.
    /// </summary>
    public class DestructibleProp : MonoBehaviour
    {
        [SerializeField] private int _health = GameConstants.PROP_HEALTH;
        [Tooltip("Object that is hidden when the prop breaks. Defaults to this object.")]
        [SerializeField] private GameObject _target;
        [SerializeField] private AudioClip _breakSound;

        private MatchNetworkController _network;

        public bool IsIntact { get; private set; } = true;

        public string HierarchyPath { get; private set; }

        private void Awake()
        {
            if (_target == null) _target = gameObject;
            HierarchyPath = BuildPath(transform);
            if (!gameObject.isStatic) _target.AddComponent<Redes.Art.Wobble>();
            DestructibleRegistry.Register(this);
        }

        private void OnDestroy()
        {
            DestructibleRegistry.Unregister(this);
        }

        /// <summary>Host only: subtract health and, on zero, tell every peer to break the prop.</summary>
        public void ApplyDamage(int amount)
        {
            if (!IsIntact) return;

            _health -= amount;
            if (_health > 0) return;

            if (_network == null) _network = FindAnyObjectByType<MatchNetworkController>();
            _network?.RpcPropDestroyed(DestructibleRegistry.IdOf(this));
        }

        /// <summary>Runs on every peer: hides the prop and plays the destruction feedback.</summary>
        public void Break()
        {
            if (!IsIntact) return;

            IsIntact = false;
            Vector3 position = _target.transform.position;

            int fragments = FractureBuilder.Shatter(_target, position);
            RedesLog.Info(RedesLog.VFX, $"Prop '{name}' fractured into {fragments} fragments");
            Redes.Core.GameBus.Emit(new Redes.Core.FxRequested(Redes.Core.FxKind.Debris, position));
            Redes.Core.GameBus.Emit(new Redes.Core.ShakeRequested(0.2f, 0.2f));
            Redes.Core.GameBus.Emit(new Redes.Core.SoundRequested(_breakSound, 0.5f, 0.06f));   // una caja no suena como una bomba

            _target.SetActive(false);
            GameMessages.PropDestroyed(DestructibleRegistry.IdOf(this), name);
        }

        private static string BuildPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
