# Dificultad que se adapta: cómo funciona y en qué se apoya

El código está en `Assets/_Redes/Scripts/Balance/DifficultyModel.cs` (modelo sin Unity) y
`Gameplay/Modes/DifficultyDirector.cs` (lee la partida y lo mueve). Las gráficas salen de ejecutar ese mismo
modelo; los estados del equipo son **simulados**, no partidas reales medidas.

## Las tres capas
1. **Tiempo**: `progreso = x² / (1 + x²)`, con `x = t / mitad`. Arranca despacio, llega a la mitad en `mitad` segundos
   y sigue subiendo, cada vez menos. Con el progreso completo: vida hasta ×1,6, velocidad ×1,2, cantidad ×1,8 y
   daño ×0,7. El progreso se adapta a la duración del modo: `mitad` = la mitad de la duración, entre 90 y 240 s
   (partida de 3 min: 90 s; banderas: 150 s; limusina y versus: 120 s; guerra y zombis: 240 s).
2. **Estado del equipo** (vida media suavizada 4 s): entre 60 y 80 % no se toca nada. Por encima, el objetivo sube
   `0,75 ×` lo que pase de 80 %; por debajo, baja `0,6 ×` lo que falte para 60 %; cada caído reciente resta 0,05
   (`DownForget` 20 s). Límites 0,70 a 1,15. Sube 0,005 por segundo y baja 0,03: aflojar es rápido, apretar es lento.
   En los primeros 30 s no puede pasar de 1. La cantidad recibe el ajuste entero, la vida la mitad, la velocidad
   nada y el daño solo cuando ayuda (nunca pegan más que al empezar).
3. **Ritmo** (solo apariciones): ciclo de 40 s que empieza con cada oleada: 24 s subiendo de 0,9 a 1,3, 4 s de pico
   a 1,6 y 12 s de respiro a 0,6. La media del ciclo es 1, así que no cambia cuántos enemigos son. El ritmo final
   (`cantidad × ritmo`) queda entre 0,4 y 3,0.

Topes para cualquier tiempo y estado: vida 0,85 a 1,72 · velocidad 1,00 a 1,20 · daño 0,49 a 1,00 · ritmo medio
0,70 a 2,07 · tamaño de oleada 0,84 a 1,44 · bots 0,60 a 1,35.

## Dónde se aplica
| Qué | Vida | Velocidad | Daño | Cantidad | Puntería y reflejos |
|---|---|---|---|---|---|
| Zombies (historia, supervivencia, versus) | sí | sí | sí | tamaño de oleada (raíz) y ritmo de aparición; el tope de zombis vivos no cambia | |
| Soldados bot rivales (solos, equipos, banderas, limusina) | | | | | sí |
| RTS, MOBA y guerra | | | daño de las tropas y oro del bando sin personas | | |

Si hay personas en **los dos bandos**, no se ajusta nada.
El anfitrión escribe `[DDA] t=… team=… suave=… adj=…` cada 5 s en la consola.

## Cómo regenerar las gráficas
`bash Tools/graficas/graficas.sh`

Compila `Assets/_Redes/Scripts/Balance/*.cs` tal cual, comprueba las `V…` de `GRAFICAS_PROPUESTA.md`, mide los
sonidos y dibuja las 8 imágenes. Necesita .NET 8 (sin él, `UNITY_MONO=<Editor>/Data/MonoBleedingEdge`), `ffmpeg` y
Python con `numpy` y `matplotlib` (`PYTHON=…` para elegir el intérprete).

![](graficas/1_progreso.png)
![](graficas/2_ajuste.png)
![](graficas/3_partida.png)
![](graficas/4_ritmo.png)
![](graficas/5_objetivo.png)

## Premios por racha
Cada 5 bajas seguidas (sin morir y sin dejar pasar 12 s entre una y otra): +6 % de velocidad y cadencia por nivel,
máximo +24 %. Cada nivel entra en 1,5 s. A los 8 s sin bajas el bono empieza a apagarse (4 s) y a los 12 s es 0; la
siguiente baja empieza una racha nueva. Se suma al combo (+30 %) y al frenesí (+25 %), con tope total ×1,6.

![](graficas/6_racha.png)

## Sonido
Cada sonido ajeno entra más bajo cuantos más haya sonando (`1/√(1 + 0,25 × n)`); el mismo sonido de otro jugador
pasa como mucho una vez cada 90 ms; tono y volumen varían un poco para no cansar. Los sonidos propios no se bajan.
La gráfica 8 la mide `Tools/graficas/medir_audio.py` con `ffmpeg` sobre los clips que el juego usa y los tres hechos
por código: pico, tramo más fuerte (50 ms) y energía entre 2,5 y 5,5 kHz. El límite del 15 % de energía en esa banda
es un criterio nuestro, no de un estudio.

![](graficas/7_voces.png)
![](graficas/8_audio.png)

## Fuentes y qué se tomó de cada una
| Fuente | Qué se tomó | Cómo se revisó |
|---|---|---|
| Hunicke y Chapman, *AI for Dynamic Difficulty Adjustment in Games* ([PDF](https://users.cs.northwestern.edu/~hunicke/pubs/Hamlet.pdf)) | Ajustar "lo justo", de forma gradual, según el daño sufrido | texto leído |
| Booth 2009, *The AI Systems of Left 4 Dead*, Valve ([PDF](https://cdn.fastly.steamstatic.com/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf)) | La **forma** del ciclo: acumular, pico y relajar (allí pico 3-5 s y relajar 30-45 s). Las duraciones del juego (24 / 4 / 12 s) son propias | diapositivas leídas |
| Denisova y Cairns 2015, *Adaptation in Digital Games*, CHI PLAY ([PDF](https://www-users.york.ac.uk/~pc530/pubs/Denisova_CHIPLAY15.pdf)) | Un ajuste oculto puede aumentar la inmersión (42 participantes, con un temporizador) | texto leído |
| Sweetser y Wyeth 2005, *GameFlow*, ACM CiE 3(3) | El reto crece con el avance; respuesta inmediata | leído en parte |
| Chen 2007, *Flow in Games*, CACM 50(4) | Mantener a cada jugador en su zona de flujo | solo resumen |
| Kao et al. 2024, *How does juicy game feedback motivate?*, CHI ([ficha](https://spiral.imperial.ac.uk/entities/publication/253c32f5-d124-4a23-88b5-9aaaf114608d)) | Premiar el logro ayuda; exagerar el efecto resta | solo resumen |
| Kumar et al. 2012, J. Neurosci. 32(41) ([texto](https://pmc.ncbi.nlm.nih.gov/articles/PMC3505833)) | Los sonidos más desagradables tienen frecuencia espectral alta y modulación temporal baja. El artículo no da la banda en Hz | texto leído |
| Kumar et al. 2008, J. Acoust. Soc. Am. 124(6) ([resumen](https://pubmed.ncbi.nlm.nih.gov/19206807/)) | La zona desagradable está entre 2500 y 5500 Hz (modulación de 1 a 16 Hz): es la banda que mide la gráfica 8 | solo resumen |

**Límites:** ningún estudio valida esta combinación exacta ni los números (6 %, 0,75, 240 s, 0,005 y 0,03 por
segundo, 30 s de gracia, ciclo de 40 s, 1,5 s de entrada, 4 s de apagado, tope 1,6, 15 %): son valores de partida que
conviene ajustar jugando. No encontré estudios empíricos sobre bonos por racha.
