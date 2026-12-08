using System.Collections;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using Redes.Combat;
using Redes.Controllers;
using Redes.Core;
using Redes.Views;

namespace Redes.Photon
{
    /// <summary>
    /// Networked match referee. The state authority (host) detects a death and announces the result to every
    /// client by RPC; it also coordinates the rematch handshake and the "back to menu" notification.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class MatchNetworkController : NetworkBehaviour
    {
        private const float AutoReturnDelaySeconds = 1.5f;
        private const float RematchLoadingSeconds = 2f;
        private const float RematchStartSeconds = 0.5f;
        private const float SoundVolume = 0.2f;
        private const float MusicVolume = 0.5f;
        private const float SparkFeedbackRadius = 1.5f;
        private const int ObstacleLayer = 6;

        [SerializeField] private MatchController _matchController;
        [SerializeField] private GameEventBus _eventBus;
        [SerializeField] private AudioClip _winSound;
        [SerializeField] private AudioClip _loseSound;
        [SerializeField] private AudioClip _bgmSound;

        private AudioSource _audioSource;

        [Networked] public int ReadyForRematchCount { get; set; }
        [Networked, OnChangedRender(nameof(OnPhaseReplicated))] public MatchPhase Phase { get; set; }
        [Networked] private TickTimer PhaseTimer { get; set; }

        private const float ReadySettleSeconds = 1.5f;

        // Test hook: -matchseconds N shortens the match so the time-up path can be audited quickly.
        private static readonly float MatchSeconds =
            float.TryParse(RedesLog.ReadArgument("-matchseconds"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float custom) && custom > 0f
                ? custom : GameConstants.MATCH_SECONDS;

        private MatchPhase _appliedPhase = MatchPhase.WaitingForPlayers;
        private float _readySince = -1f;
        private bool _separationLogged;
        private int _separationAttempts;
        private const int MaxSeparationAttempts = 5;
        private bool _announcedInitial;

        /// <summary>Raised on every peer when the replicated phase changes.</summary>
        public event System.Action<MatchPhase> PhaseChanged;

        public float PhaseTotalSeconds => Phase switch
        {
            MatchPhase.Countdown => GameConstants.COUNTDOWN_SECONDS,
            MatchPhase.Playing => MatchSeconds,
            _ => 0f
        };

        public float PhaseRemainingSeconds
        {
            get
            {
                if (Runner == null || !PhaseTimer.IsRunning) return 0f;
                return PhaseTimer.RemainingTime(Runner) ?? 0f;
            }
        }

        /// <summary>0 at the start of the phase, 1 when it ends (the donut fills up as time runs out).</summary>
        public float PhaseProgress
        {
            get
            {
                float total = PhaseTotalSeconds;
                return total <= 0f ? (Phase == MatchPhase.Finished ? 1f : 0f) : Mathf.Clamp01(1f - PhaseRemainingSeconds / total);
            }
        }

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.loop = true;
            _audioSource.volume = MusicVolume;
        }

        public override void Spawned()
        {
            _appliedPhase = MatchPhase.WaitingForPlayers;
            ApplyPhase();

            if (_bgmSound != null)
            {
                _audioSource.clip = _bgmSound;
                _audioSource.Play();
            }

            if (_eventBus != null && Object.HasStateAuthority)
                _eventBus.OnPlayerDied += HandlePlayerDied;
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            Unsubscribe();
            MatchRules.Publish(MatchPhase.WaitingForPlayers);
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Unsubscribe()
        {
            if (_eventBus != null) _eventBus.OnPlayerDied -= HandlePlayerDied;
        }

        public override void FixedUpdateNetwork()
        {
            MatchRules.Publish(Phase);
            if (!Object.HasStateAuthority) return;

            switch (Phase)
            {
                case MatchPhase.WaitingForPlayers:
                    if (CountReadyPlayers() < GameConstants.MIN_PLAYERS_TO_START) _readySince = -1f;
                    else if (_readySince < 0f) _readySince = Time.time;
                    else if (Time.time - _readySince >= ReadySettleSeconds && EnsureSeparatedSpawns()) EnterPhase(MatchPhase.Countdown, GameConstants.COUNTDOWN_SECONDS);
                    break;

                case MatchPhase.Countdown:
                    if (CountReadyPlayers() < GameConstants.MIN_PLAYERS_TO_START) EnterPhase(MatchPhase.WaitingForPlayers, 0f);
                    else if (PhaseTimer.Expired(Runner)) EnterPhase(MatchPhase.Playing, MatchSeconds);
                    break;

                case MatchPhase.Playing:
                    if (CountReadyPlayers() < GameConstants.MIN_PLAYERS_TO_START) FinishByForfeit();
                    else if (PhaseTimer.Expired(Runner)) FinishByTimeUp();
                    break;
            }
        }

        public override void Render()
        {
            if (Phase != _appliedPhase) ApplyPhase();
        }

        private void OnPhaseReplicated()
        {
            ApplyPhase();
        }

        private void ApplyPhase()
        {
            if (_announcedInitial && _appliedPhase == Phase) return;
            _announcedInitial = true;

            _appliedPhase = Phase;
            MatchRules.Publish(Phase);
            GameMessages.PhaseChanged(Phase);
            PhaseChanged?.Invoke(Phase);
        }

        private void EnterPhase(MatchPhase next, float seconds)
        {
            Phase = next;
            PhaseTimer = seconds > 0f ? TickTimer.CreateFromSeconds(Runner, seconds) : default;
            MatchRules.Publish(next);
            RedesLog.Info(RedesLog.MATCH, $"Host moved the match to {next}");
        }

        /// <summary>
        /// Host only. Returns true when every pair of players starts far enough apart; otherwise it moves the
        /// later player to the best spawn point and asks to be checked again on the next tick.
        /// </summary>
        private bool EnsureSeparatedSpawns()
        {
            var players = new System.Collections.Generic.List<NetworkObject>();
            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                var playerObject = Redes.Player.PlayerLookup.Find(Runner, player);
                if (playerObject != null) players.Add(playerObject);
            }
            players.Sort((a, b) => a.InputAuthority.PlayerId.CompareTo(b.InputAuthority.PlayerId));

            for (int i = 1; i < players.Count; i++)
            {
                float distance = PlayerSpawner.FlatDistance(players[0].transform.position, players[i].transform.position);
                if (distance >= GameConstants.MIN_SPAWN_SEPARATION)
                {
                    if (!_separationLogged) RedesLog.Info(RedesLog.SYNC, $"spawn separation ok: players are {distance:F1} units apart");
                    _separationLogged = true;
                    continue;
                }

                var spawner = FindFirstObjectByType<PlayerSpawner>();
                if (spawner == null || ++_separationAttempts > MaxSeparationAttempts) return true;

                var occupied = new System.Collections.Generic.List<Vector3> { players[0].transform.position };
                Vector3 corrected = spawner.PickSeparatedPoint(occupied);
                var controller = players[i].GetComponent<CharacterController>();
                if (controller != null) controller.enabled = false;
                players[i].transform.position = corrected;
                if (controller != null) controller.enabled = true;
                RedesLog.Warn(RedesLog.SYNC, $"spawn separation corrected: players were {distance:F1} apart, moved player {players[i].InputAuthority} to {corrected}");
                return false;
            }
            return true;
        }

        private int CountReadyPlayers()
        {
            int ready = 0;
            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                var playerObject = Redes.Player.PlayerLookup.Find(Runner, player);
                if (playerObject != null && playerObject.TryGetComponent(out Redes.Player.PlayerHealth health) && health.IsAlive) ready++;
            }
            return ready;
        }

        private void HandlePlayerDied(PlayerRef victim, PlayerRef attacker)
        {
            if (Object == null || !Object.IsValid || !Object.HasStateAuthority || Phase != MatchPhase.Playing) return;

            Finish(victim, attacker, false);
        }

        private void FinishByTimeUp()
        {
            PlayerRef best = PlayerRef.None;
            PlayerRef worst = PlayerRef.None;
            int bestHealth = int.MinValue;
            int worstHealth = int.MaxValue;
            bool tie = true;

            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                var playerObject = Redes.Player.PlayerLookup.Find(Runner, player);
                if (playerObject == null || !playerObject.TryGetComponent(out Redes.Player.PlayerHealth health)) continue;

                if (health.CurrentHealth > bestHealth) { bestHealth = health.CurrentHealth; best = player; }
                if (health.CurrentHealth < worstHealth) { worstHealth = health.CurrentHealth; worst = player; }
            }

            tie = bestHealth == worstHealth;
            RedesLog.Info(RedesLog.MATCH, $"Time is up. Best health {bestHealth}, worst health {worstHealth}, tie={tie}");
            Finish(worst, best, tie);
        }

        private void FinishByForfeit()
        {
            PlayerRef survivor = PlayerRef.None;
            foreach (PlayerRef player in Runner.ActivePlayers) { survivor = player; break; }

            RedesLog.Info(RedesLog.MATCH, $"Opponent left the match, {survivor} wins by forfeit");
            Finish(PlayerRef.None, survivor, false);
        }

        private void Finish(PlayerRef loser, PlayerRef winner, bool draw)
        {
            EnterPhase(MatchPhase.Finished, 0f);
            RedesLog.Info(RedesLog.MATCH, $"Announcing result to everyone. Loser={loser} Winner={winner} Draw={draw}");
            RpcAnnounceResult(loser, winner, draw);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RpcAnnounceResult(PlayerRef loser, PlayerRef winner, bool draw)
        {
            MatchResult result = draw ? MatchResult.Draw : Runner.LocalPlayer == loser ? MatchResult.Lose : MatchResult.Win;
            RedesLog.Info(RedesLog.SYNC, $"result received on {Runner.LocalPlayer}: {result}");

            if (result == MatchResult.Win) GameMessages.WinLog();
            else if (result == MatchResult.Lose) GameMessages.LoseLog();
            else GameMessages.DrawNotified(Runner.LocalPlayer);

            PlayResultSound(result == MatchResult.Lose ? _loseSound : _winSound);
            ResolveMatchController()?.NotifyResult(result);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RpcPropDestroyed(int propId)
        {
            DestructibleRegistry.Find(propId)?.Break();
        }

        [Rpc(RpcSources.All, RpcTargets.All)]
        public void RpcPlaySparkVfx(Vector3 position, Vector3 normal)
        {
            if (VFXManager.Instance != null)
            {
                Quaternion rotation = normal != Vector3.zero ? Quaternion.LookRotation(normal) : Quaternion.identity;
                VFXManager.Instance.PlaySpark(position, rotation);
                RedesLog.Info(RedesLog.VFX, $"spark played at {position} on {Runner.LocalPlayer}");
            }

            foreach (Collider hit in Physics.OverlapSphere(position, SparkFeedbackRadius))
            {
                if (hit.gameObject.layer != ObstacleLayer && !hit.CompareTag("Obstacle") && hit.GetComponentInParent<IDamageable>() == null) continue;

                hit.GetComponentInParent<ObstacleHitFeedback>()?.DoBounce();
            }
        }

        public void SetLocalPlayerReady()
        {
            RpcSetReadyForRematch();
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RpcSetReadyForRematch(RpcInfo info = default)
        {
            ReadyForRematchCount++;
            RedesLog.Info(RedesLog.MATCH, $"Rematch ready {ReadyForRematchCount}/{GameConstants.MAX_PLAYERS} (from {info.Source})");

            if (ReadyForRematchCount == 1) RpcBroadcastOpponentReady(info.Source);
            else if (ReadyForRematchCount >= GameConstants.MAX_PLAYERS) StartCoroutine(RematchSequence());
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcBroadcastOpponentReady(PlayerRef readyPlayer)
        {
            if (Runner.LocalPlayer == readyPlayer) return;
            ResolveMatchController()?.UpdateRematchStatus("The other player wants a rematch. Press Retry to fight again.");
        }

        public void NotifyReturnToLobby()
        {
            if (Object == null || !Object.IsValid) return;
            RpcNotifyLobbyClicked();
        }

        [Rpc(RpcSources.All, RpcTargets.All)]
        private void RpcNotifyLobbyClicked(RpcInfo info = default)
        {
            if (Runner.LocalPlayer == info.Source) return;

            ResolveMatchController()?.UpdateRematchStatus("The other player went back to the menu");
            StartCoroutine(ReturnToLobbyAfterDelay());
        }

        private IEnumerator ReturnToLobbyAfterDelay()
        {
            yield return new WaitForSeconds(AutoReturnDelaySeconds);
            FindFirstObjectByType<GameFlowController>()?.TriggerReturnToLobby();
        }

        private IEnumerator RematchSequence()
        {
            RpcBroadcastRematchStatus("Please wait, loading...");
            yield return new WaitForSeconds(RematchLoadingSeconds);

            RpcBroadcastRematchStatus("Match restarted");
            yield return new WaitForSeconds(RematchStartSeconds);

            ReadyForRematchCount = 0;
            int sceneIndex = SceneManager.GetActiveScene().buildIndex;
            RedesLog.Info(RedesLog.MATCH, $"Reloading scene {sceneIndex} for the rematch");
            Runner.LoadScene(SceneRef.FromIndex(sceneIndex));
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RpcBroadcastRematchStatus(string text)
        {
            ResolveMatchController()?.UpdateRematchStatus(text);
        }

        private MatchController ResolveMatchController()
        {
            if (_matchController == null) _matchController = FindFirstObjectByType<MatchController>();
            return _matchController;
        }

        private void PlayResultSound(AudioClip clip)
        {
            if (clip != null && Camera.main != null)
                AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, SoundVolume);
        }
    }
}
