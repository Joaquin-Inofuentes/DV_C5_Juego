using System.Linq;
using Redes.Core;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>
    /// Camara de cine para grabar el trailer y el poster (argumento -cine=1..7): sin HUD y en perspectiva.
    /// 1 persecucion baja, 2 orbita alrededor del heroe, 3 barrido alto, 4 primer plano, 5 retrato de heroe,
    /// 6 un zombie de frente yendo hacia el heroe, 7 retrato de un soldado rojo.
    /// Sin el argumento no existe.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class CineCamera : MonoBehaviour
    {
        private int _shot;
        private float _far = 1f, _tilt;   // -cinelejos=1.8 aleja la camara y la sube hasta ver por encima de las paredes
        private Vector3 _eye;
        private float _start = -1f, _nextSweep;
        private Vector3 _focus, _way = Vector3.forward;
        private bool _placed;
        private NetworkPlayer _rival;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!int.TryParse(RedesLog.ReadArgument("-cine"), out int shot)) return;
            var go = new GameObject("[Cine]");
            DontDestroyOnLoad(go);
            var cine = go.AddComponent<CineCamera>();
            cine._shot = shot;
            if (float.TryParse(RedesLog.ReadArgument("-cinelejos"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float far)) cine._far = far;
        }

        private static void Count(Vector3 spot, Vector3 hero, ref Vector3 sum, ref int count)
        {
            if ((spot - hero).sqrMagnitude > 324f) return;
            sum += spot;
            count++;
        }

        private void LateUpdate()
        {
            var match = MatchNetworkController.Instance;
            var hero = PlayerRegistry.Local;
            var camera = Camera.main;
            if (camera == null || hero == null || match == null || match.Object == null || !match.Object.IsValid || match.Phase != MatchPhase.Playing) return;
            if (Time.time >= _nextSweep)
            {
                _nextSweep = Time.time + 0.25f;
                foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.enabled = false;
                CinematicView.Stop();
            }
            foreach (var label in FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) label.GetComponent<MeshRenderer>().enabled = false;   // nombres y numeros
            if (_start < 0f) _start = Time.time;
            float t = Time.time - _start;

            // El punto de interes: entre el heroe y los enemigos (o companeros) que tiene cerca.
            Vector3 at = hero.transform.position, sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < Modes.Zombies.Slots; i++)
                if (match.ZombieKinds[i] != 0 && match.ZombieHealth[i] > 0) Count(match.ZombieSpots[i], at, ref sum, ref count);
            for (int i = 0; MatchSetup.War && i < Modes.War.Slots; i++)
                if (match.UnitKinds[i] != 0 && match.UnitHealth[i] > 0 && (match.UnitKinds[i] & 32) != 0) Count(match.UnitSpots[i], at, ref sum, ref count);
            if (count == 0)
                foreach (var p in PlayerRegistry.All)
                    if (p != hero && p != null && p.IsSpawned) Count(p.transform.position, at, ref sum, ref count);
            Vector3 others = count == 0 ? at + hero.transform.forward * 3f : sum / count;
            Vector3 focus = _shot >= 4 ? at : Vector3.Lerp(at, others, 0.4f);
            float ease = _placed ? 1f - Mathf.Exp(-3f * Time.deltaTime) : 1f;
            _focus = Vector3.Lerp(_focus, focus, ease);
            Vector3 threat = Vector3.ProjectOnPlane(others - at, Vector3.up);
            if (threat.sqrMagnitude < 0.5f) threat = Vector3.ProjectOnPlane(hero.transform.forward, Vector3.up);
            _way = Vector3.Slerp(_way, threat.normalized, _placed ? 1f - Mathf.Exp(-1.2f * Time.deltaTime) : 1f);
            _placed = true;

            Vector3 eye, look = _focus + Vector3.up * 1f;
            float fov = 42f;
            switch (_shot)
            {
                case 1:
                    eye = at - _way * 7f + Vector3.up * 5f + Vector3.Cross(Vector3.up, _way) * 2f;
                    
                    fov = 55f;
                    break;
                case 2:
                    eye = _focus + Quaternion.Euler(0f, 30f + t * 22f, 0f) * new Vector3(0f, 6f, -11f);
                    break;
                case 3:
                    eye = _focus + Quaternion.Euler(0f, -35f + t * 9f, 0f) * new Vector3(0f, 13f, -14f + t * 0.5f);
                    break;
                case 4:
                    eye = _focus + Quaternion.Euler(0f, 160f + t * 14f, 0f) * new Vector3(0f, 4.2f, -8.5f);
                    fov = 38f;
                    break;
                case 6:
                    int near = -1;
                    for (int i = 0; i < Modes.Zombies.Slots; i++)
                        if (match.ZombieKinds[i] != 0 && match.ZombieHealth[i] > 0 && (near < 0 || (match.ZombieSpots[i] - at).sqrMagnitude < (match.ZombieSpots[near] - at).sqrMagnitude)) near = i;
                    if (near < 0) goto case 2;
                    Vector3 zombie = match.ZombieSpots[near], toHero = Vector3.ProjectOnPlane(at - zombie, Vector3.up).normalized;
                    eye = zombie + toHero * 3.6f + Vector3.Cross(Vector3.up, toHero) * 1.8f + Vector3.up * 2f;
                    if (camera.aspect < 0.8f) eye = zombie + Vector3.up * 1.2f + (eye - zombie - Vector3.up * 1.2f) * 1.6f;
                    look = zombie + Vector3.up * 1.2f;
                    fov = 45f;
                    break;
                case 7:
                    if (_rival == null || !_rival.IsSpawned || !_rival.Health.IsAlive)
                        _rival = PlayerRegistry.All.FirstOrDefault(p => p != null && p.IsSpawned && p.Team == PlayerTeam.Red && p.Health.IsAlive);
                    if (_rival == null) goto case 2;
                    Vector3 foe = _rival.transform.position;
                    eye = foe + Quaternion.Euler(0f, 18f, 0f) * new Vector3(_rival.transform.forward.x, 0f, _rival.transform.forward.z).normalized * 7.2f + Vector3.up * 1.6f;
                    look = foe + Vector3.up * 1.35f;
                    fov = 40f;
                    break;
                default:   // retrato: de frente y desde abajo
                    eye = at + Quaternion.Euler(0f, 18f, 0f) * new Vector3(hero.transform.forward.x, 0f, hero.transform.forward.z).normalized * 7.2f + Vector3.up * 1.6f;
                    look = at + Vector3.up * 1.35f;
                    fov = 40f;
                    break;
            }
            // En vertical entra menos a lo ancho: la camara se aleja.
            if (camera.aspect < 1f && _shot < 5 && _shot != 7) eye = look + (eye - look) * 1.45f;
            if (_far > 1f)
            {
                Vector3 back = (eye - look) * _far;
                float length = back.magnitude, lift = 42f;
                Vector3 flat = Vector3.ProjectOnPlane(back, Vector3.up).normalized;
                // Si algo tapa, se mira mas desde arriba en vez de acercarse.
                for (; lift < 78f; lift += 6f)
                {
                    Vector3 way = Quaternion.AngleAxis(lift, Vector3.Cross(flat, Vector3.up)) * flat;
                    bool blocked = Physics.Raycast(look, way, out RaycastHit wall, length, ~0, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<NetworkPlayer>() == null;
                    if (!blocked) break;
                }
                _tilt = _tilt <= 0f ? lift : Mathf.Lerp(_tilt, lift, 1f - Mathf.Exp(-2f * Time.deltaTime));
                eye = look + Quaternion.AngleAxis(_tilt, Vector3.Cross(flat, Vector3.up)) * flat * length;
                _eye = _eye == Vector3.zero ? eye : Vector3.Lerp(_eye, eye, 1f - Mathf.Exp(-6f * Time.deltaTime));
                camera.orthographic = false;
                camera.fieldOfView = fov;
                camera.farClipPlane = 160f;
                camera.transform.position = _eye + CameraShake.Offset * 0.6f;
                camera.transform.LookAt(look);
                return;
            }
            // Que una pared no tape la toma.
            Vector3 from = look, to = eye - from;
            if (Physics.Raycast(from, to.normalized, out RaycastHit hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore) && hit.distance > 1.5f && hit.collider.GetComponentInParent<NetworkPlayer>() == null)
                eye = from + to.normalized * (hit.distance - 0.4f) + Vector3.up * 1.5f;

            camera.orthographic = false;
            camera.fieldOfView = fov;
            camera.farClipPlane = 120f;
            camera.transform.position = eye + CameraShake.Offset * 0.4f;
            camera.transform.LookAt(look);
        }
    }
}
