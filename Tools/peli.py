"""Video de todos los modos y dos trailers (PC 16:9 y reel 9:16) a partir de las partidas grabadas.
python Tools/peli.py <carpeta_grabaciones> <carpeta_salida> [completo|pc|reel ...]
La grabacion del navegador no trae sonido: la musica se sintetiza aca (es original)."""
import bisect, json, os, sys
from fractions import Fraction
import av
import numpy as np
from PIL import Image, ImageDraw, ImageFont

REC, OUT = sys.argv[1], sys.argv[2]
WHAT = sys.argv[3:] or ['completo', 'pc', 'reel']
FPS, RATE = 30, 44100
BG, ORANGE, WHITE = (16, 21, 31), (242, 128, 32), (255, 255, 255)

CASES = [
    ('teams', 'EQUIPOS 4 VS 4', 'Gana el equipo que llega a 20 bajas'),
    ('solo', 'SOLOS: 8 JUGADORES', 'Todos contra todos, a 10 bajas'),
    ('flags', 'CAPTURA LA BANDERA', 'Tres capturas para ganar'),
    ('limo', 'PROTEGE LA LIMUSINA', 'Escoltarla a través del campo'),
    ('supervivencia', 'ZOMBIES: SUPERVIVENCIA', 'Oleadas sin fin y revivir compañeros'),
    ('c0', 'CAMPAÑA 1: EL PRIMER GRITO', 'Limpiar la avenida'),
    ('c1', 'CAMPAÑA 2: EL ÚLTIMO TREN', 'Aguantar hasta que arranque'),
    ('c2', 'CAMPAÑA 3: QUEMAR LOS NIDOS', 'Destruir tres nidos'),
    ('c3', 'CAMPAÑA 4: LA VERDAD BAJO EL HIELO', 'Extraer tres muestras'),
    ('c4', 'CAMPAÑA 5: LA FUNDICIÓN', 'Cazar a los grandes'),
    ('c5', 'CAMPAÑA 6: PACIENTE CERO', 'El jefe final'),
    ('split', 'PANTALLA PARTIDA', 'Dos personas en un solo aparato'),
    ('online', 'EN LÍNEA', 'Sala por internet, completada con IA'),
]


def font(size):
    return ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', size)


class Match:
    def __init__(self, name):
        self.dir = os.path.join(REC, name)
        meta = json.load(open(os.path.join(self.dir, 'frames.json'), encoding='utf-8'))
        self.files = [f for f, _ in meta['frames']]
        t0 = meta['frames'][0][1]
        self.times = [t - t0 for _, t in meta['frames']]
        self.length = self.times[-1]
        self.result = meta['result']
        self.cache = (None, None)

    def at(self, t):
        i = max(0, bisect.bisect_right(self.times, t) - 1)
        if self.cache[0] != i:
            self.cache = (i, Image.open(os.path.join(self.dir, self.files[i])).convert('RGB'))
        return self.cache[1]


def music(seconds, bpm=124):
    """Base electronica propia: bombo, caja, platillo, bajo y arpegio."""
    n = int(seconds * RATE) + RATE
    mix = np.zeros(n, np.float32)
    beat = 60 / bpm
    rng = np.random.default_rng(7)

    def add(at, wave):
        i = int(at * RATE)
        if i < n:
            mix[i:i + len(wave)] += wave[:n - i]

    def env(length, decay):
        t = np.arange(int(length * RATE)) / RATE
        return t, np.exp(-t * decay)

    t, e = env(0.3, 16)
    kick = (np.sin(2 * np.pi * np.cumsum(110 * np.exp(-t * 22) + 42) / RATE) * e * 0.9).astype(np.float32)
    t, e = env(0.2, 24)
    snare = (rng.uniform(-1, 1, len(t)) * e * 0.32).astype(np.float32)
    t, e = env(0.05, 90)
    hat = (rng.uniform(-1, 1, len(t)) * e * 0.12).astype(np.float32)
    roots = [55.0, 55.0, 43.65, 49.0]   # la, la, fa, sol
    chord = [1, 1.5, 2, 2.378, 3, 2.378, 2, 1.5]
    beats = int(seconds / beat) + 2
    for b in range(beats):
        at = b * beat
        root = roots[(b // 8) % 4]
        add(at, kick)
        if b % 2:
            add(at, snare)
        add(at + beat / 2, hat)
        t, e = env(beat * 0.45, 5)
        for k in (0, 0.5):
            add(at + k * beat, (np.tanh(np.sin(2 * np.pi * root * t) * 3) * e * 0.2).astype(np.float32))
        if (b // 16) % 2 or b > 8:
            for k in range(4):
                t, e = env(beat / 4, 18)
                add(at + k * beat / 4, (np.sin(2 * np.pi * root * 4 * chord[(b * 4 + k) % 8] * t) * e * 0.09).astype(np.float32))
    mix = mix[:int(seconds * RATE)]
    fade = min(len(mix), RATE * 2)
    mix[-fade:] *= np.linspace(1, 0, fade, dtype=np.float32)
    return np.clip(mix * 0.6, -1, 1)


def encode(path, size, frames, seconds, crf='24'):
    with av.open(path, 'w') as out:
        video = out.add_stream('libx264', rate=Fraction(FPS))
        video.width, video.height, video.pix_fmt = size[0], size[1], 'yuv420p'
        video.options = {'crf': crf, 'preset': 'veryfast'}
        audio = out.add_stream('aac', rate=RATE, layout='mono')
        count = 0
        for im in frames:
            for packet in video.encode(av.VideoFrame.from_image(im)):
                out.mux(packet)
            count += 1
        for packet in video.encode():
            out.mux(packet)
        sound = music(count / FPS)
        for i in range(0, len(sound), 1024):
            chunk = sound[i:i + 1024]
            frame = av.AudioFrame.from_ndarray(chunk[None, :].copy(), format='flt', layout='mono')
            frame.sample_rate, frame.pts, frame.time_base = RATE, i, Fraction(1, RATE)
            for packet in audio.encode(frame):
                out.mux(packet)
        for packet in audio.encode():
            out.mux(packet)
    print('listo', path, round(count / FPS), 's')


def centered(d, width, y, text, size, color):
    while d.textlength(text, font=font(size)) > width - 40 and size > 18:
        size -= 2
    d.text(((width - d.textlength(text, font=font(size))) / 2, y), text, font=font(size), fill=color)


def card(size, title, sub, seconds):
    w, h = size
    for i in range(int(seconds * FPS)):
        im = Image.new('RGB', size, BG)
        d = ImageDraw.Draw(im)
        slide = int(max(0, 8 - i) ** 2 * 3)
        d.rectangle([0, h // 2 - 4, int(w * min(1, i / 10)), h // 2 + 4], fill=ORANGE)
        centered(d, w, h // 2 - h // 9 - slide, title, w // 17, ORANGE)
        centered(d, w, h // 2 + 30 + slide, sub, w // 34, WHITE)
        yield im


def full():
    size = (1280, 720)

    def frames():
        yield from card(size, 'ARENA DUEL', 'Todos los modos, completos', 3)
        for name, title, sub in CASES:
            if not os.path.exists(os.path.join(REC, name, 'frames.json')):
                print('FALTA', name)
                continue
            m = Match(name)
            won = 'Ganó el equipo azul' if 'team=Blue' in m.result else 'Ganó el equipo rojo' if 'team=Red' in m.result \
                else 'Ganador: un jugador' if 'team=None' in m.result else 'Corte antes del final'
            yield from card(size, title, sub, 2)
            for i in range(int(m.length * FPS)):
                im = m.at(i / FPS).copy()
                if im.size != size:
                    im = im.resize(size, Image.BILINEAR)
                d = ImageDraw.Draw(im)
                d.rectangle([0, 0, 12 + d.textlength(title, font=font(18)) + 12, 28], fill=BG)
                d.text((12, 4), title, font=font(18), fill=ORANGE)
                yield im
            yield from card(size, title, won, 1.5)

    encode(os.path.join(OUT, 'ArenaDuel_todos_los_modos_v2.mp4'), size, frames(), 0, '29')


# (caso, desde que fraccion de la partida, segundos, texto)
SHOTS = [
    ('c0', 0.02, 2.6, 'La ciudad dejó de responder'),
    ('c0', 0.45, 2.2, 'CAMPAÑA DE 6 CAPÍTULOS'),
    ('c2', 0.55, 2.2, 'Quemá los nidos'),
    ('supervivencia', 0.55, 2.2, 'SOBREVIVÍ A LAS OLEADAS'),
    ('c4', 0.6, 2.0, 'Levantá a tu compañero'),
    ('c5', 0.02, 2.0, 'Encontrá al paciente cero'),
    ('c5', 0.6, 2.4, 'EL JEFE FINAL'),
    ('teams', 0.5, 2.4, '4 VS 4'),
    ('solo', 0.55, 2.0, 'TODOS CONTRA TODOS'),
    ('flags', 0.6, 2.0, 'CAPTURÁ LA BANDERA'),
    ('limo', 0.5, 2.0, 'PROTEGÉ LA LIMUSINA'),
    ('split', 0.4, 2.2, 'PANTALLA PARTIDA'),
    ('online', 0.5, 2.0, 'EN LÍNEA'),
]


def trailer(path, size, vertical):
    def frames():
        w, h = size
        yield from card(size, 'ARENA DUEL', 'Hasta 8 jugadores', 1.6)
        for name, start, seconds, text in SHOTS:
            if not os.path.exists(os.path.join(REC, name, 'frames.json')):
                continue
            m = Match(name)
            # Las intros (inicio 0.02) esperan a que aparezca la escena.
            begin = 3.0 if start < 0.1 else m.length * start
            for i in range(int(seconds * FPS)):
                src = m.at(begin + i / FPS)
                zoom = 1.0 + 0.06 * i / (seconds * FPS)
                sw, sh = src.size
                if start < 0.1:   # en las escenas, sin el cuadro de dialogo, que el recorte dejaria cortado
                    src = src.crop((0, int(sh * 0.11), sw, int(sh * 0.7)))
                    sw, sh = src.size
                if vertical:
                    cw, ch = sh * 0.8 / zoom, sh / zoom
                else:
                    cw, ch = sw / zoom, sh / zoom
                box = (int((sw - cw) / 2), int((sh - ch) / 2), int((sw + cw) / 2), int((sh + ch) / 2))
                if vertical:
                    im = Image.new('RGB', size, BG)
                    view = src.crop(box).resize((w, int(w * ch / cw)), Image.BICUBIC)
                    top = (h - view.height) // 2
                    im.paste(view, (0, top))
                    d = ImageDraw.Draw(im)
                    centered(d, w, top // 2 - 50, 'ARENA DUEL', 84, ORANGE)
                    centered(d, w, top + view.height + (h - top - view.height) // 2 - 40, text, 66, WHITE)
                else:
                    im = src.crop(box).resize(size, Image.BICUBIC)
                    d = ImageDraw.Draw(im)
                    band = h // 9
                    d.rectangle([0, h - band * 2, w, h - band], fill=BG)
                    d.rectangle([0, h - band * 2, int(w * min(1, i / 8)), h - band * 2 + 6], fill=ORANGE)
                    centered(d, w, h - band * 2 + band // 2 - h // 40, text, h // 18, WHITE)
                if i < 3:
                    im = Image.blend(im, Image.new('RGB', size, WHITE), 0.5 - i * 0.16)
                yield im
        yield from card(size, 'ARENA DUEL', 'Jugalo en el navegador', 2.5)

    encode(path, size, frames(), 0, '22')


os.makedirs(OUT, exist_ok=True)
if 'completo' in WHAT:
    full()
if 'pc' in WHAT:
    trailer(os.path.join(OUT, 'ArenaDuel_trailer_PC.mp4'), (1920, 1080), False)
if 'reel' in WHAT:
    trailer(os.path.join(OUT, 'ArenaDuel_trailer_reel.mp4'), (1080, 1920), True)
