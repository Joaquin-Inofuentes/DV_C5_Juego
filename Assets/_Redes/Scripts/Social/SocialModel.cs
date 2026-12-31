using System;
using System.Collections.Generic;
using System.Linq;

// Logica de presencia e invitaciones, sin Unity ni red: se prueba con Tools/tests/Social.
// Los tiempos son segundos de un reloj monotonico local; nunca se comparan relojes de dos equipos.
namespace Redes.Social
{
    public enum PresenceState { Available, InRoom, InMatch, InSolo, Offline }
    public enum InviteState { Idle, Sending, Pending, Accepted, Rejected, Expired, Cancelled }
    /// <summary>Lo que el dueno le contesta a quien acepto.</summary>
    public enum Verdict { None, Welcome, Full, Closed }

    public static class SocialRules
    {
        public const double InviteTtl = 20, BulkCooldown = 15, RejectCooldown = 30, ExpiredCooldown = 10, PresenceTtl = 25, BeatEvery = 10;
        public const int BulkMax = 20, ToastMax = 3;
    }

    /// <summary>Un jugador conectado, tal como lo publica en el lobby de presencia.</summary>
    public class PlayerPresence
    {
        public string Id, Name, Room = "";
        public PresenceState State;
        public bool AllowInvites = true;
        public int Beat;
    }

    public class RoomState
    {
        public string Session = "";
        public int Players = 1, Max = 8, TakenColors;
        public bool Open = true;
        public bool Full => Players >= Max;
    }

    /// <summary>La invitacion de una sala a un jugador.</summary>
    public class InviteRecord
    {
        public string Target;
        public int Seq;
        public InviteState State;
        public double Since;   // cuando entro en este estado
        public Verdict Verdict;
    }

    /// <summary>Quien sigue conectado: si su latido no cambia en PresenceTtl segundos, se fue.</summary>
    public class PresenceBook
    {
        private readonly Dictionary<string, (PlayerPresence player, double seen)> _all = new Dictionary<string, (PlayerPresence, double)>();

        public void Sync(IEnumerable<PlayerPresence> snapshot, double now)
        {
            var present = new HashSet<string>();
            foreach (PlayerPresence p in snapshot)
            {
                present.Add(p.Id);
                bool moved = !_all.TryGetValue(p.Id, out var old) || old.player.Beat != p.Beat || old.player.State != p.State;
                _all[p.Id] = (p, moved ? now : old.seen);
            }
            foreach (string gone in _all.Keys.Where(id => !present.Contains(id)).ToList()) _all.Remove(gone);
        }

        public PresenceState StateOf(string id, double now) =>
            _all.TryGetValue(id, out var e) && now - e.seen < SocialRules.PresenceTtl ? e.player.State : PresenceState.Offline;

        public PlayerPresence Get(string id) => _all.TryGetValue(id, out var e) ? e.player : null;

        public IEnumerable<PlayerPresence> Online(double now) =>
            _all.Values.Where(e => now - e.seen < SocialRules.PresenceTtl && e.player.State != PresenceState.Offline).OrderByDescending(e => e.seen).Select(e => e.player);

        /// <summary>Lista B: los que se pueden invitar, los de actividad mas reciente primero.</summary>
        public List<PlayerPresence> Candidates(string me, double now) =>
            Online(now).Where(p => p.Id != me && p.State == PresenceState.Available && p.AllowInvites).ToList();

        /// <summary>Lista A: los que estan adentro de la sala.</summary>
        public List<PlayerPresence> Inside(string session, double now) =>
            Online(now).Where(p => p.Room == session && (p.State == PresenceState.InRoom || p.State == PresenceState.InMatch)).ToList();
    }

    /// <summary>Las invitaciones de una sala. La autoridad es quien la creo.</summary>
    public class HostInvites
    {
        private readonly Dictionary<string, InviteRecord> _records = new Dictionary<string, InviteRecord>();
        private readonly HashSet<string> _admitted = new HashSet<string>();
        private double _bulkUntil;
        private int _seq;

        public RoomState Room { get; } = new RoomState();
        public IEnumerable<InviteRecord> Records => _records.Values;
        public InviteRecord Of(string target) => _records.TryGetValue(target, out var r) ? r : null;
        public InviteState StateOf(string target) => Of(target)?.State ?? InviteState.Idle;
        public double BulkWait(double now) => Math.Max(0, _bulkUntil - now);

        /// <summary>Segundos que faltan para poder reinvitarlo.</summary>
        public double Cooldown(string target, double now)
        {
            InviteRecord r = Of(target);
            if (r == null) return 0;
            double length = r.State == InviteState.Rejected ? SocialRules.RejectCooldown : r.State == InviteState.Expired ? SocialRules.ExpiredCooldown : 0;
            return Math.Max(0, r.Since + length - now);
        }

        public bool CanInvite(string target, double now)
        {
            if (!Room.Open || Room.Full) return false;
            InviteState s = StateOf(target);
            if (s == InviteState.Sending || s == InviteState.Pending) return false;
            return Cooldown(target, now) <= 0;
        }

        public bool Invite(string target, double now)
        {
            if (!CanInvite(target, now)) return false;
            _records[target] = new InviteRecord { Target = target, Seq = ++_seq, State = InviteState.Sending, Since = now };
            return true;
        }

        public int InviteAll(IEnumerable<PlayerPresence> candidates, double now)
        {
            if (!Room.Open || Room.Full || BulkWait(now) > 0) return 0;
            // Solo los que no tienen nada en curso: una rechazada o vencida ya enfriada vuelve a estar libre.
            int sent = candidates.Where(p => CanInvite(p.Id, now)).Take(SocialRules.BulkMax).Count(p => Invite(p.Id, now));
            if (sent > 0) _bulkUntil = now + SocialRules.BulkCooldown;
            return sent;
        }

        /// <summary>Lo enviado ya quedo publicado: pasa a pendiente.</summary>
        public void Delivered(double now)
        {
            foreach (var r in _records.Values) if (r.State == InviteState.Sending) Set(r, InviteState.Pending, now);
        }

        /// <summary>Respuesta de un jugador. Las viejas o de invitaciones canceladas se descartan.</summary>
        public Verdict Respond(string target, int seq, bool accept, double now)
        {
            InviteRecord r = Of(target);
            if (r == null || r.Seq != seq) return Verdict.Closed;
            if (r.Verdict != Verdict.None) return r.Verdict;
            if (r.State != InviteState.Pending && r.State != InviteState.Sending) return r.Verdict = accept ? Verdict.Closed : Verdict.None;
            if (!accept) { Set(r, InviteState.Rejected, now); return Verdict.None; }
            if (!Room.Open) { Set(r, InviteState.Cancelled, now); return r.Verdict = Verdict.Closed; }
            if (Room.Players + _admitted.Count >= Room.Max) { Set(r, InviteState.Cancelled, now); return r.Verdict = Verdict.Full; }
            _admitted.Add(target);   // el cupo queda reservado hasta que aparezca adentro
            Set(r, InviteState.Accepted, now);
            return r.Verdict = Verdict.Welcome;
        }

        /// <summary>Vencimientos, desconexiones, los que entraron a mano y los que se fueron a jugar otra cosa.</summary>
        public void Tick(PresenceBook presence, double now)
        {
            foreach (InviteRecord r in _records.Values.ToList())
            {
                PlayerPresence p = presence.Get(r.Target);
                if (presence.StateOf(r.Target, now) != PresenceState.Offline && p.Room == Room.Session && Room.Session != "")
                {
                    _records.Remove(r.Target);   // ya esta adentro (aceptando o a mano)
                    _admitted.Remove(r.Target);
                    continue;
                }
                // Acepto pero nunca llego (fallo al entrar): se libera el cupo reservado.
                if (r.State == InviteState.Accepted && now - r.Since > SocialRules.InviteTtl) { _records.Remove(r.Target); _admitted.Remove(r.Target); continue; }
                if (r.State != InviteState.Pending && r.State != InviteState.Sending) continue;
                if (presence.StateOf(r.Target, now) != PresenceState.Available) Set(r, InviteState.Cancelled, now);
                else if (now - r.Since >= SocialRules.InviteTtl) Set(r, InviteState.Expired, now);
            }
        }

        /// <summary>La sala arranco o se cerro: nada pendiente puede aceptarse despues.</summary>
        public void Close(double now)
        {
            Room.Open = false;
            foreach (var r in _records.Values)
                if (r.State == InviteState.Pending || r.State == InviteState.Sending) Set(r, InviteState.Cancelled, now);
        }

        private static void Set(InviteRecord r, InviteState state, double now) { r.State = state; r.Since = now; }
    }

    /// <summary>Una invitacion que me llego.</summary>
    public class Incoming
    {
        public string HostId, HostName, Session;
        public int Seq, Players, Max, TakenColors;
        public double Since;
        public bool Accepted;
        public double TimeLeft(double now) => Math.Max(0, SocialRules.InviteTtl - (now - Since));
    }

    /// <summary>Las invitaciones que recibo, de una o varias salas a la vez.</summary>
    public class Inbox
    {
        private readonly Dictionary<string, Incoming> _open = new Dictionary<string, Incoming>();
        private readonly HashSet<string> _closed = new HashSet<string>();   // "host:seq" ya contestadas o vencidas

        public List<Incoming> Visible => _open.Values.OrderBy(i => i.Since).Take(SocialRules.ToastMax).ToList();
        public Incoming Waiting => _open.Values.FirstOrDefault(i => i.Accepted);

        /// <summary>offers: lo que hoy publica cada dueno para mi. Lo que deja de publicarse se cancela.</summary>
        public void Sync(IEnumerable<Incoming> offers, bool available, double now)
        {
            var seen = new HashSet<string>();
            foreach (Incoming o in offers)
            {
                if (_closed.Contains(Key(o))) continue;
                if (_open.TryGetValue(o.HostId, out var had) && had.Seq == o.Seq) { had.Players = o.Players; had.Max = o.Max; had.TakenColors = o.TakenColors; }
                else if (available) { o.Since = now; _open[o.HostId] = o; }
                seen.Add(o.HostId);
            }
            foreach (var pair in _open.ToList())
                if (!pair.Value.Accepted && (!seen.Contains(pair.Key) || !available || pair.Value.TimeLeft(now) <= 0)) Drop(pair.Key);
        }

        /// <summary>Aceptar una descarta las demas.</summary>
        public Incoming Accept(string hostId, double now)
        {
            if (Waiting != null || !_open.TryGetValue(hostId, out var chosen) || chosen.TimeLeft(now) <= 0) return null;
            chosen.Accepted = true;
            chosen.Since = now;
            foreach (string other in _open.Keys.Where(k => k != hostId).ToList()) Drop(other);
            return chosen;
        }

        public Incoming Reject(string hostId) => _open.TryGetValue(hostId, out var i) ? Drop(hostId) : null;

        /// <summary>El dueno contesto (o se fue): se termina la espera.</summary>
        public void Resolve(string hostId) { if (_open.ContainsKey(hostId)) Drop(hostId); }

        public void Clear() { foreach (string k in _open.Keys.ToList()) Drop(k); }

        private Incoming Drop(string hostId)
        {
            Incoming i = _open[hostId];
            _closed.Add(Key(i));
            _open.Remove(hostId);
            return i;
        }

        private static string Key(Incoming i) => i.HostId + ":" + i.Session + ":" + i.Seq;
    }

    /// <summary>Texto de cada estado para la lista del dueno.</summary>
    public static class InviteText
    {
        public static string Of(InviteRecord r, double now)
        {
            if (r == null) return "";
            int s = (int)(now - r.Since);
            switch (r.State)
            {
                case InviteState.Sending: return "Enviando…";
                case InviteState.Pending: return s < 2 ? "Solicitud enviada" : $"Pendiente (hace {s} s)";
                case InviteState.Accepted: return "Aceptada, entrando…";
                case InviteState.Rejected: return $"Rechazada (hace {s} s)";
                case InviteState.Expired: return $"Sin respuesta (hace {s} s)";
                case InviteState.Cancelled: return "Cancelada";
                default: return "";
            }
        }
    }
}
