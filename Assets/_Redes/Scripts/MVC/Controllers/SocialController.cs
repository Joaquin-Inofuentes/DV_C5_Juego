using System;
using System.Collections.Generic;
using System.Linq;
using Redes.Core;
using Redes.Photon;
using Redes.Services;
using Redes.Social;
using Redes.Views;
using UnityEngine;

namespace Redes.Controllers
{
    /// <summary>
    /// MVC controller de presencia e invitaciones: publica donde esta este jugador, lee a los demas y aplica las
    /// reglas de Social/. Las pantallas solo leen de aca y avisan los toques.
    /// </summary>
    public class SocialController : MonoBehaviour
    {
        private const double ReadEvery = 2.2, PublishGap = 1.3, VerdictTimeout = 10;

        public static SocialController Instance { get; private set; }

        public readonly PresenceBook Presence = new PresenceBook();
        public readonly Inbox Inbox = new Inbox();
        public HostInvites Host { get; private set; }
        public bool Connected { get; private set; }
        public string Notice { get; private set; } = "";
        public double NoticeAt { get; private set; }
        public double Now => Time.realtimeSinceStartupAsDouble;
        public string Me => _service.Me;

        public static bool AllowInvites
        {
            get => RedesLog.ReadArgument("-sininvitaciones") == null && PlayerPrefs.GetInt("invitaciones", 1) == 1;
            set => PlayerPrefs.SetInt("invitaciones", value ? 1 : 0);
        }

        private UnityPresenceService _service;
        private GameFlowController _flow;
        private UnityPresenceService.Snapshot _last;
        private readonly List<string> _replies = new List<string>();
        private readonly Dictionary<string, double> _gone = new Dictionary<string, double>();
        private double _nextRead, _nextPublish, _lastPublish;
        private string _published = "", _joinedRoom = "";
        private int _beat;
        private bool _busy, _guest;

        public static void Attach(GameFlowController flow)
        {
            if (!UnityCloud.Enabled) return;
            if (Instance == null)
            {
                var go = new GameObject("[Social]");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<SocialController>();
                Instance._service = new UnityPresenceService(RedesLog.ReadArgument("-sala"));
                InviteToastView.Create(go.transform, Instance);
            }
            Instance._flow = flow;
        }

        // ---- lo que piden las pantallas ----
        public void OpenRoom(string session)
        {
            if (Host != null && Host.Room.Session == session) return;
            Host = new HostInvites();
            Host.Room.Session = session;
            Host.Room.Max = MatchSetup.MaxSoldiers;
        }

        /// <summary>La sala arranco: lo pendiente se cancela.</summary>
        public void CloseRoom() { Host?.Close(Now); Poke(); }

        public void LeaveRoom() { CloseRoom(); Host = null; _guest = false; _joinedRoom = ""; Poke(); }

        public void Invite(string id) { if (Host != null && Host.Invite(id, Now)) Poke(); }

        public void InviteAll() { if (Host != null && Host.InviteAll(Presence.Candidates(Me, Now), Now) > 0) Poke(); }

        public void Accept(string hostId) { Incoming i = Inbox.Accept(hostId, Now); if (i != null) Reply(i, true); }

        public void Reject(string hostId) { Incoming i = Inbox.Reject(hostId); if (i != null) Reply(i, false); }

        private void Reply(Incoming i, bool yes)
        {
            _replies.Add($"{i.HostId},{i.Session},{i.Seq},{(yes ? 1 : 0)}");
            if (_replies.Count > 5) _replies.RemoveAt(0);
            Poke();
        }

        private void Poke() => _nextPublish = 0;

        private void Say(string text) { Notice = text; NoticeAt = Now; }

        // ---- el ciclo ----
        private PresenceState MyState()
        {
            GamePhase phase = _flow != null ? _flow.Phase : GamePhase.MainMenu;
            bool playing = phase == GamePhase.Playing || phase == GamePhase.Finished || phase == GamePhase.SearchingSession;
            if (playing && SplitScreen.Enabled) return PresenceState.InSolo;
            if (Host != null) return Host.Room.Open ? PresenceState.InRoom : PresenceState.InMatch;
            if (_guest) return playing ? PresenceState.InMatch : PresenceState.InRoom;
            return playing ? PresenceState.InMatch : PresenceState.Available;
        }

        private void Update()
        {
            double now = Now;
            var net = HostNetworkService.Instance;
            if (Host != null && net != null && net.IsRunning) Host.Room.Players = Mathf.Max(1, net.ConnectedPlayers);
            else if (Host != null) Host.Room.Players = Mathf.Max(1, Presence.Inside(Host.Room.Session, now).Count(p => p.Id != _service.Me) + 1);
            if (Host != null) Host.Room.TakenColors = TakenColors(net);
            Host?.Tick(Presence, now);
            if (!_busy && (now >= _nextRead || now >= _nextPublish)) Sync();
        }

        private static int TakenColors(HostNetworkService net)
        {
            var info = net != null && net.IsRunning && net.Runner != null && net.Runner.SessionInfo.IsValid ? net.Runner.SessionInfo : null;
            return info?.Properties != null && info.Properties.TryGetValue(RoomInfo.TakenKey, out var mask) ? (int)mask : 1 << Hues.Saved;
        }

        private async void Sync()
        {
            _busy = true;
            try
            {
                if (!await UnityCloud.Ready()) { _nextRead = _nextPublish = Now + 15; return; }
                if (!Connected)
                {
                    Connected = await _service.Enter(Compose());
                    _nextRead = _nextPublish = Now + (Connected ? PublishGap : 8);
                    return;
                }
                if (Now >= _nextRead)
                {
                    _nextRead = Now + ReadEvery;
                    _last = await _service.Read();
                    if (_last?.players != null) Apply(_last);
                }
                var data = Compose();
                string text = JsonUtility.ToJson(data);
                // El latido sale cada tanto aunque no cambie nada; los cambios salen enseguida (sin pasar el limite).
                if (Now - _lastPublish >= PublishGap && (text != _published || Now - _lastPublish >= SocialRules.BeatEvery))
                {
                    data.b.value = (++_beat).ToString();
                    _lastPublish = Now;
                    if (await _service.Publish(data)) { _published = text; Host?.Delivered(Now); }
                    else Connected = _beat % 4 != 0;   // si falla seguido, volver a entrar
                }
                _nextPublish = _lastPublish + (text != _published ? PublishGap : SocialRules.BeatEvery);
            }
            catch (Exception e) { RedesLog.Warn(RedesLog.LOBBY, "[PRESENCIA] " + e.Message); _nextRead = _nextPublish = Now + 8; }
            finally { _busy = false; }
        }

        private static string Clean(string text) => text.Replace("|", " ").Replace(",", " ").Replace(";", " ");

        private UnityPresenceService.Data Compose()
        {
            var d = new UnityPresenceService.Data();
            PresenceState state = MyState();
            d.n.value = PlayerName.Current;
            d.s.value = state.ToString();
            d.b.value = _beat.ToString();
            d.a.value = AllowInvites ? "1" : "0";
            string room = Host != null ? Host.Room.Session : _joinedRoom;
            d.m.value = room.Length > 0 ? room : "-";
            if (_replies.Count > 0) d.y.value = string.Join(";", _replies);
            if (Host != null)
            {
                d.h.value = $"{Clean(Host.Room.Session)}|{Host.Room.Players}|{Host.Room.Max}|{Host.Room.TakenColors}";
                var list = Host.Records.Where(r => r.State == InviteState.Sending || r.State == InviteState.Pending || r.Verdict != Verdict.None)
                    .Select(r => $"{r.Target},{r.Seq},{(r.Verdict == Verdict.None ? 0 : (int)r.Verdict)}").ToList();
                if (list.Count > 0) d.i.value = string.Join(";", list);
            }
            return d;
        }

        private void Apply(UnityPresenceService.Snapshot snap)
        {
            double now = Now;
            var people = new List<PlayerPresence>();
            var offers = new List<Incoming>();
            var verdicts = new Dictionary<string, Verdict>();
            foreach (var m in snap.players)
            {
                if (m.data?.n == null) continue;
                Enum.TryParse(m.data.s.value, out PresenceState state);
                int.TryParse(m.data.b.value, out int beat);
                people.Add(new PlayerPresence { Id = m.id, Name = m.data.n.value, State = state, Beat = beat, AllowInvites = m.data.a.value != "0", Room = m.data.m.value == "-" ? "" : m.data.m.value });
                string[] room = m.data.h.value.Split('|');
                if (m.id == Me || room.Length < 4) continue;
                foreach (string item in m.data.i.value.Split(';'))
                {
                    string[] f = item.Split(',');
                    if (f.Length < 3 || f[0] != Me || !int.TryParse(f[1], out int seq)) continue;
                    if (f[2] == "0") offers.Add(new Incoming { HostId = m.id, HostName = m.data.n.value, Session = room[0], Seq = seq, Players = int.Parse(room[1]), Max = int.Parse(room[2]), TakenColors = int.Parse(room[3]) });
                    else verdicts[m.id + ":" + seq] = (Verdict)int.Parse(f[2]);
                }
            }
            Presence.Sync(people, now);
            // Lo que el dueno recibe.
            if (Host != null)
                foreach (var m in snap.players)
                    foreach (string item in (m.data?.y?.value ?? "-").Split(';'))
                    {
                        string[] f = item.Split(',');
                        if (f.Length == 4 && f[0] == Me && f[1] == Clean(Host.Room.Session) && int.TryParse(f[2], out int seq) && Host.Of(m.id) != null)
                        {
                            Verdict before = Host.Of(m.id).Verdict;
                            Host.Respond(m.id, seq, f[3] == "1", now);
                            if (Host.Of(m.id).Verdict != before) Poke();
                        }
                    }
            // Lo que me llega a mi.
            Inbox.Sync(offers, MyState() == PresenceState.Available && AllowInvites, now);
            Incoming waiting = Inbox.Waiting;
            if (waiting != null)
            {
                verdicts.TryGetValue(waiting.HostId + ":" + waiting.Seq, out Verdict verdict);
                if (verdict == Verdict.Welcome) Join(waiting);
                else if (verdict != Verdict.None) { Inbox.Resolve(waiting.HostId); Say(verdict == Verdict.Full ? "Sala llena" : "La sala ya no está disponible"); }
                else if (now - waiting.Since > VerdictTimeout || Presence.StateOf(waiting.HostId, now) == PresenceState.Offline) { Inbox.Resolve(waiting.HostId); Say("La sala no respondió"); }
            }
            // El dueno del lobby de presencia saca a los que cerraron la pestana hace rato.
            if (snap.hostId != Me) return;
            foreach (var p in people)
            {
                if (Presence.StateOf(p.Id, now) != PresenceState.Offline) { _gone.Remove(p.Id); continue; }
                if (!_gone.ContainsKey(p.Id)) _gone[p.Id] = now;
                else if (now - _gone[p.Id] > 30) { _gone.Remove(p.Id); _ = _service.Remove(p.Id); break; }
            }
        }

        private void Join(Incoming i)
        {
            Inbox.Resolve(i.HostId);
            MenuController.JoinInvite(new RoomInfo { Session = i.Session, Players = i.Players, Max = i.Max, TakenColors = i.TakenColors, Configuring = true });
        }

        /// <summary>Entro a una sala (a mano o por invitacion).</summary>
        public void Joined(string session) { _guest = true; _joinedRoom = session; Inbox.Clear(); Poke(); }
    }
}
