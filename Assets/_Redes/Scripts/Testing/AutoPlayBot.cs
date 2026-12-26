#if REDES_AUTOTEST
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using Fusion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using Redes.Combat;
using Redes.Controllers;
using Redes.Core;
using Redes.Photon;
using Redes.Views;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Testing
{
    /// <summary>
    /// Automated play-through used to validate a build with two running instances. It is compiled only into the
    /// test build (scripting define REDES_AUTOTEST), so the delivered game never contains it. It only runs when the
    /// command line contains -autoplay host|join, so a normal run is never affected.
    ///   -autoplay host|join   role of this instance
    ///   -shots &lt;dir&gt;          folder for screenshots of every screen reached
    ///   -rematch              play a second match through the retry button before leaving
    ///   -botname &lt;name&gt;        username to type in the lobby
    /// Every checkpoint is written with the [REDES][TEST] flag so the logs can be audited afterwards.
    /// </summary>
    public class AutoPlayBot : MonoBehaviour
    {
        private const float MatchTimeoutSeconds = 150f;
        private const float EngageDistance = 5f;
        private const float SyncLogIntervalSeconds = 1f;
        private const float PropPhaseSeconds = 14f;

        private string _role;
        private string _shotsDir;
        private bool _rematch;
        private string _botName;
        private float _combatStart;
        private int _shotIndex;
        private float _propsUntil;
        private bool _passive;
        private float _quitAfter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            string role = RedesLog.ReadArgument("-autoplay");
            if (string.IsNullOrEmpty(role)) return;

            var go = new GameObject("[T] AutoPlayBot");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoPlayBot>()._role = role.ToLowerInvariant();
        }

        private void Start()
        {
            _shotsDir = RedesLog.ReadArgument("-shots");
            _rematch = RedesLog.HasArgument("-rematch");
            _passive = RedesLog.HasArgument("-passive");
            float.TryParse(RedesLog.ReadArgument("-quitafter"), NumberStyles.Float, CultureInfo.InvariantCulture, out _quitAfter);
            _botName = RedesLog.ReadArgument("-botname") ?? (_role == "host" ? "Alpha" : "Bravo");
            if (!string.IsNullOrEmpty(_shotsDir)) Directory.CreateDirectory(_shotsDir);

            RedesLog.Info(RedesLog.TEST, $"bot started role={_role} rematch={_rematch} name={_botName}");
            LocalInputReader.Override = BuildInput;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return WaitFor(() => Flow != null, 20f, "game flow ready");
            yield return new WaitForSeconds(1.5f);
            yield return Shot("main_menu");
            yield return ProbeButtons("menu");

            Flow.OpenLobby();
            yield return WaitFor(() => Flow.Phase == GamePhase.Lobby, 10f, "lobby opened");
            FindAnyObjectByType<LobbyView>().SetUsername(_botName);
            yield return new WaitForSeconds(_role == "host" ? 4f : 1f);

            if (_role == "host") yield return HostRoom();
            else yield return JoinRoom();

            yield return WaitFor(() => Flow.Phase == GamePhase.Playing, 60f, "match started (2 players)");
            yield return WaitFor(() => MatchRules.Phase == MatchPhase.Countdown || MatchRules.IsPlaying, 30f, "countdown started");
            yield return new WaitForSeconds(1.2f);
            yield return Shot("countdown");

            yield return PlayMatch(1);

            yield return ProbeButtons("result");

            if (_rematch)
            {
                FindAnyObjectByType<ResultView>().TriggerRetry();
                RedesLog.Info(RedesLog.TEST, "retry clicked");
                yield return WaitFor(() => Flow != null && Flow.Phase == GamePhase.Playing && !ResultShowing, 60f, "rematch started");
                yield return WaitFor(() => MatchRules.Phase == MatchPhase.Countdown || MatchRules.IsPlaying, 30f, "rematch countdown started");
                yield return new WaitForSeconds(1.2f);
                yield return Shot("rematch_countdown");
                yield return PlayMatch(2);
            }

            FindAnyObjectByType<ResultView>().TriggerLobby();
            RedesLog.Info(RedesLog.TEST, "back to menu clicked");
            yield return WaitFor(() => Flow != null && Flow.Phase == GamePhase.MainMenu && !ResultShowing, 30f, "returned to main menu");
            yield return new WaitForSeconds(1f);
            yield return Shot("back_to_menu");

            RedesLog.Info(RedesLog.TEST, "PLAYTHROUGH COMPLETE");
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        /// <summary>
        /// Drives every visible button with synthetic pointer events and logs whether hover, press and release
        /// change its color, and whether a raycast at its center actually reaches it (nothing covers it).
        /// </summary>
        private IEnumerator ProbeButtons(string screen)
        {
            if (!RedesLog.HasArgument("-uitest")) yield break;

            var eventSystem = EventSystem.current;
            foreach (Button button in FindObjectsOfType<Button>().OrderBy(b => b.name))
            {
                if (!button.isActiveAndEnabled || !button.interactable || button.name == "RoomButton") continue;

                Graphic graphic = button.targetGraphic;
                var rect = (RectTransform)button.transform;
                var data = new PointerEventData(eventSystem) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)), button = PointerEventData.InputButton.Left };

                var hits = new List<RaycastResult>();
                eventSystem.RaycastAll(data, hits);
                bool reachable = hits.Count > 0 && (hits[0].gameObject == button.gameObject || hits[0].gameObject.transform.IsChildOf(button.transform));

                Color normal = graphic.canvasRenderer.GetColor();
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerEnterHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                Color hover = graphic.canvasRenderer.GetColor();
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerDownHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                Color pressed = graphic.canvasRenderer.GetColor();
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerExitHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                Color restored = graphic.canvasRenderer.GetColor();

                bool hoverOk = hover != normal;
                bool pressedOk = pressed != hover;
                bool restoreOk = Approximately(restored, normal);
                bool listeners = button.onClick.GetPersistentEventCount() > 0 || HasRuntimeListener(button);
                RedesLog.Info(RedesLog.TEST, $"ui-probe screen={screen} button={button.name} hover={(hoverOk ? "ok" : "FAIL")} pressed={(pressedOk ? "ok" : "FAIL")} restore={(restoreOk ? "ok" : "FAIL")} reachable={(reachable ? "ok" : "FAIL")} size={rect.rect.width:F0}x{rect.rect.height:F0}px listeners={(listeners ? "ok" : "none")}");
            }
        }

        private static bool Approximately(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a) < 0.05f;
        }

        private static bool HasRuntimeListener(Button button)
        {
            return button.GetComponentInParent<LobbyView>() != null || button.GetComponentInParent<MainMenuView>() != null || button.GetComponentInParent<ResultView>() != null;
        }

        private IEnumerator HostRoom()
        {
            yield return ProbeButtons("lobby");
            FindAnyObjectByType<LobbyView>().SetUsername(_botName);
            Flow.CreateRoom();
            yield return WaitFor(() => Flow.Phase == GamePhase.WaitingForPlayers, 30f, "host waiting for opponent");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("waiting_for_player");
        }

        private IEnumerator JoinRoom()
        {
            yield return ProbeButtons("lobby");
            FindAnyObjectByType<LobbyView>().SetUsername(_botName);

            Button roomButton = null;
            yield return WaitFor(() =>
            {
                roomButton = FindObjectsOfType<Button>().FirstOrDefault(b => b.name == "RoomButton" && b.isActiveAndEnabled);
                return roomButton != null;
            }, 90f, "room button visible in lobby");

            yield return new WaitForSeconds(0.5f);
            yield return Shot("room_list");
            roomButton?.onClick.Invoke();
        }

        private IEnumerator PlayMatch(int number)
        {
            yield return WaitFor(() => MatchRules.IsPlaying, 30f, $"match {number} playing");
            _combatStart = Time.time;
            _propsUntil = number == 1 ? Time.time + PropPhaseSeconds : 0f;
            yield return new WaitForSeconds(0.5f);
            yield return Shot($"fight_m{number}");
            float lastSync = 0f;
            bool hitShot = false;
            int startHealth = LocalHealth();

            while (!ResultShowing && Time.time - _combatStart < MatchTimeoutSeconds)
            {
                if (_quitAfter > 0f && Time.time - _combatStart > _quitAfter)
                {
                    RedesLog.Info(RedesLog.TEST, "abandoning the match on purpose");
                    yield return new WaitForSeconds(0.3f);
                    Application.Quit();
                    yield break;
                }

                if (Time.time - lastSync > SyncLogIntervalSeconds)
                {
                    lastSync = Time.time;
                    LogSync();
                }

                if (!hitShot && LocalHealth() < startHealth)
                {
                    hitShot = true;
                    yield return new WaitForSeconds(0.1f);
                    yield return Shot($"hit_feedback_m{number}");
                }

                yield return null;
            }

            if (!ResultShowing)
            {
                RedesLog.Error(RedesLog.TEST, $"match {number} timed out without a result");
                yield break;
            }

            yield return new WaitForSeconds(0.5f);
            yield return Shot($"result_m{number}");
            RedesLog.Info(RedesLog.TEST, $"match {number} finished after {Time.time - _combatStart:F1}s");
            yield return CheckFrozenAfterResult(number);
        }

        private IEnumerator CheckFrozenAfterResult(int number)
        {
            TryGetPlayers(out NetworkPlayer self, out NetworkPlayer other);
            Vector3 selfStart = self != null ? self.transform.position : Vector3.zero;
            Vector3 otherStart = other != null ? other.transform.position : Vector3.zero;

            yield return new WaitForSeconds(2.5f);

            TryGetPlayers(out self, out other);
            float selfMoved = self != null ? Vector3.Distance(selfStart, self.transform.position) : -1f;
            float otherMoved = other != null ? Vector3.Distance(otherStart, other.transform.position) : -1f;
            int bullets = FindObjectsOfType<Projectile>().Length;
            RedesLog.Info(RedesLog.TEST, string.Format(CultureInfo.InvariantCulture,
                "after-result m{0}: phase={1} selfMoved={2:F2} otherMoved={3:F2} bullets={4}",
                number, MatchRules.Phase, selfMoved, otherMoved, bullets));
        }

        private NetworkInputData BuildInput()
        {
            var input = new NetworkInputData();
            if (!TryGetPlayers(out NetworkPlayer self, out NetworkPlayer other)) return input;

            Vector3 targetPosition = other.transform.position;
            if (!_passive && Time.time < _propsUntil && TryFindNearestProp(self.transform.position, out Vector3 propPosition))
                targetPosition = propPosition;

            Vector3 toOther = targetPosition - self.transform.position;
            toOther.y = 0f;
            input.AimDirection = new Vector2(targetPosition.x, targetPosition.z);

            float elapsed = Time.time - _combatStart;
            if (toOther.magnitude > EngageDistance)
                input.Move = new Vector2(toOther.normalized.x, toOther.normalized.z);
            else
                input.Move = new Vector2(Mathf.Sin(elapsed * 2f), Mathf.Cos(elapsed * 1.3f)) * 0.6f;

            bool firePulse = Mathf.Repeat(elapsed * 4f, 1f) < 0.5f;
            input.Buttons.Set(InputButton.Fire, firePulse && !_passive && self.Health.IsAlive);
            input.Buttons.Set(InputButton.Reload, self.Ammo.CurrentAmmo == 0);
            input.Buttons.Set(InputButton.Crouch, Mathf.Repeat(elapsed, 9f) > 6f && Mathf.Repeat(elapsed, 9f) < 7f);
            input.Buttons.Set(InputButton.Teleport, Mathf.Repeat(elapsed, 11f) > 8f && Mathf.Repeat(elapsed, 11f) < 8.2f);
            return input;
        }

        private static bool TryFindNearestProp(Vector3 from, out Vector3 position)
        {
            position = Vector3.zero;
            float best = float.MaxValue;
            for (int id = 0; ; id++)
            {
                DestructibleProp prop = DestructibleRegistry.Find(id);
                if (prop == null) break;
                if (!prop.IsIntact) continue;

                Vector3 candidate = prop.transform.position;
                float distance = (candidate - from).sqrMagnitude;
                if (distance < best) { best = distance; position = candidate; }
            }
            return best < float.MaxValue;
        }

        private void LogSync()
        {
            if (!TryGetPlayers(out NetworkPlayer self, out NetworkPlayer other)) return;

            Vector3 a = self.transform.position;
            Vector3 b = other.transform.position;
            RedesLog.Info(RedesLog.SYNC, string.Format(CultureInfo.InvariantCulture,
                "view of {0}: self#{1} pos=({2:F2},{3:F2}) hp={4} ammo={5} | other#{6} pos=({7:F2},{8:F2}) hp={9}",
                RedesLog.Peer, self.Object.InputAuthority.PlayerId, a.x, a.z, self.Health.CurrentHealth, self.Ammo.CurrentAmmo,
                other.Object.InputAuthority.PlayerId, b.x, b.z, other.Health.CurrentHealth));
        }

        private bool TryGetPlayers(out NetworkPlayer self, out NetworkPlayer other)
        {
            self = null;
            other = null;
            foreach (NetworkPlayer player in Redes.Player.PlayerRegistry.All)
            {
                if (player.Object == null || !player.Object.IsValid) continue;
                if (player.Object.HasInputAuthority) self = player;
                else other = player;
            }
            return self != null && other != null && self.Health != null && self.Ammo != null && other.Health != null;
        }

        private int LocalHealth()
        {
            return TryGetPlayers(out NetworkPlayer self, out _) ? self.Health.CurrentHealth : int.MaxValue;
        }

        private static GameFlowController _flow;
        private static ResultView _result;
        private static GameFlowController Flow => _flow != null ? _flow : (_flow = FindAnyObjectByType<GameFlowController>());

        private static bool ResultShowing
        {
            get
            {
                var view = _result != null ? _result : (_result = FindAnyObjectByType<ResultView>(FindObjectsInactive.Include));
                return view != null && view.IsShowing;
            }
        }

        private IEnumerator WaitFor(System.Func<bool> condition, float timeoutSeconds, string label)
        {
            float start = Time.time;
            while (!condition())
            {
                if (Time.time - start > timeoutSeconds)
                {
                    RedesLog.Error(RedesLog.TEST, $"TIMEOUT waiting for: {label}");
                    yield break;
                }
                yield return null;
            }
            RedesLog.Info(RedesLog.TEST, $"OK {label} after {Time.time - start:F1}s");
        }

        private IEnumerator Shot(string label)
        {
            yield return new WaitForEndOfFrame();
            if (string.IsNullOrEmpty(_shotsDir)) yield break;

            string path = Path.Combine(_shotsDir, $"{RedesLog.Peer}_{++_shotIndex:00}_{label}.png");
            ScreenCapture.CaptureScreenshot(path);
            RedesLog.Info(RedesLog.TEST, $"screenshot {path}");
            yield return null;
        }
    }
}

#endif
