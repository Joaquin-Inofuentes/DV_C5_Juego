# Propuesta: cómo deben ser las 8 gráficas (y las curvas que dibujan)

Revisión de `Docs/graficas/*.png`, de `Balance/DifficultyModel.cs`, `Balance/StreakRules.cs`,
`Gameplay/Modes/DifficultyDirector.cs`, de quién consume esos valores (`Zombies.cs`, `BotBrain.cs`, `War*.cs`,
`NetworkPlayer.cs`, `Sfx.cs`, `UiSounds.cs`) y de `Sim.cs` / `plot.py`.

Este documento es una especificación para implementar tal cual, en una sola pasada. Todo número que aparece
aquí es un **valor de partida elegido por diseño**, no un número sacado de un estudio (ver sección 7).

---

## 0. Lo más importante que encontré

| # | Problema | Dónde | Gravedad |
|---|---|---|---|
| A | El ajuste se satura casi al instante: con el equipo al 95 % llega a ×1,26 en **13 s**; con el equipo al 25 % baja a ×0,74 en **3 s**. No es gradual. | `HardenPerSecond 0,02`, `EasePerSecond 0,08` | alta |
| B | Toda partida empieza con todos al 100 % de vida, y el modelo trata eso como "demasiado fácil" (`Comfort 0,6`). Resultado: a los 15 s de empezar los enemigos ya tienen +30 % de vida, +30 % de cantidad y **+30 % de daño**. | `DifficultyModel.Step` | alta |
| C | Los multiplicadores se apilan: tiempo × ajuste en vida, cantidad y daño a la vez. Extremo actual con equipo fuerte: vida ×2,47 y ritmo ×2,6 (hay 6,4 veces más vida enemiga que derribar) y el daño, que debía bajar, sube. | `EnemyHealth`, `EnemyCount`, `EnemyDamage` | alta |
| D | La gráfica 1 dice "Cantidad ×1,92" pero el juego no hace eso: el tamaño de la oleada usa la **raíz** (×1,39 como mucho) y el tope de zombis vivos (`Cap`) no cambia. Solo el ritmo de aparición usa el valor entero. | `Zombies.Count`, línea 87 | media |
| E | El "ritmo de la horda" (gráfica 4) va con el reloj de la partida, no con la oleada: el pico puede caer en una pausa y el respiro al empezar una oleada. Además el "pico" (1,2) es igual al final de la subida, o sea que no hay pico, y la media del ciclo es 0,88: el ritmo le resta un 12 % a la cantidad sin decirlo. | `DifficultyModel.Pace`, `Zombies` línea 138 | media |
| F | La racha no es temporal de verdad: `Spree` solo vuelve a 0 al morir. Tras 20 bajas, **una** baja cada 12 s devuelve el +24 % completo de golpe. | `NetworkPlayer.ScoreKill` | alta |
| G | La gráfica 6 dice "máximo +24 %", pero `Haste` suma además el combo (+30 %) y el frenesí (+25 %): el total real llega a **+79 %** de velocidad y cadencia. | `NetworkPlayer.Haste` | media |
| H | El bono de racha entra y sale de golpe (escalón de +6 % y caída de +24 % a 0 en un tick). No es gradual. | `StreakRules.Bonus` | media |
| I | El daño se redondea a entero: en la historia un errante pega 2, y con el multiplicador pasa de 2 a 1 de golpe al cruzar 0,75. La curva suave de la gráfica es en realidad un escalón del 50 %. | `Zombies.Blow` | media |
| J | En partidas de 3 minutos (solos, equipos) el progreso apenas avanza; en zombis (60 min) se satura a los 10. La misma constante no sirve a todos los modos. | `ProgressSeconds 240` | media |
| K | El primer `Tick` de la primera partida no reinicia el modelo (`_last` empieza en 0). | `DifficultyDirector.Tick` | baja |
| L | El oro de la guerra solo se ajusta para el bando rojo, escrito a mano. Si las personas juegan de rojo, el rival no se ajusta. | `War.cs` línea 276 | baja |
| M | Las gráficas 5 y 7 repiten la fórmula en Python y la 8 tiene los números escritos a mano: no salen del código del juego. `Sim.cs` y `plot.py` viven en una carpeta temporal, fuera del repositorio. | `plot.py` | media |
| N | La gráfica 8 muestra 12 clips; el juego usa 17 más 3 sintetizados (faltan la bomba, los 4 de daño recibido, y justamente el sonido de racha). | `plot.py` | media |
| O | Ninguna gráfica muestra la habilidad de los bots, que es lo único que se ajusta en 4 de los modos. | — | media |

Lo que está **bien** y se conserva: la idea de dos capas (tiempo + estado del equipo), aflojar más rápido que
apretar, no ajustar si hay personas en los dos bandos, la fórmula de volumen de entrada de `Sfx`, los niveles de
los clips (ninguno satura; lo comprobé de nuevo con ffmpeg), la paleta de colores y el estilo limpio de los ejes.

---

## 1. Cambios de código (el modelo sigue siendo C# puro, sin Unity)

Los números de línea son los del commit `b13f0c6`; otros cambios en curso ya los movieron unas líneas
(por ejemplo `Zombies.Count` pasó de la 87 a la 90). Buscar por el texto, no por el número.

### 1.1 `Assets/_Redes/Scripts/Balance/DifficultyModel.cs` — reemplazar el cuerpo de la clase

```csharp
public class DifficultyModel
{
    public const float DefaultHalf = 240f;                 // a este tiempo se lleva la mitad del camino
    public const float ComfortLow = 0.6f, ComfortHigh = 0.8f;   // entre 60 % y 80 % de vida no se toca nada
    public const float GainUp = 0.75f, GainDown = 0.6f;
    public const float Lowest = 0.7f, Highest = 1.15f;
    public const float EasePerSecond = 0.03f, HardenPerSecond = 0.005f;   // aflojar 6 veces mas rapido que apretar
    public const float DownPenalty = 0.05f, DownForget = 20f;
    public const float SmoothSeconds = 4f, GraceSeconds = 30f;
    public const float WaveSeconds = 40f, BuildSeconds = 24f, PeakSeconds = 4f;
    public const float PaceStart = 0.9f, PaceTop = 1.3f, PacePeak = 1.6f, PaceRest = 0.6f;
    public const float MinSpawnRate = 0.4f, MaxSpawnRate = 3f;

    private float _downs, _half = DefaultHalf;

    public float Adjust { get; private set; } = 1f;
    public float Time { get; private set; }
    /// <summary>Vida media del equipo suavizada (-1 = todavia sin muestras).</summary>
    public float TeamHealth { get; private set; } = -1f;

    public void Reset(float half = DefaultHalf) { Adjust = 1f; Time = 0f; _downs = 0f; TeamHealth = -1f; _half = Math.Max(1f, half); }

    public void Step(float delta, float elapsed, float teamHealth, int newDowns)
    {
        Time = elapsed;
        TeamHealth = TeamHealth < 0f ? teamHealth : TeamHealth + (teamHealth - TeamHealth) * (1f - (float)Math.Exp(-delta / SmoothSeconds));
        _downs = _downs * (float)Math.Exp(-delta / DownForget) + newDowns;
        float target = Target(TeamHealth, _downs);
        if (elapsed < GraceSeconds) target = Math.Min(target, 1f);   // al empezar no se aprieta
        Adjust = target > Adjust ? Math.Min(target, Adjust + HardenPerSecond * delta) : Math.Max(target, Adjust - EasePerSecond * delta);
    }

    public static float Target(float health, float downs) =>
        Clamp(1f + GainUp * Math.Max(0f, health - ComfortHigh) - GainDown * Math.Max(0f, ComfortLow - health) - DownPenalty * downs, Lowest, Highest);

    /// <summary>Arranca despacio, acelera a mitad de camino y nunca deja de subir (pero no pasa de 1).</summary>
    public static float Progress(float seconds, float half)
    {
        float x = Math.Max(0f, seconds) / half;
        return x * x / (1f + x * x);
    }

    /// <summary>Ritmo dentro de la oleada: sube, pico corto, respiro. La media del ciclo es exactamente 1.</summary>
    public static float Pace(float sinceWave)
    {
        float into = Math.Max(0f, sinceWave) % WaveSeconds;
        if (into < BuildSeconds) return PaceStart + (PaceTop - PaceStart) * into / BuildSeconds;
        if (into < BuildSeconds + PeakSeconds) return PacePeak;
        return PaceRest;
    }

    private float P => Progress(Time, _half);

    public float EnemyHealth => (1f + 0.6f * P) * (1f + 0.5f * (Adjust - 1f));
    public float EnemySpeed => 1f + 0.2f * P;                         // el ajuste no toca la velocidad
    public float EnemyDamage => (1f - 0.3f * P) * Math.Min(1f, Adjust);   // nunca pegan mas que al empezar
    public float EnemyCount => (1f + 0.8f * P) * Adjust;
    public float WaveSize => (float)Math.Sqrt(EnemyCount);
    public float SpawnRate(float sinceWave) => Clamp(EnemyCount * Pace(sinceWave), MinSpawnRate, MaxSpawnRate);
    public float BotSkill => Clamp((0.85f + 0.3f * P) * Adjust, 0.6f, 1.35f);

    private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
}
```

Qué cambia y por qué (resumen):

- **Progreso** `x²/(1+x²)` con `x = t/mitad` en vez de `1 − e^(−t/240)`. La curva vieja subía lo más rápido
  justo al empezar (22 % del camino en el primer minuto). La nueva deja el primer minuto casi intacto (6 %),
  llega a la mitad en `mitad` segundos y sigue subiendo siempre, cada vez más despacio.
- **`mitad` depende del modo** (lo pone el director, ver 1.2): `Clamp(duración del modo × 0,5; 90; 240)`.
  Partida de 3 min → 90 s; banderas → 150 s; limusina y versus → 120 s; guerra y zombis → 240 s.
- **Zona cómoda** 60–80 %: ahí el objetivo es exactamente 1. Empezar con todos al 100 % ya no cuenta como
  "demasiado fácil" de inmediato: hay 30 s de gracia en los que el ajuste no puede pasar de 1.
- **Sube poco, baja más**: límites 0,70 a 1,15 (antes 0,65 a 1,30).
- **Gradual**: de 1,00 a 1,15 tarda 30 s (antes 7,5 s); de 1,15 a 0,70 tarda 15 s (antes 5,6 s).
- **Vida del equipo suavizada** (4 s): un golpe suelto no mueve el ajuste.
- **Reparto del ajuste**: cantidad entero, vida la mitad, velocidad nada, y el daño solo hacia abajo.
- **Topes resultantes** (para cualquier tiempo y cualquier estado del equipo):
  vida 0,85–1,72 · velocidad 1,00–1,20 · daño 0,49–1,00 · ritmo medio 0,70–2,07 · oleada 0,84–1,44 · bots 0,60–1,35.

### 1.2 `Gameplay/Modes/DifficultyDirector.cs`

1. `private static float _next, _log; private static float _last = float.MaxValue;` (arregla K: el primer `Tick`
   reinicia).
2. En el reinicio: `Model.Reset(Mathf.Clamp(MatchSetup.Seconds * 0.5f, 90f, 240f));`
3. Quitar la propiedad `Pace`. Añadir:
   ```csharp
   public static float WaveSize => _neutral ? 1f : Model.WaveSize;
   public static float SpawnRate(float sinceWave) => _neutral ? 1f : Model.SpawnRate(sinceWave);
   ```
4. En la línea del registro `[DDA]`, añadir `suave={Model.TeamHealth:0.00}` después de `team=`.
5. Nada más cambia: sigue cada 0,5 s, solo en el anfitrión, sin datos nuevos por red.

### 1.3 `Gameplay/Modes/Zombies.cs`

1. Campo nuevo `private float _waveAt;`. En `NextWave()`: `_waveAt = _match.Elapsed - _safeTime;`.
   En `Begin()` (donde se asigna `_chapter`): `_waveAt = 0f;`.
2. Línea 87: `... * (0.55f + 0.2f * Size) * DifficultyDirector.WaveSize);` (mismo valor que antes, ahora con nombre).
3. Línea 138: reemplazar `/ Mathf.Max(0.4f, DifficultyDirector.EnemyCount * DifficultyDirector.Pace)` por
   `/ DifficultyDirector.SpawnRate(time - _waveAt)`.
4. `Blow` (arregla I), redondeo al azar para que la media siga la curva:
   ```csharp
   if (raw <= 0f) return 0;
   float hit = raw * DifficultyDirector.EnemyDamage;
   int whole = Mathf.FloorToInt(hit);
   return Mathf.Max(1, whole + (Random.value < hit - whole ? 1 : 0));
   ```
5. `Cap` no se toca: el número de zombis vivos a la vez sigue igual, así que la tablet no dibuja más que hoy.

### 1.4 `Gameplay/Modes/War.cs` (arregla L)

Línea 274–276: multiplicar también el oro azul:
`_match.GoldBlue += Mathf.RoundToInt((6 + 2 * Held(_match, PlayerTeam.Blue)) * DifficultyDirector.BotSkill(PlayerTeam.Blue));`
(`BotSkill` ya devuelve 1 para el bando de las personas, así que solo se ajusta el rival, sea cual sea).

### 1.5 `Balance/StreakRules.cs` — reemplazar la clase `StreakRules` (`ScoreRules` no se toca)

```csharp
public static class StreakRules
{
    public const int Every = 5, MaxTier = 4;
    public const float Seconds = 12f;                 // cada baja renueva el tiempo
    public const float SpeedPerTier = 0.06f;
    public const float RiseSeconds = 1.5f;            // el nivel nuevo entra de a poco
    public const float FadeSeconds = 4f;              // en los ultimos 4 s el bono se va apagando
    public const int ComboCap = 30;
    public const float ComboPerKill = 0.01f, FrenzyHaste = 0.25f, MaxHaste = 1.6f;

    public static int Tier(int spree) => Math.Min(MaxTier, Math.Max(0, spree) / Every);
    public static float Bonus(int spree) => Tier(spree) * SpeedPerTier;

    /// <summary>Racha despues de una baja: si se dejo pasar el tiempo, se empieza de nuevo.</summary>
    public static int AfterKill(int spree, bool expired) => (expired ? 0 : spree) + 1;

    /// <param name="remaining">Segundos que le quedan al reloj de la racha.</param>
    public static float Bonus(int spree, float remaining)
    {
        if (remaining <= 0f) return 0f;
        int tier = Tier(spree), before = Tier(spree - 1);
        float rise = Math.Min(1f, (Seconds - remaining) / RiseSeconds);
        float fade = Math.Min(1f, remaining / FadeSeconds);
        return (before + (tier - before) * rise) * SpeedPerTier * fade;
    }

    /// <summary>Velocidad y cadencia totales: combo + frenesi + racha, con tope.</summary>
    public static float Haste(int combo, bool frenzy, float spreeBonus) =>
        Math.Min(MaxHaste, 1f + Math.Min(combo, ComboCap) * ComboPerKill + (frenzy ? FrenzyHaste : 0f) + spreeBonus);
}
```

### 1.6 `Gameplay/Player/NetworkPlayer.cs`

```csharp
public const int FrenzyAt = Balance.StreakRules.ComboCap;
public float SpreeBonus => Runner == null ? 0f : Balance.StreakRules.Bonus(Spree, SpreeTimer.RemainingTime(Runner) ?? 0f);
public float Haste => Balance.StreakRules.Haste(Streak, InFrenzy, SpreeBonus);
```
En `ScoreKill()`: reemplazar `Spree++;` por
`Spree = Balance.StreakRules.AfterKill(Spree, SpreeTimer.ExpiredOrNotRunning(Runner));` (antes de volver a armar
`SpreeTimer`). `SpreeTier`, `Power`, el texto de `FxDirector` y el sonido no cambian. No hay propiedades de red
nuevas: el bono sale de `Spree` y `SpreeTimer`, que ya viajan.

Comportamiento conocido y aceptado: una baja durante los últimos 4 s devuelve el bono entero de golpe (es
"salvar la racha"). Lo gradual es la entrada de cada nivel y la salida.

### 1.7 Sonido: `Balance/AudioRules.cs` (nuevo) y `Balance/SoundShapes.cs` (nuevo)

```csharp
public static class AudioRules
{
    public const float SameClipGap = 0.09f;      // el mismo sonido ajeno, como mucho uno cada 90 ms
    public const float QuietestVary = 0.84f;     // hasta -1,5 dB de variacion de volumen
    public const float Crowd = 0.25f;
    /// <summary>Volumen con el que entra un sonido ajeno si ya hay otros sonando.</summary>
    public static float EntryGain(int playing) => 1f / (float)Math.Sqrt(1f + Crowd * Math.Max(0, playing));
}
```
`Sfx.cs` usa esas tres constantes y `EntryGain(playing)` en lugar de los números sueltos. **La fórmula no cambia.**

`SoundShapes.cs`: mover ahí la matemática de `MakeFail`, `MakePunch` y `MakeSpree` como
`public static float[] Fail(int rate)`, `Punch(int rate)`, `Spree(int rate)` (usar `Math` y un
`new Random(7)` para el ruido del puñetazo, así el resultado es siempre el mismo). `UiSounds.Make` queda como una
función que recibe el `float[]` y crea el `AudioClip`. Mismos números, mismas notas: no debe sonar distinto.

### 1.8 Herramientas dentro del repositorio: `Tools/graficas/`

| Archivo | Qué hace |
|---|---|
| `Sim.cs` + `Sim.csproj` | Consola net8 que compila `../../Assets/_Redes/Scripts/Balance/*.cs` (`<Compile Include>`; `EnableDefaultCompileItems=false`) y escribe los CSV y los 3 WAV sintetizados (16 bits, mono, 22050 Hz). Con `--check` ejecuta las comprobaciones `V…` de este documento, imprime `OK`/`FALLA` por cada una y sale con código 1 si alguna falla. |
| `medir_audio.py` | Busca los clips **usados** (extensiones wav/mp3/ogg bajo `Assets/_Redes` cuyo `guid` del `.meta` aparece en algún `.prefab`, `.unity` o `.asset`, o que están dentro de una carpeta `Resources`), más los 3 WAV sintetizados. Decodifica con `ffmpeg -ac 1 -ar 22050 -f f32le` y escribe `audio.csv` con: archivo, grupo, duración, pico (dBFS), tramo más fuerte (RMS de la ventana de 50 ms más fuerte, dBFS) y porcentaje de energía entre 2,5 y 5,5 kHz (FFT de todo el clip). |
| `plot.py` | Dibuja las 8 gráficas leyendo **solo** CSV. Ninguna fórmula ni número del juego escrito en Python. |
| `graficas.sh` | `Sim --check` → `medir_audio.py` → `plot.py Docs/graficas`. Los CSV van a una carpeta temporal, no se guardan en el repositorio. Añadir `Tools/graficas/bin` y `obj` a `.gitignore`. |

Las comprobaciones `V…` comparan con una tolerancia de ±0,001 cuando no se indica otra (el modelo usa `float`).

`Sim.cs` escribe la fila de `t = 0` **antes** del primer `Step` (hoy las líneas de la gráfica 2 no empiezan en 1,00
por eso). Paso de simulación 0,5 s, igual que el director: el primer `Step` es el de t = 0,5.

Escenarios (todos con `Reset(240)` salvo que se diga):

| CSV | Entrada |
|---|---|
| `medio`, `fuerte`, `debil` | vida fija 0,70 / 1,00 / 0,10, sin caídos, 0–900 s |
| `bots_medio`, `bots_fuerte`, `bots_debil` | lo mismo con `Reset(90)`, 0–180 s |
| `escalon` | vida 0,70 hasta 40 s; 1,00 de 40 a 140 s; 0,10 de 140 a 200 s; sin caídos |
| `partido` | 0–600 s. `t < 150`: `0,95 − 0,10 × ((t mod 20)/20)`; `150 ≤ t < 210`: `max(0,15; 0,90 − (t−150) × 0,0125)`; `210 ≤ t < 250`: 0,15; después `min(0,90; 0,15 + (t−250) × 0,006)`. Un caído en t = 190, 205 y 225 |
| `ritmo` | `Pace(s)` para s de 0 a 80, paso 0,1 |
| `objetivo` | `Target(h, d)` para h de 0 a 1 paso 0,01 y d = 0, 1, 2 |
| `racha` | `Bonus(spree)` para 0–25 |
| `racha_tiempo` | 0–80 s, paso 0,1: bajas cada 2 s desde t = 0 hasta t = 38 (20 bajas), nada hasta t = 56, y 5 bajas más cada 2 s (56–64). Usa `AfterKill` y `Bonus(spree, restante)` |
| `voces` | para n de 0 a 11: `EntryGain(n)` en dB, nivel de la suma de n+1 sonidos que entraron en orden `10·log10(Σ EntryGain(k)²)`, y la suma sin atenuar `10·log10(n+1)` |

---

## 2. Estilo común de las 8 imágenes

- Mismo tamaño de letra y misma paleta de hoy, pero **cada cosa tiene siempre el mismo color** en todas las
  gráficas: vida enemiga `#257de0`, velocidad `#f47230`, daño `#00b894`, cantidad/ritmo `#f2a600`,
  bots `#ee7fac`, ajuste `#008a17`, vida del equipo `#6a4ce2`. Líneas de referencia y límites en gris `#999999`
  punteado. (Hoy en la gráfica 3 el azul es "vida del equipo" arriba y "vida enemiga" abajo.)
  Paleta comprobada con el validador de contraste y daltonismo: pasa; tres colores tienen poco contraste sobre
  blanco, por eso **toda línea lleva su nombre escrito al lado** y no depende solo del color.
- Etiqueta directa al final de cada línea (nombre + valor) y **sin leyenda** cuando esas etiquetas alcanzan.
  El texto de las etiquetas va en negro, nunca del color de la línea.
- Decimales con **coma** en ejes y etiquetas (`×1,52`, no `×1.52`).
- Un solo eje vertical por panel. Nada de dos escalas.
- El título dice la conclusión, no el nombre de la variable.
- Pie de cada imagen, abajo a la izquierda, gris, 9 pt, con una de estas frases exactas:
  - `Modelo: sale de Balance/… con una entrada fija. No es una partida medida.` (1, 4, 5, 6 izquierda)
  - `SIMULADO: la vida del equipo y las bajas son inventadas para el ejemplo.` (2, 3, 6 derecha)
  - `Cálculo a partir de Balance/AudioRules.cs. Supone sonidos que no se suman en fase.` (7)
  - `Medido con ffmpeg sobre los archivos que usa el juego.` (8)
- Mismos nombres de archivo de hoy (`1_progreso.png` … `8_audio.png`), 150 ppp, fondo blanco.

---

## 3. Gráfica por gráfica

### 1 · `1_progreso.png` — Enemigos según el tiempo

**(a) Qué está mal.** Curva: sube más rápido en el primer minuto que en cualquier otro (problema J y forma);
vida ×1,9 y cantidad ×2 a la vez es mucho antes de sumar el ajuste (C). Imagen: muestra solo el caso "equipo al
60 %", que casi nunca ocurre porque el ajuste se mueve; "Cantidad ×1,92" no es lo que hace el juego (D); no
aparecen los bots (O); leyenda y etiquetas finales repiten lo mismo.

**(b) Cómo debe comportarse.** Fórmulas de 1.1. Con equipo en zona cómoda y `mitad = 240`:

| minuto | progreso | vida | velocidad | daño | ritmo de aparición | tamaño de oleada |
|---|---|---|---|---|---|---|
| 1 | 0,06 | ×1,04 | ×1,01 | ×0,98 | ×1,05 | ×1,02 |
| 4 | 0,50 | ×1,30 | ×1,10 | ×0,85 | ×1,40 | ×1,18 |
| 10 | 0,86 | ×1,52 | ×1,17 | ×0,74 | ×1,69 | ×1,30 |
| 15 | 0,93 | ×1,56 | ×1,19 | ×0,72 | ×1,75 | ×1,32 |

**(c) Cómo se dibuja.** Seis paneles pequeños (2 filas × 3), todos con el mismo eje vertical de 0,4 a 2,2 y una
línea gris en 1,0: *Vida*, *Velocidad*, *Daño por golpe*, *Enemigos por oleada*, *Ritmo de aparición (media)*,
*Puntería y reflejos de los bots*. En cada uno: línea gruesa = equipo en zona cómoda (`medio`); **banda
sombreada** del mismo color al 20 % entre `debil` y `fuerte`; valor final escrito a la derecha (`×1,52`) y los
extremos de la banda en gris pequeño. Los cinco primeros: eje de 0 a 15 min. El de bots usa `bots_*` y eje de
0 a 3 min, con el subtítulo "partida de 3 minutos". En *Velocidad* la banda no existe (el ajuste no la toca):
escribir "igual para todos". Título: `1. Con el tiempo: más vida, más rápidos, más enemigos y pegan menos`.
Subtítulo gris: `Línea: equipo entre 60 y 80 % de vida. Banda: de un equipo muy golpeado a uno intacto.`

**(d) Comprobaciones.**
- V1.1 `Progress(60, 240) ≤ 0,07`; `Progress(240, 240) = 0,5 ± 0,001`; `Progress` es creciente y `< 1` hasta 3600 s.
- V1.2 En `medio` a t = 600: vida 1,52 ± 0,01; velocidad 1,17 ± 0,01; daño 0,74 ± 0,01; `EnemyCount` 1,69 ± 0,01.
- V1.3 En `medio`, `fuerte` y `debil`, para todo t: daño ≤ 1,000; vida ≤ 1,72; `EnemyCount` ≤ 2,07; velocidad ≤ 1,20.
- V1.4 En `medio`: vida, velocidad y cantidad nunca bajan de un paso al siguiente; el daño nunca sube.
- V1.5 En `fuerte` a t = 15: vida, daño y `EnemyCount` entre 0,99 y 1,02 (hoy: 1,26 / 1,26 / 1,27).
- V1.6 En `bots_medio`: 0,85 ± 0,005 en t = 0 y 1,09 ± 0,01 en t = 180. En los tres `bots_*`: siempre entre 0,60 y 1,35.
- Imagen: seis paneles, misma escala vertical, ninguna etiqueta encima de otra, decimales con coma, pie presente.

### 2 · `2_ajuste.png` — Qué tan rápido reacciona el ajuste

**(a) Qué está mal.** Curva: problemas A y B. Imagen: el eje va hasta 2 minutos y todo ocurre en los primeros
13 segundos, el resto son tres líneas planas; el eje en minutos con decimales (0,25; 0,50) no se lee; las líneas
no empiezan en 1,00 por un defecto del simulador; no dice que la entrada es inventada.

**(b) Cómo debe comportarse.** Sin movimiento en los primeros 30 s hacia arriba. Subir de 1,00 a 1,15 lleva
unos 30 s; bajar de 1,15 a 0,70 unos 15 s. Velocidad máxima de cambio: 0,005 por segundo hacia arriba y 0,03
hacia abajo.

**(c) Cómo se dibuja.** Dos paneles con el mismo eje de tiempo **en segundos**, 0 a 200, datos de `escalon`.
Arriba (bajo): vida del equipo en %, línea escalonada violeta, con la zona 60–80 % sombreada en gris claro y la
palabra "zona cómoda". Abajo: el ajuste en verde, eje de 0,6 a 1,25, línea gris en 1,0, límites punteados en
0,70 y 1,15 con su número, franja gris de 0 a 30 s con el texto "30 s de gracia". Dos anotaciones con flecha
corta: `sube en ~30 s` sobre la rampa y `baja en ~15 s` sobre la caída. Título:
`2. El ajuste aprieta despacio y afloja rápido (simulado)`.

**(d) Comprobaciones.**
- V2.1 En `escalon`: ajuste = 1,000 ± 0,001 para todo t ≤ 40.
- V2.2 Primer t con ajuste ≥ 1,149: entre 68 y 76 s (28 a 36 s después del escalón).
- V2.3 Primer t ≥ 140 con ajuste ≤ 0,72: entre 150 y 158 s.
- V2.4 En todos los escenarios: el ajuste nunca sube más de 0,0026 ni baja más de 0,0151 entre dos pasos de 0,5 s, y siempre está entre 0,70 y 1,15.
- V2.5 En `fuerte` (equipo al 100 % desde el segundo 0): ajuste ≤ 1,005 en t = 30 y ≥ 1,149 en t = 62.
- Imagen: eje en segundos enteros; la rampa de subida ocupa a simple vista unas dos veces el ancho de la de bajada.

### 3 · `3_partida.png` — Una partida de ejemplo

**(a) Qué está mal.** Curva: el ajuste salta a 1,22 en 11 s y se queda ahí (A, B); al empezar el daño sube a
×1,2 cuando debía bajar; al final hay ×2,3 de cantidad y ×2,2 de vida (C). Imagen: los colores cambian de
significado entre paneles; falta la velocidad; no se ve cuándo cae cada jugador; la vida del equipo es una línea
perfecta que no parece una partida; el rótulo del eje del primer panel no cabe.

**(b) Cómo debe comportarse.** Con el escenario `partido`: durante los primeros 2,5 min el ajuste sube suave
hasta ~1,09 y oscila apenas; cuando el equipo se hunde baja a 0,70 en menos de 20 s y se queda ahí mientras
sigan mal; al recuperarse vuelve a 1,00 poco a poco (unos 80 s) y solo pasa de 1 cuando el equipo supera el 80 %.

**(c) Cómo se dibuja.** Tres paneles con el mismo eje (0 a 10 min):
1. *Vida del equipo (%)*: dato crudo en gris fino y suavizado (`TeamHealth`) en violeta; zona 60–80 % sombreada;
   un triángulo hacia abajo en cada caído (t = 190, 205, 225 s) con la palabra "caído" una sola vez.
2. *Ajuste*: verde, eje 0,6 a 1,25, línea en 1,0, límites punteados 0,70 y 1,15.
3. *Enemigos (multiplicador final)*: cuatro líneas con sus colores fijos y etiqueta al final: Vida, Velocidad,
   Daño, Ritmo de aparición. Línea gris en 1,0. Eje 0,4 a 2,0.

Título: `3. Partida simulada: cuando el equipo cae, el juego afloja en segundos y vuelve a apretar de a poco`.
Rótulos de eje cortos ("vida %", "ajuste", "multiplicador").

**(d) Comprobaciones.**
- V3.1 En `partido`: ajuste ≤ 1,01 en t = 30 y ≤ 1,10 para todo t < 150.
- V3.2 Ajuste ≤ 0,72 para todo t entre 215 y 250.
- V3.3 Primer t > 250 con ajuste ≥ 0,999: entre 320 y 345 s.
- V3.4 Daño ≤ 1,000 siempre; daño ≤ 0,62 entre t = 215 y 250.
- V3.5 En t = 600: vida 1,57 ± 0,02; `EnemyCount` 1,82 ± 0,02; daño 0,74 ± 0,02.
- Imagen: cada color significa lo mismo en los tres paneles; los tres triángulos se ven; ningún rótulo cortado.

### 4 · `4_ritmo.png` — Ritmo dentro de la oleada

**(a) Qué está mal.** Curva: problema E completo (va con el reloj y no con la oleada; el pico no es pico; media
0,88). Además el ciclo de 90 s no encaja con el juego: una oleada temprana termina de aparecer en 10–30 s, así
que casi nunca se llegaba al pico ni al respiro. Imagen: "acumular ~51 s" y "pico ~5 s" están encimados, "respiro
~33 s" pisa la línea, y al final asoma medio ciclo cortado.

**(b) Cómo debe comportarse.** Ciclo de **40 s que empieza con cada oleada**: 24 s subiendo de 0,9 a 1,3; 4 s de
pico a 1,6; 12 s de respiro a 0,6. Media del ciclo = 1,00 exacto (así el ritmo reparte los enemigos en el tiempo
sin cambiar cuántos son, y la gráfica 1 sigue diciendo la verdad). El ritmo final que usa el juego es
`cantidad × ritmo`, limitado entre 0,4 y 3,0. La forma acumular–pico–respiro es la de Left 4 Dead; **las
duraciones no**: allí el respiro dura 30–45 s; aquí 12 s porque las oleadas del juego ya traen su pausa propia
(4 s entre oleadas y refugio cada 3) y `Zombies.Direct` ya frena las apariciones cuando el equipo sufre.

**(c) Cómo se dibuja.** Un panel, datos de `ritmo`, eje horizontal "segundos desde que empieza la oleada" de 0 a
80 (dos ciclos justos), eje vertical de 0 a 2. Línea amarilla. Línea gris punteada en 1,0 con el texto `media del
ciclo = 1,00`. Las tres fases del **primer** ciclo con fondo gris muy claro alternado y su nombre arriba, fuera
de la línea, centrado en cada franja: `sube · 24 s`, `pico · 4 s`, `respiro · 12 s`. Valores escritos junto a la
línea: `×0,9`, `×1,3`, `×1,6`, `×0,6`. Título: `4. Dentro de cada oleada: sube, pico corto y respiro`.

**(d) Comprobaciones.**
- V4.1 Media de `Pace` sobre 0–40 s (paso 0,01) = 1,000 ± 0,002.
- V4.2 `Pace(0) = 0,9`; `Pace(23,99) ≥ 1,29`; `Pace(26) = 1,6`; `Pace(30) = 0,6`; `Pace(40) = Pace(0)`.
- V4.3 Con cualquier ajuste entre 0,70 y 1,15 y cualquier t: `SpawnRate` entre 0,4 y 3,0.
- Imagen: ningún texto toca la línea ni otro texto; se ven exactamente dos ciclos completos.

### 5 · `5_objetivo.png` — Hacia dónde apunta el ajuste

**(a) Qué está mal.** Curva: sin zona neutra, con el 100 % de vida (lo normal al empezar) pide +30 % (B). Imagen:
la fórmula está copiada en Python (M); "2 caídos" no aclara que se olvidan con el tiempo; el eje vertical empieza
en 0,62 sin marcar el 1.

**(b) Cómo debe comportarse.** `Target` de 1.1: 1,00 entre 60 y 80 %; sube 0,075 por cada 10 puntos por encima de
80 (1,15 al 100 %); baja 0,06 por cada 10 puntos por debajo de 60 (0,70 al 10 %); cada caído reciente resta 0,05
y se olvida con una vida media de unos 14 s (`DownForget 20`). Límites 0,70 y 1,15.

**(c) Cómo se dibuja.** Un panel, datos de `objetivo`. Eje horizontal "vida media del equipo, suavizada (%)"
0–100; vertical 0,65–1,20. Franja gris clara de 60 a 80 con el texto `zona cómoda: no se toca nada`. Tres líneas
verdes del mismo tono en grosores distintos **y** estilos distintos (continua, guiones, puntos) con etiqueta al
final: `sin caídos`, `1 caído reciente`, `2 caídos recientes`. Línea gris en 1,0; límites punteados con `0,70` y
`1,15`. Título: `5. Sube un poco si el equipo está entero y baja más si está golpeado`.

**(d) Comprobaciones.**
- V5.1 `Target(h, 0) = 1` para todo h entre 0,60 y 0,80.
- V5.2 `Target(1, 0) = 1,15`; `Target(0,1; 0) = 0,70`; `Target(0, 0) = 0,70`; `Target(1, 2) = 1,05`.
- V5.3 `Target` no decrece al subir h, y no crece al subir los caídos.
- Imagen: la franja 60–80 es plana en la línea "sin caídos"; las tres etiquetas finales no se pisan.

### 6 · `6_racha.png` — Premio por racha

**(a) Qué está mal.** Curva: problemas F, G y H. Imagen: correcta para lo que dibuja, pero solo muestra los
escalones; lo "temporal" está en el título y no se ve; no menciona que hay otros bonos que se suman.

**(b) Cómo debe comportarse.** Cada 5 bajas seguidas (sin morir y sin dejar pasar 12 s entre una y otra) sube un
nivel: +6 % de velocidad y cadencia por nivel, máximo +24 %. Cada nivel entra en 1,5 s. Si pasan 8 s sin bajas
el bono empieza a apagarse y a los 12 s es 0; la siguiente baja empieza una racha nueva desde 1. Sumando combo y
frenesí, el total nunca pasa de +60 %.

**(c) Cómo se dibuja.** Dos paneles lado a lado con el mismo eje vertical "velocidad y cadencia extra (%)", 0–28.
- Izquierda, *Cuánto*: escalones de `racha` contra "bajas seguidas" 0–25, con `+6 %`, `+12 %`, `+18 %`, `+24 %`.
- Derecha, *Cuánto dura (simulado)*: `racha_tiempo` contra segundos 0–80. Una marca vertical corta en la base por
  cada baja. Anotaciones: `cada nivel entra en 1,5 s`, `8 s sin bajas: empieza a apagarse`, `12 s: se pierde`,
  `la racha empieza de nuevo`.

Título: `6. Cada 5 bajas seguidas: un poco más rápido, por un rato`. Subtítulo gris:
`Se suma al combo (+30 %) y al frenesí (+25 %); entre todos nunca pasan de +60 %.`

**(d) Comprobaciones.**
- V6.1 `Bonus(s)` para s = 4, 5, 10, 15, 20, 25 = 0; 0,06; 0,12; 0,18; 0,24; 0,24.
- V6.2 `Bonus(5, 12) = 0`; `Bonus(5, 11,25) = 0,03 ± 0,001`; `Bonus(5, 10,5) = 0,06`; `Bonus(6, 12) = 0,06`.
- V6.3 `Bonus(20, 4) = 0,24`; `Bonus(20, 2) = 0,12 ± 0,001`; `Bonus(20, 0) = 0`.
- V6.4 `AfterKill(20, true) = 1`; `AfterKill(20, false) = 21`.
- V6.5 En `racha_tiempo`: máximo 0,24; valor 0 entre t = 50 y t = 64; mayor que 0 y ≤ 0,06 entre t = 64,5 y t = 75,5.
  Mientras no hay una baja en ese paso, el bono no cambia más de 0,0061 entre dos muestras de 0,1 s.
- V6.6 `Haste(30, true, 0,24) = 1,6`; `Haste(0, false, 0) = 1`; `Haste(10, false, 0,06) = 1,16 ± 0,001`.
- Imagen: en el panel derecho se ve una rampa de bajada (no un corte vertical) entre los segundos 46 y 50.

### 7 · `7_voces.png` — Muchos sonidos a la vez

**(a) Qué está mal.** Curva: nada; la fórmula está bien y se conserva. Imagen: muestra solo con cuánto volumen
entra el sonido nuevo, que no es lo que importa al oído; lo que importa es **cuánto suena todo junto**, y eso no
está. El eje en % engaña (52 % parece la mitad y son −5,7 dB, una bajada moderada). La fórmula está copiada en
Python (M). El primer y el último punto quedan cortados por el borde. No dice que los sonidos propios no se
atenúan ni que el mismo sonido ajeno se deja pasar como mucho una vez cada 90 ms.

**(b) Cómo debe comportarse.** Igual que hoy: `1/√(1 + 0,25 × n)`. Con 12 sonidos entrados uno tras otro, el
último entra a −5,7 dB y el conjunto suena +7,7 dB sobre un sonido solo (sin la atenuación serían +10,8 dB).
El efecto más fuerte del juego mide −15,8 dBFS en su tramo más fuerte, así que el conjunto queda cerca de
−8 dBFS: lejos de saturar.

**(c) Cómo se dibuja.** Un panel, datos de `voces`, eje horizontal "sonidos que ya están sonando" 0–11 con margen
a ambos lados para que no se corten los puntos, eje vertical en dB de −8 a +12 con línea gris en 0 rotulada `un
sonido solo`. Tres líneas con puntos y etiqueta al final:
`cada sonido nuevo entra a` (azul, termina en `−5,7 dB`), `todo junto suena a` (naranja, `+7,7 dB`), y gris
punteada `todo junto si no se bajara nada` (`+10,8 dB`). Título:
`7. Cuantos más sonidos, más bajo entra el siguiente: el conjunto sube poco`. Subtítulo gris:
`Los sonidos propios no se bajan. El mismo sonido de otro jugador pasa como mucho una vez cada 90 ms.`

**(d) Comprobaciones.**
- V7.1 `EntryGain(0) = 1`; `EntryGain(11)` en dB = −5,74 ± 0,02; `EntryGain` nunca crece con n.
- V7.2 Suma de 12 sonidos: +7,74 ± 0,05 dB; sin atenuar: +10,79 ± 0,02 dB.
- V7.3 (con `audio.csv`) tramo más fuerte del efecto más fuerte + suma de 12 ≤ −3 dBFS.
- Imagen: los 12 puntos de cada línea se ven enteros; eje en dB; las tres etiquetas finales no se pisan.

### 8 · `8_audio.png` — Niveles de los sonidos del juego

**(a) Qué está mal.** No hay curva de juego aquí; los clips están bien de nivel. Imagen: los números están
escritos a mano en `plot.py`, así que si cambia un clip la gráfica miente (M); faltan 5 clips usados y los 3
sintetizados (N); el "volumen medio" de todo el archivo no sirve para comparar un clic de 0,05 s con una música
de 3 minutos; el título promete "ninguno satura" pero solo sobre una lista incompleta; nada en la gráfica habla
de si los sonidos son **agradables**, que era el pedido.

**(b) Cómo debe ser.** Medido en el momento por `medir_audio.py` sobre todos los clips usados (hoy 17 archivos
+ 3 sintetizados = 20 filas). Tres medidas por sonido: pico, tramo más fuerte (50 ms) y porcentaje de energía
entre 2,5 y 5,5 kHz. Valores medidos hoy, para comparar al regenerar: pico más alto −6,8 dBFS (Música calma);
efectos repetidos (3 disparos, golpe, 4 de daño) con el tramo más fuerte entre −15,8 y −20,8 dBFS;
energía en 2,5–5,5 kHz entre 0 % y 10,1 % (el más alto es `TakeDamage3`).

**(c) Cómo se dibuja.** Dos paneles lado a lado que comparten las filas. Filas agrupadas con un rótulo de grupo
(`Música`, `Disparos y golpes`, `Avisos`, `Hechos por código`) y, dentro de cada grupo, ordenadas de más fuerte a
más suave. Nombres en español (tabla de nombres en `plot.py`; si un archivo no está en la tabla se usa su nombre).
- Izquierda, *Qué tan fuerte*: por fila, un punto azul (tramo más fuerte) y un punto naranja (pico) unidos por una
  línea gris fina. Eje en dBFS de −32 a 0. Línea punteada en −1 con `saturación`. Leyenda de dos entradas arriba.
- Derecha, *Qué tan áspero*: barra horizontal fina por fila con el % de energía entre 2,5 y 5,5 kHz, valor escrito
  al final. Eje 0–30 %. Línea punteada en 15 % con `revisar si pasa (criterio propio)`. Las barras que pasen de
  15 % van con borde oscuro y la palabra `revisar`.

Título: `8. Ningún sonido satura y los que más se repiten suenan parecido de fuertes`. Si al regenerar alguna
comprobación de abajo falla, el título se cambia para decirlo (por ejemplo `8. Un sonido pasa del límite: …`);
**no** se deja un título que los datos desmienten.

**(d) Comprobaciones.**
- V8.1 `audio.csv` tiene una fila por cada clip usado (hoy 20) y ninguna de clips sin usar.
- V8.2 Pico de todos ≤ −1,0 dBFS.
- V8.3 Diferencia entre el más fuerte y el más suave del grupo *disparos, golpe y daño recibido* (tramo más
  fuerte) ≤ 6 dB (hoy 5,0).
- V8.4 Energía en 2,5–5,5 kHz ≤ 15 % en todos. Si uno sintetizado lo supera, no se toca la gráfica: se anota en
  `DIFICULTAD.md` como pendiente.
- Imagen: 20 filas, grupos rotulados, ningún nombre cortado.

---

## 4. Orden de trabajo sugerido

1. `Balance/`: `DifficultyModel`, `StreakRules`, `AudioRules`, `SoundShapes`.
2. Consumidores: `DifficultyDirector`, `Zombies` (4 puntos), `War` (1 línea), `NetworkPlayer` (3 líneas), `Sfx`, `UiSounds`.
3. `Tools/graficas/`: `Sim.cs` con `--check` hasta que todas las `V…` den `OK`.
4. `medir_audio.py`, `plot.py`, regenerar las 8 imágenes y **mirarlas** una por una contra el apartado (c) y la
   parte "Imagen" de (d).
5. Actualizar `Docs/DIFICULTAD.md` (sección 5).

## 5. Qué hay que corregir en `Docs/DIFICULTAD.md`

- Los números de "Las tres capas" y de "Premios por racha" por los de este documento.
- En la tabla "Dónde se aplica": la columna de cantidad debe decir "tamaño de oleada (raíz) y ritmo de aparición;
  el tope de zombis vivos no cambia". La fila de la guerra: "daño de las tropas y oro del bando sin personas".
- Añadir que el progreso se adapta a la duración del modo.
- Añadir cómo regenerar: `bash Tools/graficas/graficas.sh`.
- En "Fuentes", fila de Booth: aclarar que de ahí se toma **la forma** del ciclo y que las duraciones del juego
  (24 / 4 / 12 s) son propias. Fila de Kumar: la banda 2,5–5,5 kHz hay que **comprobarla en el texto** antes de
  escribirla como cita; si el artículo da otra, usar la del artículo también en `medir_audio.py`. El 15 % de la
  gráfica 8 es un criterio nuestro, no del estudio.
- Mantener el párrafo de límites y añadirle los números nuevos (0,005; 0,03; 30 s; 40 s; 1,5 s; 4 s; tope 1,6).

## 6. Fuera de alcance (anotado, no implementar ahora)

- En los modos de zombis se mata tan seguido que la racha llega a +24 % en un minuto y casi no se pierde. Es
  fiel a "cada 5 bajas", pero ahí el premio deja de ser un premio. Decisión del dueño: dejarlo, o que en esos
  modos haga falta más bajas por nivel.
- El umbral de furia de los jefes (`SpawnHealth(kind) / 3`) se recalcula con la dificultad del momento y no con
  la vida con la que apareció el jefe.
- Si un jugador se va de la sala, el director lo cuenta como un caído durante 20 s.
- No se mide el volumen final con el que suena cada clip (clip × volumen de cada llamada); la gráfica 8 mide los
  archivos.

## 7. Sobre las fuentes

Ninguno de los valores de este documento (0,6 / 0,8 / 0,75 / 0,005 / 0,03 / 30 s / 240 s / 40 s / 6 % / 1,6 /
15 %) viene de un estudio. Las fuentes de `DIFICULTAD.md` respaldan **ideas** (ajustar de a poco y sin que se
note, ciclos de tensión y respiro, premiar sin exagerar, evitar sonidos ásperos), no estas cifras. Son valores
de partida para ajustar jugando; el registro `[DDA]` del anfitrión sirve para eso. Las curvas de las gráficas
2, 3 y 6 (derecha) usan entradas inventadas y lo dicen en la propia imagen.
