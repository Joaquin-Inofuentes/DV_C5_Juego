"""Tres reels 9:16 para YouTube Shorts a partir de Tools/reels_grabar.js, con musica propia (sin derechos ajenos).
python Tools/reels.py <carpeta_grabada> <carpeta_salida> [1|2|3]"""
import glob, os, subprocess, sys, tempfile, wave
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

REC, OUT = sys.argv[1], sys.argv[2]
ONLY = sys.argv[3] if len(sys.argv) > 3 else ''
W, H, FPS, RATE = 1080, 1920, 30, 44100
BG, ORANGE, WHITE, YELLOW, RED, BLUE = (11, 15, 24), (255, 138, 28), (255, 255, 255), (255, 214, 60), (232, 66, 70), (52, 130, 240)
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, 'Assets/_Redes/Art/Fonts/ScienceGothic-ExtraBold.ttf')
URL = 'mmojoaco.itch.io/arena-duel'
_fonts, _labels, _files, _plain = {}, {}, {}, {}


def font(size):
    if size not in _fonts:
        _fonts[size] = ImageFont.truetype(FONT, size)
    return _fonts[size]


def label(text, size, color=WHITE, width=960):
    key = (text, size, color, width)
    if key not in _labels:
        s = size
        probe = ImageDraw.Draw(Image.new('L', (1, 1)))
        while probe.textlength(text, font=font(s)) > width and s > 20:
            s -= 2
        line = max(4, s // 11)
        box = probe.textbbox((0, 0), text, font=font(s), stroke_width=line)
        pad = s // 3
        im = Image.new('RGBA', (box[2] - box[0] + pad * 2, box[3] - box[1] + pad * 2))
        at = (pad - box[0], pad - box[1])
        shadow = Image.new('RGBA', im.size)
        ImageDraw.Draw(shadow).text((at[0], at[1] + s // 9), text, font=font(s), fill=(0, 0, 0, 220), stroke_width=line, stroke_fill=(0, 0, 0, 220))
        im = Image.alpha_composite(im, shadow.filter(ImageFilter.GaussianBlur(max(3, s // 14))))
        ImageDraw.Draw(im).text(at, text, font=font(s), fill=color + (255,), stroke_width=line, stroke_fill=(12, 14, 24, 255))
        _labels[key] = im
    return _labels[key]


def paste(base, layer, x, y, scale=1.0, alpha=1.0):
    if alpha <= 0:
        return
    if scale != 1.0:
        layer = layer.resize((max(1, int(layer.width * scale)), max(1, int(layer.height * scale))), Image.BILINEAR)
    if alpha < 1:
        layer = layer.copy()
        layer.putalpha(layer.getchannel('A').point(lambda v: int(v * alpha)))
    base.paste(layer, (int(x - layer.width / 2), int(y - layer.height / 2)), layer)


def pop(t):
    """Entrada con rebote: 0 -> 1.15 -> 1."""
    if t < 0:
        return 0.0
    if t < 0.12:
        return 0.3 + 0.85 * t / 0.12
    return 1.15 - 0.15 * min(1.0, (t - 0.12) / 0.1)


def text(base, message, size, y, t, color=WHITE):
    k = pop(t)
    if k > 0:
        paste(base, label(message, size, color), W / 2, y, k)


TABLE = (6, 108)   # cuadros de la toma 'tabla' en los que se ve la tabla
# Tomas con pantalla de juego: (acercamiento, altura del centro) para llenar el cuadro con la accion.
FOCUS = {'j_equipos': (1.9, 0.43), 'j_horda': (2.1, 0.36), 'j_moba': (1.4, 0.55), 'j_rts': (1.45, 0.50)}


def plain(path):
    if path not in _plain:
        _plain[path] = np.asarray(Image.open(path).convert('L').resize((90, 160)), float).std() < 14
    return _plain[path]


def shot(name, t, zoom=1.0):
    """Cuadro t (segundos) de una toma, recortado a 9:16 con zoom desde el centro."""
    if name not in _files:
        _files[name] = sorted(glob.glob(os.path.join(REC, name, '*.jpg')))
    files = _files[name]
    if not files:
        raise SystemExit('falta la toma ' + name)
    i = min(len(files) - 1, max(0, int(t * FPS)))
    if name == 'tabla':   # fuera de estos cuadros todavia no salio o ya empezo la siguiente
        i = min(TABLE[1], max(TABLE[0], i))
    else:   # un destello o la camara dentro de un objeto deja el cuadro liso: se repite el anterior
        while i > 0 and plain(files[i]):
            i -= 1
    im = Image.open(files[i]).convert('RGB')
    if name == 'tabla':   # apaisada: entera, sobre su propio fondo
        canvas = Image.new('RGB', (W, H), BG)
        im = im.crop((int(im.width * 0.045), 0, int(im.width * 0.70), int(im.height * 0.63)))   # nombre, puntos y nivel
        small = im.resize((W, int(W * im.height / im.width)), Image.LANCZOS)
        canvas.paste(small, (0, (H - small.height) // 2))
        return canvas
    ratio = W / H
    cw, ch = (int(im.height * ratio), im.height) if im.width / im.height > ratio else (im.width, int(im.width / ratio))
    closer, cy = FOCUS.get(name, (1.0, 0.5))
    cw, ch = int(cw / (zoom * closer)), int(ch / (zoom * closer))
    x, y = (im.width - cw) // 2, int(min(im.height - ch, max(0, im.height * cy - ch / 2)))
    im = im.resize((W, H), Image.BILINEAR, box=(x, y, x + cw, y + ch))
    return ImageEnhance.Color(im).enhance(1.15)


def stripe(base, y, height, color, alpha=200):
    band = Image.new('RGBA', (W, height), color + (alpha,))
    base.paste(band, (0, int(y - height / 2)), band)


def end_card(t, line, backdrop):
    base = ImageEnhance.Brightness(shot(backdrop, 1.0 + t * 0.4, 1.1).filter(ImageFilter.GaussianBlur(10))).enhance(0.4)
    text(base, 'ARENA', 210, 560, t, ORANGE)
    text(base, 'DUEL', 210, 780, t - 0.12, ORANGE)
    text(base, line, 66, 1010, t - 0.4)
    if t > 0.7:
        stripe(base, 1220, 150, ORANGE, 255)
        text(base, 'JUEGA EN TU NAVEGADOR', 56, 1220, t - 0.7)
        text(base, URL, 50, 1370, t - 0.9, YELLOW)
    return base


# ---------- musica propia ----------

def music(seconds, bpm, root, scale, seed):
    """Bombo, caja, platillo, bajo, arpegio y golpes; cambia tempo, tono y escala en cada reel."""
    rng = np.random.default_rng(seed)
    n = int(seconds * RATE)
    mix = np.zeros(n + RATE * 3, np.float32)
    beat = 60 / bpm

    def t_of(length):
        return np.arange(int(length * RATE)) / RATE

    def add(at, sound, gain):
        i = int(at * RATE)
        if 0 <= i < n:
            mix[i:i + len(sound)] += sound[:len(mix) - i] * gain

    def tone(freq, length, decay, harmonics=1):
        t = t_of(length)
        v = sum(np.sin(2 * np.pi * freq * k * t) / k for k in range(1, harmonics + 1))
        return (v * np.exp(-t * decay) * np.minimum(1, t / 0.005)).astype(np.float32)

    def noise(length, decay, soft):
        t = t_of(length)
        v = rng.uniform(-1, 1, len(t))
        if soft > 1:
            v = np.convolve(v, np.ones(soft) / soft, 'same')
        return (v * np.exp(-t * decay)).astype(np.float32)

    t = t_of(0.34)
    kick = (np.sin(2 * np.pi * np.cumsum(120 * np.exp(-t * 26) + 46) / RATE) * np.exp(-t * 11)).astype(np.float32)
    t = t_of(1.8)
    boom = (np.sin(2 * np.pi * np.cumsum(70 * np.exp(-t * 3) + 30) / RATE) * np.exp(-t * 2.2)).astype(np.float32)
    snare = noise(0.22, 20, 3) + tone(185, 0.22, 24) * 0.6
    hat = noise(0.05, 90, 1)
    crash = noise(1.6, 2.6, 2)
    step = lambda s: root * 2 ** (s / 12)
    bars = int(seconds / (beat * 4)) + 1
    for bar in range(bars):
        at = bar * beat * 4
        chord = scale[bar % len(scale)]
        calm = bar == 0
        for i in range(4):
            if not calm:
                add(at + i * beat, kick, 0.8)
                if i % 2:
                    add(at + i * beat, snare, 0.34)
            add(at + i * beat + beat / 2, hat, 0.12)
        for i in range(8):
            add(at + i * beat / 2, tone(step(chord - 12), beat * 0.45, 7, 5), 0.24 if not calm else 0.14)
        for i in range(16):
            note = chord + (0, 7, 12, 15, 19, 15, 12, 7)[i % 8] + 12
            add(at + i * beat / 4, tone(step(note), beat * 0.22, 18, 3), 0.11)
        if bar % 4 == 1:
            add(at, crash, 0.22)
            add(at, boom, 0.55)
    add(0, boom, 0.8)
    add(seconds - 3.2, boom, 0.9)
    add(seconds - 3.2, crash, 0.3)
    mix = np.tanh(mix[:n] * 1.1)
    fade = int(RATE * 0.6)
    mix[-fade:] *= np.linspace(1, 0, fade)
    return (mix / np.max(np.abs(mix)) * 0.84).astype(np.float32)


def render(name, seconds, frame, sound):
    wav = os.path.join(tempfile.gettempdir(), name + '.wav')
    with wave.open(wav, 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((sound * 32767).astype(np.int16).tobytes())
    out = os.path.join(OUT, name + '.mp4')
    ff = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-',
                           '-i', wav, '-c:v', 'libx264', '-preset', 'medium', '-crf', '21', '-maxrate', '9M', '-bufsize', '18M', '-pix_fmt', 'yuv420p',
                           '-c:a', 'aac', '-b:a', '192k', '-af', 'loudnorm=I=-14:TP=-1.5', '-ar', '48000', '-shortest', '-movflags', '+faststart', out],
                          stdin=subprocess.PIPE)
    for i in range(int(seconds * FPS)):
        ff.stdin.write(frame(i / FPS).convert('RGB').tobytes())
    ff.stdin.close()
    if ff.wait():
        raise SystemExit('ffmpeg fallo')
    print(out)


def cuts(t, list_):
    """En que corte estamos: (indice, segundos dentro del corte)."""
    for i, item in enumerate(list_):
        if t < item[0]:
            return i, t
        t -= item[0]
    return len(list_) - 1, list_[-1][0] + t


def flash(base, local, color=WHITE):
    if local < 0.14:
        return Image.blend(base, Image.new('RGB', base.size, color), 0.75 * (1 - local / 0.14))
    return base


# ---------- 1: trailer ----------
def reel1():
    beat = 60 / 140
    # (duracion, toma, desde, arriba, abajo)
    plan = [(beat * 4, 'zombie', 0.5, '¿CREES QUE', 'AGUANTAS?'),
            (beat * 2, 'orbita', 0.3, '9 MODOS', ''), (beat * 2, 'cerca', 3.2, '', 'EQUIPOS'),
            (beat * 2, 'bandera', 0.3, '', 'BANDERAS'), (beat * 2, 'escolta', 0.3, '', 'ESCOLTA'),
            (beat * 2, 'solo', 0.3, '', 'TODOS CONTRA TODOS'), (beat * 2, 'moba', 0.3, '', 'CARRILES'),
            (beat * 3, 'rts', 0.5, '', 'ESTRATEGIA'), (beat * 2, 'versus', 0.3, '', 'VERSUS'),
            (beat * 4, 'horda', 1.0, 'HORDAS', 'DE ZOMBIES'), (beat * 3, 'ventisca', 0.5, '60 MAPAS', ''),
            (beat * 4, 'jefe', 0.3, 'JEFES', 'ENORMES'), (beat * 3, 'horda', 4.0, 'EN LÍNEA O', 'EN LA MISMA PANTALLA')]
    body = sum(p[0] for p in plan)
    total = body + 4.2

    def frame(t):
        if t >= body:
            return flash(end_card(t - body, '¡ENTRA A LA ARENA!', 'orbita'), t - body)
        i, local = cuts(t, plan)
        d, name, start, top, bottom = plan[i]
        base = shot(name, start + local, 1.0 + 0.12 * max(0, 1 - local * 3) + local * 0.03)
        if top:
            text(base, top, 120, 380, local, WHITE)
        if bottom:
            text(base, bottom, 130, 1420 if not top else 540, local - 0.08, ORANGE if i else RED)
        return flash(base, local) if i else base

    render('reel1_trailer', total, frame, music(total, 140, 110, [0, 0, -4, -2], 3))


# ---------- 2: supervivencia, el juego tal cual ----------
def reel2():
    plan = [(2.4, 'zombie', 1.0), (12.0, 'j_horda', 0.0), (3.0, 'horda', 0.5), (2.6, 'jefe', 0.5), (2.4, 'ventisca', 1.0)]
    captions = [(0.1, 2.4, 'DÍA 1:', 'LLEGA LA HORDA'), (2.6, 6.2, 'CADA VEZ', 'SON MÁS'), (6.4, 10.2, 'MÁS RÁPIDOS', 'Y MÁS DUROS'),
                (10.4, 14.2, 'SI TU EQUIPO SUFRE', 'EL JUEGO AFLOJA'), (14.6, 17.2, 'SI VAS SOBRADO', 'APRIETA'),
                (17.6, 19.9, 'Y ENTONCES', 'LLEGA EL JEFE'), (20.1, 22.3, '¿HASTA DÓNDE', 'LLEGAS TÚ?')]
    body = sum(p[0] for p in plan)
    total = body + 4.0

    def frame(t):
        if t >= body:
            return flash(end_card(t - body, 'SOBREVIVE CON TU EQUIPO', 'horda'), t - body, RED)
        i, local = cuts(t, plan)
        d, name, start = plan[i]
        base = shot(name, start + local, 1.0 + 0.1 * max(0, 1 - local * 3))
        if name == 'j_horda':   # franjas que tapan los carteles del juego cortados por el acercamiento
            stripe(base, 102, 204, BG, 255)
            stripe(base, 1835, 170, BG, 255)
        for a, b, top, bottom in captions:
            if a <= t < b:
                stripe(base, 330, 250, (10, 12, 20), 215)
                text(base, top, 82, 275, t - a)
                text(base, bottom, 96, 390, t - a - 0.12, YELLOW)
        # barra de peligro que se va llenando
        d_ = ImageDraw.Draw(base)
        fill = min(1.0, t / body)
        d_.rounded_rectangle([90, 120, 990, 160], 20, fill=(20, 22, 34))
        d_.rounded_rectangle([90, 120, 90 + 40 + 860 * fill, 160], 20, fill=(int(90 + 165 * fill), int(200 - 140 * fill), 70))
        return flash(base, local, RED) if i else base

    render('reel2_supervivencia', total, frame, music(total, 122, 98, [0, 1, 0, -2], 8))


# ---------- 3: cinco cosas ----------
def reel3():
    plan = [(2.6, 'horda', 1.5, 0, 'COSAS QUE VAS A', 'QUERER PROBAR'),
            (4.0, 'j_equipos', 1.0, 1, 'AZUL O ROJO', 'ELIGE TU BANDO'),
            (3.6, 'orbita', 0.2, 2, 'RACHAS', '5 BAJAS = MÁS RÁPIDO'),
            (4.0, 'j_moba', 0.5, 3, 'ROMPE TORRES', 'Y DESTRUYE LA BASE'),
            (4.0, 'j_rts', 0.5, 4, 'COMPRA TROPAS', 'Y COMANDA'),
            (4.6, 'tabla', 0.2, 5, 'SUBE DE NIVEL', 'PARTIDA A PARTIDA')]
    body = sum(p[0] for p in plan)
    total = body + 4.0

    def frame(t):
        if t >= body:
            return flash(end_card(t - body, '¿CUÁL ES TU FAVORITA?', 'horda'), t - body, BLUE)
        i, local = cuts(t, plan)
        d, name, start, number, top, bottom = plan[i]
        base = shot(name, start + local, 1.0 + 0.1 * max(0, 1 - local * 3))
        if number == 0:
            stripe(base, 960, 620, (10, 12, 20), 150)
            text(base, '5', 340, 760, local, ORANGE)
            text(base, top, 86, 1030, local - 0.15)
            text(base, bottom, 96, 1160, local - 0.3, YELLOW)
        else:
            if name != 'tabla':
                stripe(base, 390, 340, (10, 12, 20), 225)
            text(base, '#%d' % number, 150, 290 if name != 'tabla' else 300, local, ORANGE)
            text(base, top, 92, 440 if name != 'tabla' else 480, local - 0.1)
            text(base, bottom, 76, 540 if name != 'tabla' else 1500, local - 0.2, YELLOW)
        return flash(base, local, ORANGE) if i else base

    render('reel3_cinco_cosas', total, frame, music(total, 128, 130.8, [0, -5, -3, 2], 21))


os.makedirs(OUT, exist_ok=True)
for key, make in (('1', reel1), ('2', reel2), ('3', reel3)):
    if not ONLY or ONLY == key:
        make()
