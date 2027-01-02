using Redes.Art;
using Redes.Maps;
using Redes.Photon;
using UnityEngine;

namespace Redes.Views
{
    /// <summary>Las tablas de cada puerta: aparecen una a una al clavarlas y saltan cuando la horda las rompe.</summary>
    public class DoorView : MonoBehaviour
    {
        private const int Boards = 4;
        private readonly GameObject[] _planks = new GameObject[Entrances.Doors * Boards];
        private readonly int[] _shown = new int[Entrances.Doors];
        private MatchNetworkController _match;
        private Vector3[] _doors;

        public void Bind(MatchNetworkController match) => _match = match;

        private void Update()
        {
            if (_match == null || _match.Object == null || !_match.Object.IsValid) return;
            if (_doors == null) Build();
            for (int d = 0; d < _doors.Length && d < Entrances.Doors; d++)
            {
                int count = Mathf.CeilToInt(_match.Planks[d] * Boards / 100f);
                if (count == _shown[d]) continue;
                UiSounds.Play(count > _shown[d] ? Cue.Stab : Cue.Punch);
                for (int b = 0; b < Boards; b++) _planks[d * Boards + b].SetActive(b < count);
                _shown[d] = count;
            }
        }

        private void Build()
        {
            _doors = Entrances.Of(MapDefs.Active);
            for (int d = 0; d < _doors.Length && d < Entrances.Doors; d++)
            {
                Vector3 at = Entrances.Boards(_doors[d], out Vector3 inward);
                var frame = new MeshKit();
                foreach (float side in new[] { -1.9f, 1.9f }) frame.Box(new Vector3(side, 0.9f, 0f), new Vector3(0.22f, 1.8f, 0.22f), new Color(0.35f, 0.22f, 0.12f));
                var root = new GameObject("Door " + d);
                root.transform.SetParent(transform, false);
                root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(inward));
                frame.Build("Frame", root.transform);
                for (int b = 0; b < Boards; b++)
                {
                    var plank = new MeshKit();
                    plank.Box(Vector3.zero, new Vector3(3.9f, 0.24f, 0.14f), b % 2 == 0 ? new Color(0.72f, 0.5f, 0.26f) : new Color(0.6f, 0.4f, 0.2f));
                    GameObject made = plank.Build("Plank", root.transform).gameObject;
                    made.transform.localPosition = new Vector3(0f, 0.35f + b * 0.4f, 0f);
                    made.transform.localRotation = Quaternion.Euler(0f, 0f, b % 2 == 0 ? 6f : -5f);
                    made.SetActive(false);
                    _planks[d * Boards + b] = made;
                }
            }
        }
    }
}
