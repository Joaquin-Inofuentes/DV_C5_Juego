# Cómo está organizado y qué tocar para cambiar cosas

## Capas (MVC)
| Carpeta | Papel |
|---|---|
| `Balance/` | Reglas puras, sin Unity: dificultad, rachas, puntaje |
| `Core/`, `MVC/Models/` | Datos y estado del menú y la partida |
| `Gameplay/`, `Photon/` | Controladores del juego; manda el anfitrión |
| `MVC/Controllers/` | Controladores de menú y flujo |
| `MVC/Views/` | Solo dibujan y suenan |

## Cambiar una vista sin tocar reglas
| Quiero cambiar | Dónde |
|---|---|
| Un sonido sintetizado (puñetazo, racha, "no") | un clip llamado `Punch`, `Spree` o `Fail` en `Resources/Skins/Sounds/` |
| Geometría o animación de destruibles y adornos | `Gameplay/Props/` (ver `MODS.md`) |
| Iconos de modo y de equipo | `_Tablet/Resources/ModeIcons/` |
| Dibujos de cómo se juega | `_Tablet/Resources/HowTo/` y `WebGLTemplates/Tablet/howto_*.png` |
| Efectos en el mapa | `MVC/Views/World/FxDirector.cs` |
| Tabla de puntajes | `MVC/Views/Hud/ScoreboardView.cs` |
| Números de dificultad, racha y puntaje | `Balance/` |

## Pools (se reutiliza, no se crea ni destruye)
Sonidos (`Sfx`), rayos (`Bolts`), partículas (`PooledParticleHelper`, `Fx`) y objetos de red (`PooledObjectProvider`).

## Lo que todavía no está limpio
`Gameplay/Modes/Zombies.cs`, `War*.cs` y `MatchNetworkController.cs` son clases muy grandes que mezclan reglas y
estado; dividirlas es el siguiente paso de SOLID. `FxDirector` concentra casi todos los efectos en una sola vista.
Los modelos 3D y las animaciones de soldados están hechos por código, no como recursos intercambiables.
