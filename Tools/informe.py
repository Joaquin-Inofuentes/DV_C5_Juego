"""Informe unico en PDF. python Tools/informe.py <carpeta_grabaciones> <salida.pdf>   (LINK=url del juego publicado)"""
import io, json, os, sys
from PIL import Image as Pil
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import getSampleStyleSheet, ParagraphStyle
from reportlab.lib.units import cm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import Image, KeepTogether, PageBreak, Paragraph, SimpleDocTemplate, Spacer, Table, TableStyle

REC, OUT = sys.argv[1], sys.argv[2]
for name, file in (('A', 'arial.ttf'), ('AB', 'arialbd.ttf')):
    pdfmetrics.registerFont(TTFont(name, 'C:/Windows/Fonts/' + file))
pdfmetrics.registerFontFamily('A', normal='A', bold='AB')

ORANGE, DARK = colors.HexColor('#d96a10'), colors.HexColor('#10151f')
css = getSampleStyleSheet()
H1 = ParagraphStyle('h1', css['Heading1'], fontName='AB', textColor=ORANGE, fontSize=19, spaceAfter=8)
H2 = ParagraphStyle('h2', css['Heading2'], fontName='AB', textColor=DARK, fontSize=13, spaceBefore=10)
P = ParagraphStyle('p', css['BodyText'], fontName='A', fontSize=10, leading=14)
SMALL = ParagraphStyle('s', P, fontSize=8.5, leading=11)
TITLE = ParagraphStyle('t', H1, fontSize=34, leading=40, alignment=1)
CENTER = ParagraphStyle('c', P, alignment=1, fontSize=12)


def table(rows, widths):
    data = [[Paragraph(str(c), SMALL) for c in row] for row in rows]
    t = Table(data, colWidths=[w * cm for w in widths], repeatRows=1)
    t.setStyle(TableStyle([
        ('BACKGROUND', (0, 0), (-1, 0), colors.HexColor('#ffe3c7')),
        ('GRID', (0, 0), (-1, -1), 0.4, colors.HexColor('#c9c9c9')),
        ('VALIGN', (0, 0), (-1, -1), 'MIDDLE'),
    ]))
    return t


def shot(case, fraction, width=8.4, seconds=None):
    folder = os.path.join(REC, case)
    frames = json.load(open(os.path.join(folder, 'frames.json'), encoding='utf-8'))['frames']
    t0, t1 = frames[0][1], frames[-1][1]
    target = t0 + (seconds if seconds is not None else (t1 - t0) * fraction)
    file = next((f for f, t in frames if t >= target), frames[-1][0])
    im = Pil.open(os.path.join(folder, file)).convert('RGB')
    im.thumbnail((900, 900))
    buf = io.BytesIO()
    im.save(buf, 'JPEG', quality=82)
    buf.seek(0)
    return Image(buf, width=width * cm, height=width * cm * im.height / im.width)


def grid(items):
    """items: (imagen, pie). De a dos por fila."""
    cells = [[img, Paragraph(text, SMALL)] for img, text in items]
    rows = [cells[i:i + 2] for i in range(0, len(cells), 2)]
    if len(rows[-1]) == 1:
        rows[-1].append('')
    t = Table(rows, colWidths=[8.8 * cm] * 2)
    t.setStyle(TableStyle([('VALIGN', (0, 0), (-1, -1), 'TOP')]))
    return t


link = os.environ.get('LINK', '')
story = [Spacer(1, 3 * cm), Paragraph('ARENA DUEL', TITLE), Paragraph('Informe completo · 26 de diciembre de 2026', CENTER), Spacer(1, 1 * cm),
         shot('teams', 0.5, 17), Spacer(1, 0.8 * cm)]
if link:
    story.append(Paragraph(f'Jugar: <a href="{link}" color="#d96a10">{link}</a>', CENTER))
story += [Paragraph('Código: github.com/Joaquin-Inofuentes/DV_C5_Juego, rama webgl-tablet', CENTER), PageBreak()]

story += [Paragraph('1. Qué tiene el juego', H1),
          Paragraph('Juego de red hecho en Unity 2022.3 con Photon Fusion 2, compilado para navegador (WebGL1). Se juega en PC, en celular o tablet con dos sticks táctiles, en línea o en pantalla partida. '
                    'Hasta 8 jugadores (4 en los modos de zombies); los puestos libres se completan con aliados y rivales manejados por la IA, que se pueden apagar.', P),
          Spacer(1, 6),
          table([['Modo', 'Cómo se gana'],
                 ['Solos', 'Todos contra todos, el primero en llegar a 10 bajas'],
                 ['Equipos', 'Puntúa cada baja; 4 contra 4 se gana a las 20'],
                 ['Captura la bandera', 'Tres capturas'],
                 ['Proteger la limusina', 'Azul la escolta por el campo; Rojo intenta destruirla o frenarla'],
                 ['Zombies supervivencia', 'Oleadas sin fin, con un jefe cada cinco'],
                 ['Zombies campaña', 'Seis capítulos con historia, diálogos y cinemáticas']], [4.5, 12.5]),
          Paragraph('Revivir a un compañero', H2),
          Paragraph('En los dos modos de zombies, el caído queda en el suelo con un aro amarillo. Si un compañero se queda al lado 2,5 segundos, se levanta con la mitad de la vida. '
                    'El disco verde muestra el avance. La partida se pierde cuando caen todos.', P),
          Paragraph('Controles', H2),
          Paragraph('Táctil: stick izquierdo para moverse, stick derecho para apuntar y disparar. En PC, teclado y mouse. En pantalla partida cada jugador tiene sus dos sticks en su lado.', P),
          PageBreak()]

story += [Paragraph('2. La campaña: Operación Última Luz', H1),
          table([['Capítulo', 'Mapa', 'Objetivo', 'Qué pasa en la historia'],
                 ['1 · El primer grito', 'Ciudad', 'Limpiar la avenida', 'La ciudad deja de responder; una doctora pide auxilio'],
                 ['2 · El último tren', 'Patio de trenes', 'Aguantar 80 s', 'La doctora Ibarra escapa en el tren y cuenta dónde nacen'],
                 ['3 · Quemar los nidos', 'Depósito', 'Destruir 3 nidos', 'El equipo desobedece a la Central'],
                 ['4 · La verdad bajo el hielo', 'Lago helado', 'Extraer 3 muestras', 'La Central estaba detrás del brote'],
                 ['5 · La fundición', 'Fundición', 'Cazar 5 grandes', 'El antídoto y quién fue el primero'],
                 ['6 · Paciente cero', 'Laboratorio', 'Vencer al jefe', 'Tomás, el hermano de la doctora']], [4, 2.8, 2.8, 7.4]),
          Paragraph('Cada capítulo abre y cierra con una escena (cámara propia, diálogos que se escriben solos y botón para saltar) y tiene avisos por radio en plena pelea que traen refuerzos. El avance se guarda en el navegador.', P),
          Spacer(1, 8),
          grid([(shot(f'c{i}', 0, seconds=7), f'Escena de entrada, capítulo {i + 1}') for i in range(6)]),
          PageBreak()]

story += [Paragraph('3. Todos los modos en pantalla', H1),
          grid([(shot(c, f), t) for c, f, t in (
              ('teams', 0.45, 'Equipos 4 contra 4'), ('solo', 0.5, 'Solos con 8'), ('flags', 0.55, 'Captura la bandera'), ('limo', 0.45, 'Proteger la limusina'),
              ('supervivencia', 0.6, 'Supervivencia'), ('online', 0.45, 'En línea'), ('split', 0.45, 'Pantalla partida'), ('c2', 0.5, 'Campaña: nidos'),
              ('c3', 0.5, 'Campaña: muestras'), ('c4', 0.6, 'Campaña: fundición'), ('c5', 0.6, 'Campaña: jefe final'), ('c0', 0.55, 'Campaña: avenida'))]),
          PageBreak()]

story += [Paragraph('4. Rendimiento en la tablet', H1),
          Paragraph('Tablet TG702 (Android 4.4, Chrome 81, 1024×600). La meta pedida era p95 de 20 ms como máximo: <b>no se alcanza</b> en ningún caso. Antes y después del recorte, medidos igual y sin registro de depuración:', P),
          Spacer(1, 6),
          table([['Caso', 'Antes: fps / p95', 'Después: fps / p95', 'Cambio en fps'],
                 ['4 contra 4 (8 soldados)', '4,8 / 330 ms', '6,9 / 202 ms', '+44 %'],
                 ['Zombies, 4 supervivientes', '9,1 / 169 ms', '10,5 / 137 ms', '+15 %'],
                 ['Duelo de 2', '14,9 / 98 ms', '16,1 / 95 ms', '+8 %'],
                 ['PC (referencia, en línea)', '', '144 / 7,5 ms', '']], [6, 4, 4, 3]),
          Paragraph('Qué se midió y qué se cambió', H2),
          Paragraph('El perfil de CPU mostró que casi la mitad del tiempo era la simulación (movimiento y balas), no el dibujo. Cambios: el controlador de cada soldado se reinicia una vez por cuadro y no en cada paso; '
                    'las balas hacen una sola consulta de física por tramo; como mucho un chispazo y un sonido igual cada décima de segundo; la física de escombros baja a 10 Hz; '
                    'y en partidas locales de más de 4 la simulación corre a 10 pasos por segundo en vez de 16.', P),
          Paragraph('Corrección sobre una cifra anterior: se había informado 3,9 fps para 4 contra 4. Esa prueba tenía prendido el registro detallado, que un jugador no tiene; sin él la versión anterior daba 4,8 fps.', P),
          Paragraph('Conclusión', H2),
          Paragraph('En esta tablet, hasta 2 jugadores es jugable con tirones; con 8 sigue siendo lento. En PC y en celulares actuales no es esperable que haya problema, pero no se midió en ningún celular.', P),
          PageBreak()]

story += [Paragraph('5. Balance', H1),
          Paragraph('Se balanceó haciendo que la IA juegue las partidas sola, también en el lugar de la persona. Es una vara aproximada: una persona suele jugar mejor que la IA.', P),
          Spacer(1, 6),
          table([['Ajuste', 'Antes', 'Ahora', 'Motivo'],
                 ['Capítulo 1, zombies', '20', '40', 'Duraba menos de un minuto'],
                 ['Capítulo 2, aguantar', '60 s', '80 s', 'Con 100 s se perdía'],
                 ['Capítulo 3, vida de los nidos', '580', '360', 'La IA perdía'],
                 ['Capítulo 4, extraer una muestra', '2 s, luego 7 s', '4,5 s', 'Se ganaba en 12 s; con 7 s se perdió 6 veces'],
                 ['Daño caminante / bruto / jefe', '6 / 15 / 24', '4 / 10 / 14', 'Demasiado castigo'],
                 ['Vida de la limusina', '900', '1800', 'Caía en 44 s'],
                 ['Revivir', 'no existía', '2,5 s', 'Pedido nuevo']], [5.5, 2.8, 2.5, 6.2]),
          Paragraph('Partidas grabadas', H2),
          table([['Caso', 'Resultado'],
                 ['Capítulos 1 a 6', 'Los seis ganados. El 6 necesitó 4 intentos; los demás, 1 con el ajuste final de cada uno'],
                 ['Equipos, limusina, en línea, pantalla partida', 'Terminadas, ganó el equipo rojo'],
                 ['Bandera', 'Terminada, ganó el equipo azul 3 a 1'],
                 ['Solos', 'Terminada, ganó un jugador'],
                 ['Supervivencia', 'No tiene final: se cortó en la oleada 6 sin ningún caído']], [7, 10]),
          Paragraph('6. Entregables y lo que falta probar', H1),
          table([['Archivo', 'Qué es'],
                 ['Entrega/ArenaDuel_todos_los_modos_v2_liviano.mp4', 'Las 13 partidas completas, con escenas (copia en 480p para el repositorio)'],
                 ['Entrega/ArenaDuel_trailer_PC.mp4', 'Tráiler 1920×1080, 32 s'],
                 ['Entrega/ArenaDuel_trailer_reel.mp4', 'Tráiler vertical 1080×1920, 32 s'],
                 ['Entrega/ArenaDuel_itch.zip', 'La versión publicada en itch.io (como borrador, con link secreto)']], [8, 9]),
          Spacer(1, 8),
          Paragraph('Los videos salen de la PC (la tablet no da para grabar fluido). El navegador no graba sonido: la música es una base sintetizada para este trabajo, sin efectos del juego. '
                    'Las partidas de los videos las juega la IA.', P),
          Paragraph('Sin probar: más de 2 personas reales a la vez, dos personas reviviéndose entre sí en línea, celulares, y el equilibrio con jugadores humanos. '
                    'Los diálogos están en español y los menús en inglés.', P)]


story += [Paragraph('7. Publicación y auditoría de pantallas', H1),
          Paragraph('El juego está en itch.io como borrador: solo lo ve quien tiene el link secreto. Se recorrieron todos los modos sobre los archivos publicados, en tamaño PC (960×540) y celular (844×390): 23 partidas sin errores. '
                    'Una auditoría de las capturas encontró 4 problemas graves y varios menores, ya corregidos: nombres de mapas cortados, pantalla partida girada en PC, sala de espera sin salida, controles sin explicar, '
                    'reloj visible en las escenas, marcadores poco claros y textos borrosos en los menús del celular. El recorrido se repitió después de corregir.', P),
          Spacer(1, 6),
          Paragraph('Una segunda auditoría encontró detalles de legibilidad (ayuda y marcador sin fondo, textos chicos, sala de espera), también corregidos, y el modo en línea se volvió a probar en PC y celular. '
                    'Desde ahora cada push de la rama webgl-tablet sube a itch.io la última compilación de la PC.', P),
          Spacer(1, 6),
          Paragraph('Queda pendiente: menús y marcadores siguen en inglés y la historia en español; no se probó en un celular real la nitidez de los menús.', P)]


def footer(canvas, doc):
    canvas.setFont('A', 8)
    canvas.setFillColor(colors.grey)
    canvas.drawRightString(A4[0] - 1.6 * cm, 1 * cm, f'Arena Duel · {doc.page}')


SimpleDocTemplate(OUT, pagesize=A4, leftMargin=1.6 * cm, rightMargin=1.6 * cm, topMargin=1.5 * cm, bottomMargin=1.6 * cm,
                  title='Arena Duel - Informe').build(story, onFirstPage=footer, onLaterPages=footer)
print('listo', OUT)
