# Métricas y ranking (Unity Gaming Services)

**Cuenta:** organización `mmojoaco`, proyecto **Arena Duel** (`f01ee1cf-dc7b-4d02-9bb6-014a523a3266`), entornos `production` y `pruebas`.
Panel: https://cloud.unity.com → Arena Duel → Analytics.

## Dónde mirar
| Quiero saber | Dónde |
|---|---|
| Informes propios (14) | Analytics → SQL Data Explorer → desplegable "New Report" → elegir → Run → elegir columnas X e Y → Apply |
| Jugadores por día, retención, país, aparato | Analytics → Dashboards (los arma Unity solo) |
| Ver llegar los datos | Analytics → Event Browser |
| Ranking | Leaderboards (general y uno por modo) |

Elegir siempre el entorno `production`. Los datos nuevos tardan en aparecer.

## Qué se guarda
Los eventos y sus campos están en `Tools/ugs/events.json`; las consultas en `Tools/ugs/reports.json`.
`python3 Tools/ugs/setup.py` deja el proyecto igual (entornos, rankings, eventos, informes).

- Las métricas se envían siempre, sin preguntar (es un prototipo). Antes de publicarlo como producto conviene pedir permiso: en la Unión Europea y otros países la ley suele exigirlo.
- Geografía: país (lo pone Unity) y zona horaria. No se pide ubicación exacta.
- La salida se registra al dejar la pestaña; si el navegador se cierra de golpe puede perderse la última.
- Las partidas de prueba automáticas no envían nada; con `?nube=pruebas` van al entorno `pruebas`.

## Cómo está armado
| Capa | Archivo |
|---|---|
| Bus de sucesos | `Core/Events/GameBus.cs`, `GameEvents.cs` |
| Modelos | `Balance/CommandTally.cs` |
| Controladores (suscriptores) | `MatchWatcher`, `MetricsController`, `RankingController` |
| Servicios (se pueden cambiar) | `Services/` tras `IAnalyticsSink` e `IScoreService` |
