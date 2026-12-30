# Dificultad que se adapta: cómo funciona y en qué se apoya

El código está en `Assets/_Redes/Scripts/Balance/DifficultyModel.cs` (modelo sin Unity) y
`Gameplay/Modes/DifficultyDirector.cs` (lee la partida y lo mueve). Las gráficas salen de ejecutar ese mismo
modelo; los estados del equipo son **simulados**, no partidas reales medidas.

## Las tres capas
1. **Tiempo**: `progreso = 1 - e^(-t/240)`. Más vida (hasta ×1,9), más velocidad (×1,3), más enemigos (×2) y menos daño (×0,65).
2. **Estado del equipo**: objetivo `1 + (vida media - 0,6) × 0,75 - 0,08 × caídos recientes`, entre 0,65 y 1,30.
   Sube 0,02 por segundo y baja 0,08: aflojar es rápido, apretar es lento.
3. **Ritmo** (solo apariciones): acumular, pico corto y respiro largo, cada 90 s.

## Dónde se aplica
| Qué | Vida | Velocidad | Daño | Cantidad / ritmo | Puntería y reflejos |
|---|---|---|---|---|---|
| Zombies (historia, supervivencia, versus) | sí | sí | sí | sí | |
| Soldados bot rivales (solos, equipos, banderas, limusina) | | | | | sí |
| Tropas y oro del bando rival (RTS, MOBA, guerra) | | | daño | oro | |

Si hay personas en **los dos bandos**, no se ajusta nada.
El anfitrión escribe `[DDA] t=… team=… adj=…` cada 5 s en la consola.

![](graficas/1_progreso.png)
![](graficas/2_ajuste.png)
![](graficas/3_partida.png)
![](graficas/4_ritmo.png)
![](graficas/5_objetivo.png)

## Premios por racha
Cada 5 bajas sin morir: +6 % de velocidad y cadencia (máximo +24 %) durante 12 s desde la última baja.

![](graficas/6_racha.png)

## Sonido
Cada sonido nuevo entra más bajo cuantos más haya sonando; tono y volumen varían un poco para no cansar.
Los niveles de la gráfica 8 se midieron con `ffmpeg volumedetect` sobre los archivos del juego.

![](graficas/7_voces.png)
![](graficas/8_audio.png)

## Fuentes y qué se tomó de cada una
| Fuente | Qué se tomó | Cómo se revisó |
|---|---|---|
| Hunicke y Chapman, *AI for Dynamic Difficulty Adjustment in Games* ([PDF](https://users.cs.northwestern.edu/~hunicke/pubs/Hamlet.pdf)) | Ajustar "lo justo", de forma gradual, según el daño sufrido | texto leído |
| Booth 2009, *The AI Systems of Left 4 Dead*, Valve ([PDF](https://cdn.fastly.steamstatic.com/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf)) | Ciclo acumular, pico 3-5 s, relajar 30-45 s | diapositivas leídas |
| Denisova y Cairns 2015, *Adaptation in Digital Games*, CHI PLAY ([PDF](https://www-users.york.ac.uk/~pc530/pubs/Denisova_CHIPLAY15.pdf)) | Un ajuste oculto puede aumentar la inmersión (42 participantes, con un temporizador) | texto leído |
| Sweetser y Wyeth 2005, *GameFlow*, ACM CiE 3(3) | El reto crece con el avance; respuesta inmediata | leído en parte |
| Chen 2007, *Flow in Games*, CACM 50(4) | Mantener a cada jugador en su zona de flujo | solo resumen |
| Kao et al. 2024, *How does juicy game feedback motivate?*, CHI ([ficha](https://spiral.imperial.ac.uk/entities/publication/253c32f5-d124-4a23-88b5-9aaaf114608d)) | Premiar el logro ayuda; exagerar el efecto resta | solo resumen |
| Kumar et al. 2012, J. Neurosci. 32(41) ([texto](https://pmc.ncbi.nlm.nih.gov/articles/PMC3505833)) | Evitar agudos ásperos en sonidos repetidos | texto leído |

**Límites:** ningún estudio valida esta combinación exacta ni los números (6 %, 0,75, 240 s): son valores de partida
que conviene ajustar jugando. No encontré estudios empíricos sobre bonos por racha.
