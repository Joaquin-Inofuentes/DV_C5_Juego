# Sala con invitaciones en vivo

## Qué se ve
- **En línea**: dos botones, *Crear sala* y *Unirse a sala*, y el interruptor *Recibir invitaciones*.
- **Quien crea la sala**: dos listas. *En la sala* y *Disponibles* (con *Invitar* por fila e *Invitar a todos*). *Siguiente* pasa a elegir modo y mapa.
- **Invitado**: aviso arriba a la derecha con quién invita, cupo, segundos que quedan, *Aceptar* y *Rechazar* (hasta 3 a la vez).
- Estados en la lista: Enviando…, Solicitud enviada, Pendiente (hace X s), Rechazada (hace X s), Sin respuesta (hace X s), Aceptada, Cancelada.

## Piezas
| Capa | Archivo |
|---|---|
| Reglas y máquinas de estado (C# puro) | `Assets/_Redes/Scripts/Social/SocialModel.cs` |
| Transporte (Unity Lobby por HTTPS) | `Services/UnityPresenceService.cs` |
| Controlador | `MVC/Controllers/SocialController.cs` |
| Vistas | `Views/Menu/Screens/RoomScreen.cs`, `Views/Menu/InviteToastView.cs` |

No hay servidor propio: cada jugador es un miembro de un lobby global de Unity y publica sus datos; todos lo consultan cada 2,2 s.

## Esquema de datos
- `PlayerPresence`: Id, Name, State (Available, InRoom, InMatch, InSolo, Offline), Room, AllowInvites, Beat.
- `RoomState`: Session, Players, Max, TakenColors, Open.
- `InviteRecord`: Target, Seq, State (Idle, Sending, Pending, Accepted, Rejected, Expired, Cancelled), Since, Verdict (Welcome, Full, Closed).

Datos publicados por jugador (texto, `-` = vacío): `n` nombre, `s` estado, `b` latido, `m` sala donde está, `a` acepta invitaciones, `h` `sala|jugadores|máximo|colores`, `i` `destino,seq,respuesta;…`, `y` `dueño,sala,seq,1|0;…`.

## Protocolo
No se mandan eventos: cada uno publica su propio estado y los demás lo leen.

| Evento pedido | Cómo se hace |
|---|---|
| CREATE_ROOM | el dueño publica `h` |
| SEND_INVITE / BULK_INVITE | el dueño agrega entradas en `i` |
| RESPOND_INVITE | el invitado agrega una entrada en `y`; el dueño contesta en `i` (1 bienvenido, 2 llena, 3 cerrada) |
| HEARTBEAT | `b` sube al menos cada 10 s; 25 s sin cambios = desconectado |

## Reglas
- Autoridad: quien crea la sala reparte el cupo, en el orden en que lee las respuestas.
- Vence a los 20 s. Reinvitar: 30 s tras un rechazo, 10 s tras un vencimiento. *Invitar a todos*: cada 15 s, máximo 20.
- "Hace X s" se cuenta con el reloj local: nunca se comparan relojes de dos equipos.
- Si la sala arranca o se cierra, lo pendiente se cancela. Si cae el dueño, la sala se cierra (no hay migración).
- F5: la identidad anónima de Unity se conserva en el navegador, así que no se duplica. Dos pestañas del mismo navegador cuentan como un solo jugador.

## Pruebas
`dotnet run --project Tools/tests/Social` (21 controles)

| Caso | Controles |
|---|---|
| Dos aceptan el último cupo | entra uno; el otro recibe "Sala llena" |
| Aceptar después de arrancar | se descarta |
| Invitan varias salas | aceptar una cancela las demás; máximo 3 a la vista |
| Pestaña cerrada | desconectado, invitación cancelada, sin duplicados al volver |
| Vencimiento y enfriamientos | 20 s, 30 s, 10 s |
| Invitar a todos | tope 20, 15 s, ignora pendientes |
| Entrar a mano | pasa a la sala |
| Juega solo o no quiere invitaciones | no aparece |

En navegador: `node Tools/nettest/local.js` incluye el escenario `invitacion` (necesita WebSockets para Photon).
`?sinfoton=1` simula la sala y sirve para probar solo las invitaciones; `?sininvitaciones=1` no recibe.
