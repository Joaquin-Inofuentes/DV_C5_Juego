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
| Paleta de colores (trimsheet) | `Resources/Skins/PastelTrim` o `PastelColors` (abajo) |
| Geometría de soldados, enemigos y tropas | `Art/Models/` (abajo) |
| Animación de soldados y enemigos | `Art/SoldierAnimators.cs`, `Art/EnemyAnimators.cs` (abajo) |
| Geometría o animación de destruibles | `Gameplay/Props/` (ver `MODS.md`) |
| Iconos de modo y de equipo | `_Tablet/Resources/ModeIcons/` |
| Dibujos de cómo se juega | `_Tablet/Resources/HowTo/` y `WebGLTemplates/Tablet/howto_*.png` |
| Efectos en el mapa | `MVC/Views/World/FxDirector.cs` |
| Tabla de puntajes | `MVC/Views/Hud/ScoreboardView.cs` |
| Números de dificultad, racha y puntaje | `Balance/` |

## Cambiar la paleta (trimsheet)
Sin tocar código. Sirve cualquier carpeta `Resources` (por ejemplo `Assets/_Redes/Resources/Skins/`).

**Unas pocas muestras:** crear `Resources/Skins/PastelColors.txt`, una línea por muestra, `//` para comentar.
```
TeamRed=#FF8800
Coral=#C04CFF
```
Los nombres son las constantes de `Art/Pastel.cs` (`White`, `Cream`, ... `DeepSteel`, `TeamRed`, `TeamBlue`).

**La tira entera:** crear `Resources/Skins/PastelTrim.png`, grilla de 8 columnas x 6 filas (de fábrica 256x384).
La muestra 0 (`White`) va abajo a la izquierda y sigue hacia la derecha y hacia arriba, en el orden de las
constantes; las 6 casillas finales quedan libres. Dentro de cada casilla, abajo es sombra y arriba luz. `White` debe
quedar blanco. En el importador: Read/Write activado, sin Mip Maps, Compression None, Non Power of 2 = None.
Con la imagen puesta, la tabla de texto solo afecta a las miniaturas y a la ciudad, no a las mallas.

Cada color del código se asigna a una muestra comparándolo con los colores **de fábrica**: el reemplazo cambia cómo se
ve la muestra, no cuál usa cada pieza. No cambian con la paleta: imágenes ya horneadas (miniaturas de ciudad y modos,
fondo del menú, dibujos de ayuda), brillos (`MeshKit.Glow`), partículas, anillos y nombres (`TeamVisual`), interfaz y
el color fijo del piso de la ciudad en `_Tablet/Shaders/TabletLit.shader`.

## Cambiar la geometría
Una clase nueva y un registro; no se toca red ni reglas. Los pies van en el origen y se mira a +z. Los colores salen de
`MeshKit` y `Pastel`. No hay reemplazo por prefab: los modelos son código.

| Qué | Interfaz | Registro | De fábrica |
|---|---|---|---|
| Soldado | `ISoldierModel` | `SoldierModels.Use(m)` | `Art/Models/SoldierModel.cs` |
| Enemigo | `IEnemyModel` | `EnemyModels.Register(Enemies.Walker, m)` | `Art/Models/EnemyModels.cs` |
| Tropa o torre | `IUnitModel` | `UnitModels.Register(UnitType.Tank, m)` | `Art/Models/UnitModels.cs` |

Pasos para el soldado:
1. Crear una clase que implemente `ISoldierModel`.
2. En `Build`, antes de cada grupo de piezas poner `k.Bone = SoldierBones.X` (14 huesos). Cada pieza se escribe en el
   espacio de su hueso: brazos y piernas cuelgan hacia -y desde hombro, codo, cadera y rodilla, con los largos de
   `SoldierBones`; el arma apunta a +z. `team` es la muestra del uniforme y `variant` (0 a 7) da variedad.
3. Registrarla:
```csharp
[RuntimeInitializeOnLoadMethod]
static void Add() => SoldierModels.Use(new MiSoldado());
```

## Cambiar la animación
**Soldado:**
1. Crear un `MonoBehaviour` que implemente `ISoldierAnimator`. Lee la posición y el giro de su `transform`, arma sus
   propios huesos (la malla la puede pedir a `SoldierModels.Mesh(red, seat)`) y apaga el modelo importado.
2. El objeto visible debe llamarse `Soldier` (`TeamVisual` lo sacude durante la racha).
3. `[RuntimeInitializeOnLoadMethod] static void Add() => SoldierAnimators.Use(go => go.AddComponent<MiAnimacion>());`

`SoldierRig` es la de fábrica y sirve de ejemplo. Animación y sonido se disparan desde `PlayerAnimationView`; el
tornado y los agarres, desde `Weather.cs`. Ambos usan solo la interfaz.

**Enemigos:** implementar `IEnemyAnimator` (material, andar, latido del nido y caída) y registrar con
`EnemyAnimators.Use(new MiAnimacion())`. El balanceo de patas y brazos está en el sombreador
(`TabletVertexColor.shader`, `_Walk`): para quitarlo o cambiarlo, devolver otro material en `Paint`. Las tropas a pie
de MOBA y RTS usan ese mismo balanceo (`MeshKit.Walker`) y no pasan por `IEnemyAnimator`.

Todos los jugadores deben tener la misma compilación.

## Pools (se reutiliza, no se crea ni destruye)
Sonidos (`Sfx`), rayos (`Bolts`), partículas (`PooledParticleHelper`, `Fx`) y objetos de red (`PooledObjectProvider`).

## Lo que todavía no cumple MVC / SOLID
- `Zombies.cs`, `War*.cs` y `MatchNetworkController.cs` son clases muy grandes que mezclan reglas, estado y red.
- `Gameplay/Maps/` (`MapDirector`, `MapProps`, `Pickups`, `Weather`) construye y anima geometría junto con reglas; solo
  los destruibles tienen catálogo (`PropCatalog`). `FractureBuilder` y `DestructibleBombObstacle` también crean visuales.
- El cuerpo que dibuja la vista es el mismo objeto que lleva la caja de impacto (zombies, tropas, limusina). La caja la
  arma el juego (`Attach`), pero la vista mueve y escala ese transform: una animación nueva puede mover el blanco.
- `WarView.Shot` repite a ojo la elección de blanco de las torres (el destello puede no coincidir con el daño) y el
  anillo de alcance de la torre tiene su radio escrito en el modelo.
- `ModeView` decide cuándo no se ve a una `SOMBRA` (la distancia ya está en `Enemies`).
- Código de juego llama directo a la vista (`VFXManager`, `Fx`, `TeamVisual`, `SoldierFade`) en lugar de avisar
  con eventos; `PlayerAnimationView` además reporta la intensidad de la pelea a la música.
- Los catálogos son estáticos y los modos se eligen con `if` sobre `MatchSetup`: agregar un modo toca varios archivos.
- `FxDirector` concentra casi todos los efectos, y `ModeView` dibuja demasiadas cosas distintas.
- Banderas, limusina, refugio, puzzles y cuerpos de los efectos están modelados dentro de las vistas, sin catálogo.
- `TeamVisual` y `PlayerCrouch`/`SoldierFade` tocan materiales de cualquier animador de soldado: uno nuevo debe admitir
  `_Color`, `_BaseColor` y `_EmissionColor`.

## Final de partida y nombres
| Capa | Archivo |
|---|---|
| Modelo (puro) | `Balance/Ladder.cs`: puntos de la sesión, niveles, puestos y quién cuenta (bots solo si hay una persona) |
| Controlador | `MVC/Controllers/EndScreenController.cs` |
| Vista | `MVC/Views/Hud/ScoreboardView.cs` (cambiar animaciones o diseño acá) |
| Avance | `MatchNetworkController`: cuenta de 15 s o todos listos; el anfitrión elige el siguiente mapa |
| Nombres | `Core/PlayerName.cs` (lista de 60); el cuadro para escribir está en `WebGLTemplates/Tablet/index.html` |

## Avisos y efectos por el bus

La simulación no llama a la presentación para sonar ni para dibujar golpes: emite `SoundRequested`,
`ShakeRequested`, `BulletFired` y `SoldierFaded`, y `MVC/Controllers/FeedbackController.cs` los conecta con
las vistas. Las banderas salen como `FlagChanged` (las detecta `FlagWatcher`) y el corte de audio como
`AudioGateChanged`.

La cámara, la marca de impacto y los colores de equipo también salen por el bus (`CameraFollowRequested`,
`HitLanded`, `TeamShown`). `MapDirector` compone las vistas del mapa: es la raíz de composición.

## Puntos para mods

| Qué | Cómo |
|---|---|
| Iconos | PNG en `Resources/Icons/<Nombre>` (nombres del enum `Icon`) |
| Caras de los diálogos | PNG en `Resources/Portraits/<NOMBRE DEL PERSONAJE>` |
| Efectos propios | `GameBus.On<...>` a cualquiera de los eventos de `Core/Events/GameEvents.cs` |

