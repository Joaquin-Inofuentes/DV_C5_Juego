// dotnet run --project Tools/tests/Social
using System;
using System.Linq;
using Redes.Social;

int failed = 0, total = 0;
void Check(string name, bool ok) { total++; if (!ok) failed++; Console.WriteLine((ok ? "OK    " : "FALLA ") + name); }
PlayerPresence P(string id, PresenceState s = PresenceState.Available, int beat = 0, string room = "") => new PlayerPresence { Id = id, Name = id, State = s, Beat = beat, Room = room };
(HostInvites, PresenceBook) Room(int players, int max, params PlayerPresence[] who)
{
    var h = new HostInvites(); h.Room.Session = "S"; h.Room.Players = players; h.Room.Max = max;
    var p = new PresenceBook(); p.Sync(who, 0);
    return (h, p);
}

{ // 1. ultimo cupo: dos aceptan a la vez
    var (h, _) = Room(3, 4, P("a"), P("b"));
    h.Invite("a", 0); h.Invite("b", 0); h.Delivered(0);
    Check("sala llena: entra el primero", h.Respond("a", h.Of("a").Seq, true, 1) == Verdict.Welcome);
    Check("sala llena: el segundo recibe 'llena'", h.Respond("b", h.Of("b").Seq, true, 1) == Verdict.Full);
}
{ // 2. aceptar despues de que la sala arranco
    var (h, _) = Room(1, 4, P("a"));
    h.Invite("a", 0); h.Delivered(0); h.Close(2);
    Check("inicio de partida cancela lo pendiente", h.StateOf("a") == InviteState.Cancelled);
    Check("un ACEPTAR tardio se descarta", h.Respond("a", h.Of("a").Seq, true, 3) == Verdict.Closed);
    Check("sala cerrada no invita", !h.Invite("a", 40));
}
{ // 3. dos salas invitan: aceptar una cancela la otra
    var inbox = new Inbox();
    Incoming Offer(string host) => new Incoming { HostId = host, HostName = host, Session = host, Seq = 1, Players = 1, Max = 4 };
    inbox.Sync(new[] { Offer("h1"), Offer("h2"), Offer("h3"), Offer("h4") }, true, 0);
    Check("maximo 3 invitaciones a la vista", inbox.Visible.Count == 3);
    inbox.Accept("h1", 1);
    Check("aceptar una descarta las demas", inbox.Visible.Count == 1 && inbox.Visible[0].HostId == "h1");
    var (h2, p2) = Room(1, 4, P("yo"));
    h2.Invite("yo", 0); h2.Delivered(0);
    p2.Sync(new[] { P("yo", PresenceState.InRoom, 1, "h1") }, 1); h2.Tick(p2, 1);
    Check("la otra sala la ve cancelada y sin candidato", h2.StateOf("yo") == InviteState.Cancelled && p2.Candidates("host", 1).Count == 0);
}
{ // 4. pestana cerrada: sin latido
    var (h, p) = Room(1, 4, P("a"));
    h.Invite("a", 0); h.Delivered(0);
    p.Sync(new[] { P("a") }, 26); h.Tick(p, 26);
    Check("sin latido pasa a desconectado", p.StateOf("a", 26) == PresenceState.Offline && p.Candidates("x", 26).Count == 0);
    Check("y su invitacion se cancela", h.StateOf("a") == InviteState.Cancelled);
    p.Sync(new[] { P("a", beat: 1) }, 30);
    Check("si vuelve a latir reaparece una sola vez", p.Candidates("x", 30).Count == 1);
}
{ // 5. vencimiento y enfriamientos
    var (h, p) = Room(1, 8, P("a"), P("b"));
    h.Invite("a", 0); h.Invite("b", 0); h.Delivered(0);
    Check("no se duplica una pendiente", !h.Invite("a", 1));
    h.Respond("b", h.Of("b").Seq, false, 5);
    Check("rechazada: texto con segundos", InviteText.Of(h.Of("b"), 9) == "Rechazada (hace 4 s)");
    Check("rechazada: bloquea 30 s", !h.CanInvite("b", 34) && h.CanInvite("b", 35.1));
    p.Sync(new[] { P("a", beat: 1), P("b", beat: 1) }, 20); h.Tick(p, 20);
    Check("vence a los 20 s", h.StateOf("a") == InviteState.Expired);
    Check("vencida: bloquea 10 s", !h.CanInvite("a", 29) && h.CanInvite("a", 30.1));
}
{ // 6. invitar a todos
    var many = Enumerable.Range(0, 25).Select(i => P("p" + i)).ToArray();
    var (h, p) = Room(1, 8, many);
    Check("invitar a todos corta en 20", h.InviteAll(p.Candidates("host", 0), 0) == 20);
    Check("enfriamiento de 15 s", h.InviteAll(p.Candidates("host", 0), 14) == 0 && h.BulkWait(14) == 1);
    h.Delivered(1);
    Check("la segunda tanda ignora las pendientes", h.InviteAll(p.Candidates("host", 16), 16) == 5);
}
{ // 7. entra a mano estando rechazado o pendiente
    var (h, p) = Room(1, 4, P("a"));
    h.Invite("a", 0); h.Delivered(0); h.Respond("a", h.Of("a").Seq, false, 1);
    p.Sync(new[] { P("a", PresenceState.InRoom, 1, "S") }, 2); h.Tick(p, 2);
    Check("entrar a mano limpia la invitacion y pasa a adentro", h.Of("a") == null && p.Inside("S", 2).Count == 1 && p.Candidates("x", 2).Count == 0);
}
{ // 8. juega solo o no quiere invitaciones: no es candidato
    var quiet = P("q"); quiet.AllowInvites = false;
    var p = new PresenceBook(); p.Sync(new[] { P("s", PresenceState.InSolo), P("m", PresenceState.InMatch), quiet, P("ok") }, 0);
    Check("solo, en partida o sin invitaciones quedan fuera", p.Candidates("x", 0).Single().Id == "ok");
}
Console.WriteLine($"{total - failed}/{total} controles bien");
return failed == 0 ? 0 : 1;
