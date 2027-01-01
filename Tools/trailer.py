"""Trailers (PC 16:9 y reel 9:16), poster, portada, fondo y capturas, a partir de Tools/grabar.js.
python Tools/trailer.py <carpeta_grabada> <carpeta_salida> [trailer|reel|imagenes|hoja]"""
import glob, os, subprocess, sys, tempfile, wave
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter, ImageFont

REC, OUT = sys.argv[1], sys.argv[2]
ONLY = sys.argv[3] if len(sys.argv) > 3 else ''
FPS, RATE, BPM = 30, 44100, 128
BEAT = 60 / BPM
BG, ORANGE, WHITE, BLACK = (11, 15, 24), (255, 138, 28), (255, 255, 255), (0, 0, 0)
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, 'Assets/_Redes/Art/Fonts/ScienceGothic-ExtraBold.ttf')
URL = 'mmojoaco.itch.io/arena-duel'
_fonts, _layers, _files, _vignettes = {}, {}, {}, {}


def font(size):
    if size not in _fonts:
        _fonts[size] = ImageFont.truetype(FONT, size)
    return _fonts[size]


def label(text, size, color=WHITE, width=None, stroke=None):
    """Texto en una capa transparente, con contorno y sombra; se achica si no entra en 'width'."""
    key = (text, size, color, width, stroke)
    if key not in _layers:
        s = size
        probe = ImageDraw.Draw(Image.new('L', (1, 1)))
        while width and probe.textlength(text, font=font(s)) > width and s > 12:
            s -= 2
        line = stroke if stroke is not None else max(2, s // 16)
        box = probe.textbbox((0, 0), text, font=font(s), stroke_width=line)
        pad = s // 4
        im = Image.new('RGBA', (box[2] - box[0] + pad * 2, box[3] - box[1] + pad * 2))
        shadow = Image.new('RGBA', im.size)
        at = (pad - box[0], pad - box[1])
        ImageDraw.Draw(shadow).text((at[0], at[1] + s // 12), text, font=font(s), fill=(0, 0, 0, 200), stroke_width=line, stroke_fill=(0, 0, 0, 200))
        im = Image.alpha_composite(im, shadow.filter(ImageFilter.GaussianBlur(max(2, s // 14))))
        ImageDraw.Draw(im).text(at, text, font=font(s), fill=color + (255,), stroke_width=line, stroke_fill=(8, 8, 12, 255))
        _layers[key] = im
    return _layers[key]


def stamp(base, layer, cx, cy, scale=1.0, alpha=1.0):
    if scale != 1.0:
        layer = layer.resize((max(1, int(layer.width * scale)), max(1, int(layer.height * scale))), Image.BILINEAR)
    if alpha < 1.0:
        layer = layer.copy()
        layer.putalpha(layer.getchannel('A').point(lambda v: int(v * alpha)))
    base.paste(layer, (int(cx - layer.width / 2), int(cy - layer.height / 2)), layer)


def shot(name, i):
    if name not in _files:
        _files[name] = sorted(glob.glob(os.path.join(REC, name, '*.jpg')))
        if not _files[name]:
            raise SystemExit('falta la toma ' + name)
    files = _files[name]
    return Image.open(files[min(int(i), len(files) - 1)]).convert('RGB')


def cover_crop(src, size, zoom=1.0, fx=0.5, fy=0.5):
    w, h = size
    scale = max(w / src.width, h / src.height) * zoom
    cw, ch = w / scale, h / scale
    x, y = max(0.0, (src.width - cw) * fx), max(0.0, (src.height - ch) * fy)
    return src.resize(size, Image.BICUBIC, box=(x, y, x + cw, y + ch))


def grade(im, vignette=0.32):
    """Mas contraste y color, bordes oscuros."""
    im = im.point(lambda v: int(255 * (v / 255) ** 0.88))   # levanta las sombras
    im = ImageEnhance.Color(ImageEnhance.Contrast(im).enhance(1.08)).enhance(1.14)
    key = (im.size, vignette)
    if key not in _vignettes:
        w, h = im.size
        y, x = np.ogrid[-1:1:h * 1j, -1:1:w * 1j]
        d = np.clip((np.sqrt(x * x + y * y) - 0.55) / 0.85, 0, 1)
        _vignettes[key] = Image.fromarray((255 * (1 - vignette * d)).astype(np.uint8), 'L').convert('RGB')
    return ImageChops.multiply(im, _vignettes[key])


def punch(im, i):
    """Golpe de corte: fogonazo y separacion de colores en los primeros cuadros."""
    if i >= 4:
        return im
    shift = (4 - i) * 6
    r, g, b = im.split()
    im = Image.merge('RGB', (ImageChops.offset(r, shift, 0), g, ImageChops.offset(b, -shift, 0)))
    return Image.blend(im, Image.new('RGB', im.size, WHITE), max(0, 0.35 - i * 0.12))


def ease(t):
    t = max(0.0, min(1.0, t))
    return 1 - (1 - t) ** 3


def slab(d, x0, y0, x1, y1, color, skew=26):
    d.polygon([(x0 + skew, y0), (x1 + skew, y0), (x1 - skew, y1), (x0 - skew, y1)], fill=color)


def caption(im, title, sub, i, vertical):
    """Cartel inferior: franja naranja que entra de costado y titulo que golpea."""
    w, h = im.size
    u = min(w, h) / 1080
    cy = h * (0.60 if vertical else 0.80)
    words = title.split()
    parts = [title]
    if vertical and len(title) > 12 and len(words) > 1:
        cut = min(range(1, len(words)), key=lambda c: abs(len(' '.join(words[:c])) - len(' '.join(words[c:]))))
        parts = [' '.join(words[:cut]), ' '.join(words[cut:])]
    heads = [label(t, int((120 if vertical else 80) * u), WHITE, int(w * (0.82 if vertical else 0.7))) for t in parts]
    head = max(heads, key=lambda layer: layer.width)
    k = ease(i / 7)
    d = ImageDraw.Draw(im, 'RGBA')
    half = head.width / 2 + 30 * u
    dx = (1 - k) * -w
    under = cy - 18 * u + head.height * 0.34
    slab(d, w / 2 - half + dx, under, w / 2 + half + dx, under + 18 * u, ORANGE + (245,), 10)
    for n, layer in enumerate(heads):
        stamp(im, layer, w / 2, cy - 18 * u - (len(heads) - 1 - n) * 135 * u, 1 + max(0, 6 - i) * 0.07, min(1, (i + 1) / 4))
    if sub and i > 5:
        layer = label(sub, int((70 if vertical else 60) * u), WHITE, int(w * 0.86))
        stamp(im, layer, w / 2, cy + (125 if vertical else 112) * u + (1 - ease((i - 5) / 8)) * 30, 1, ease((i - 5) / 8))


# (toma, primer cuadro, tiempos (beats), titulo, bajada)
SHOTS = [
    ('horda', 280, 4, 'SOBREVIVE A LA HORDA', '58 zombies distintos'),
    ('orbita', 8, 4, '9 MODOS', 'hasta 8 en línea'),
    ('cerca', 10, 4, '4 VS 4', 'rachas y furia'),
    ('bandera', 6, 4, 'CAPTURA LA BANDERA', ''),
    ('aerea', 70, 4, 'ASÍ SE JUEGA', 'vista desde arriba'),
    ('moba', 8, 4, 'MOBA', 'derriba la base'),
    ('rts', 135, 4, 'MANDA TU EJÉRCITO', '10 capítulos de historia'),
    ('general', 6, 4, 'EL GENERAL DE HIERRO', 'el jefe final'),
    ('jefe', 30, 4, 'CAMPAÑA', '18 capítulos'),
]
HOOK, TITLE, END = 4, 4, 9   # en tiempos


def beats_to_frames(b):
    return int(round(b * BEAT * FPS))


def frames(size, vertical):
    w, h = size
    u = min(w, h) / 1080
    tail = '_v' if vertical else ''
    done = 0
    clock = 0.0

    def until(beats):
        nonlocal done, clock
        clock += beats
        n = beats_to_frames(clock) - done
        done += n
        return n

    for i in range(until(HOOK)):
        # El gancho: un zombie de frente y lo que es, desde el primer cuadro.
        im = grade(cover_crop(shot('zombie' + tail, 276 + i * 0.7 if vertical else 258 + i * 0.5), size, 1.04 + 0.003 * i), 0.45)
        big = 1 + max(0, 6 - i) * 0.1
        y = h * (0.20 if vertical else 0.72)
        if vertical:
            stamp(im, label('SHOOTER', 220, WHITE, int(w * 0.84)), w / 2, y - 60, big)
            stamp(im, label('GRATIS', 260, ORANGE, int(w * 0.84)), w / 2, y + 110, big)
            stamp(im, label('EN TU NAVEGADOR', 80, WHITE, int(w * 0.84)), w / 2, y + 260)
        else:
            stamp(im, label('SHOOTER GRATIS', 150, ORANGE, int(w * 0.86)), w / 2, y, big)
            stamp(im, label('EN TU NAVEGADOR', 90, WHITE, int(w * 0.8)), w / 2, y + 140)
        yield punch(im, i)
    for i in range(until(TITLE)):
        im = grade(cover_crop(shot('horda' + tail, 75 + i * 0.8), size, 1.05 + i * 0.001), 0.75)
        im = ImageEnhance.Brightness(im).enhance(0.55)
        d = ImageDraw.Draw(im, 'RGBA')
        k = ease(i / 8)
        cy = h * 0.46
        slab(d, -60, cy + 62 * u, w * k, cy + 76 * u, ORANGE + (255,))
        big = 1 + max(0, 9 - i) * 0.22
        if vertical:
            stamp(im, label('ARENA', 230, WHITE, int(w * 0.8)), w / 2, cy - 170 * u, big)
            stamp(im, label('DUEL', 290, ORANGE, int(w * 0.8)), w / 2, cy - 20 * u, big)
        else:
            stamp(im, label('ARENA DUEL', int(190 * u), ORANGE, int(w * 0.82)), w / 2, cy - 40 * u, big)
        if i > 12:
            stamp(im, label('DISPARA · SOBREVIVE · CONQUISTA', int(46 * u), WHITE, w - 80), w / 2, cy + 150 * u, 1, ease((i - 12) / 8))
        if 9 <= i < 16:
            im = Image.blend(im, Image.new('RGB', size, WHITE), max(0, 0.5 - (i - 9) * 0.09))
        yield punch(im, i)
    for index, (name, start, beats, title, sub) in enumerate(SHOTS):
        n = until(beats)
        for i in range(n):
            zoom = 1.04 + 0.08 * (i / n if index % 2 == 0 else 1 - i / n)
            im = grade(cover_crop(shot(name + tail, start + i), size, 1.0 if name == 'aerea' else zoom), 0.15 if name == 'aerea' else 0.32)
            caption(im, title, sub, i, vertical)
            yield punch(im, i)
    n = until(END)
    for i in range(n):
        im = ImageEnhance.Brightness(grade(cover_crop(shot('orbita' + tail, 20 + i // 2), size, 1.05 + i * 0.0012), 0.8).filter(ImageFilter.GaussianBlur(9))).enhance(0.42)
        d = ImageDraw.Draw(im, 'RGBA')
        cy = h * 0.34
        if vertical:
            stamp(im, label('ARENA', 210, WHITE, int(w * 0.78)), w / 2, cy - 130 * u, 1 + max(0, 8 - i) * 0.1)
            stamp(im, label('DUEL', 260, ORANGE, int(w * 0.78)), w / 2, cy + 50 * u, 1 + max(0, 8 - i) * 0.1)
        else:
            stamp(im, label('ARENA DUEL', int(170 * u), ORANGE, int(w * 0.8)), w / 2, cy - 20 * u, 1 + max(0, 8 - i) * 0.1)
        if i > 8:
            y = h * (0.47 if vertical else 0.55)
            k = ease((i - 8) / 10)
            pulse = 1 + 0.035 * max(0, np.cos(2 * np.pi * i / (BEAT * FPS))) ** 6
            text = label('JUEGA GRATIS', int(92 * u), BLACK, int(w * 0.66), stroke=0)
            bw, bh = (text.width / 2 + 40 * u) * k * pulse, 80 * u * pulse
            slab(d, w / 2 - bw, y - bh, w / 2 + bw, y + bh, ORANGE + (255,))
            stamp(im, text, w / 2, y, pulse, k)
        if i > 18:
            a = ease((i - 18) / 10)
            stamp(im, label('PC · TABLET · CELULAR', int(60 * u), WHITE, int(w * 0.86)), w / 2, h * (0.545 if vertical else 0.68), 1, a)
            stamp(im, label(URL, int(60 * u), ORANGE, int(w * 0.9)), w / 2, h * (0.60 if vertical else 0.77), 1, a)
            stamp(im, label('Creado por Joaquin Inofuentes', int(40 * u), WHITE, int(w * 0.8)), w / 2, h * (0.65 if vertical else 0.87), 1, a)
        if i > n - 12:
            im = Image.blend(im, Image.new('RGB', size, BLACK), (i - n + 12) / 12)
        yield punch(im, i)


# ---------- musica propia ----------

def total_beats():
    return HOOK + TITLE + sum(s[2] for s in SHOTS) + END


def music():
    """Tema propio en estereo: arranque con golpes, subida, bateria, bajo, acordes, melodia y final."""
    seconds = total_beats() * BEAT
    n = int(seconds * RATE)
    mix = np.zeros((n + RATE * 3, 2), np.float32)
    rng = np.random.default_rng(11)

    def add(at, wave_, gain=1.0, pan=0.0):
        i = max(0, int(at * RATE))
        if i < n:
            w_ = wave_[:len(mix) - i] * gain
            mix[i:i + len(w_), 0] += w_ * (1 - max(0, pan))
            mix[i:i + len(w_), 1] += w_ * (1 + min(0, pan))

    def t_of(length):
        return np.arange(int(length * RATE)) / RATE

    def tone(freq, length, decay, harmonics=1, attack=0.004):
        t = t_of(length)
        v = sum(np.sin(2 * np.pi * freq * k * t) / k for k in range(1, harmonics + 1))
        return (v * np.exp(-t * decay) * np.minimum(1, t / attack)).astype(np.float32)

    def noise(length, decay, bright=False):
        t = t_of(length)
        v = rng.uniform(-1, 1, len(t) + 1)
        v = np.diff(v) if bright else v[1:]
        return (v * np.exp(-t * decay)).astype(np.float32)

    t = t_of(0.35)
    kick = (np.sin(2 * np.pi * np.cumsum(130 * np.exp(-t * 24) + 44) / RATE) * np.exp(-t * 11)).astype(np.float32)
    t = t_of(1.6)
    boom = (np.sin(2 * np.pi * np.cumsum(70 * np.exp(-t * 3) + 30) / RATE) * np.exp(-t * 2.6)).astype(np.float32)
    snare = noise(0.22, 20) * 0.7 + tone(190, 0.22, 24) * 0.5
    hat = noise(0.05, 80, True)
    crash = noise(1.4, 3, True)

    def riser(length):
        t = t_of(length)
        v = rng.uniform(-1, 1, len(t))
        sweep = np.sin(2 * np.pi * np.cumsum(200 + 1400 * (t / length) ** 2) / RATE)
        return ((v * 0.5 + sweep * 0.3) * (t / length) ** 2.5).astype(np.float32)

    def note(semi):
        return 110 * 2 ** (semi / 12)

    chords = [(0, 3, 7), (-4, 0, 3), (-9, -5, -2), (-2, 2, 5)]          # la m, fa, do, sol
    melody = [12, 15, 19, 15, 17, 15, 12, 10, 12, 15, 19, 22, 19, 17, 15, 14]
    for b in range(0, HOOK):
        add(b * BEAT, boom, 0.55)
        add(b * BEAT, kick, 0.8)
        add(b * BEAT, crash, 0.12, (-1) ** b * 0.5)
    start = HOOK
    add((start) * BEAT, riser(1.5 * BEAT), 0.4)
    drop = start + TITLE
    add((start + 1.5) * BEAT, boom, 0.9)
    add((start + 1.5) * BEAT, crash, 0.35)
    add((drop - 4) * BEAT, riser(4 * BEAT), 0.45)
    for k in range(16):
        add((drop - 4 + k * 0.25) * BEAT, snare, 0.08 + k * 0.022)
    outro = drop + sum(s[2] for s in SHOTS)
    for b in range(start, outro + END):
        at = b * BEAT
        chord = chords[((b - drop) // 4) % 4]
        for k, semi in enumerate(chord):                                     # colchon de acordes
            add(at, tone(note(semi + 12), BEAT * 1.05, 1.2, 4, 0.05), 0.035, (k - 1) * 0.6)
        if b < drop:
            continue
        if b >= outro:
            if b == outro:
                add(at, boom, 1.0)
                add(at, crash, 0.45)
            if b < outro + 8:
                add(at, kick, 0.7)
                add(at + BEAT / 2, hat, 0.14, 0.4)
                for k in range(2):
                    add(at + k * BEAT / 2, tone(note(melody[(b * 2 + k) % 16] + 12), 0.4, 7, 3), 0.08, (-1) ** k * 0.4)
            continue
        add(at, kick, 0.95)
        if (b - drop) % 2:
            add(at, snare, 0.34)
        for k in range(4):
            add(at + k * BEAT / 4, hat, 0.2 if k == 2 else 0.08, 0.35 if k % 2 else -0.35)
        for k in (0.5, 0.75):                                               # bajo a contratiempo
            add(at + k * BEAT, np.tanh(tone(note(chord[0] - 12), BEAT * 0.22, 6, 3) * 2.5).astype(np.float32), 0.2)
        if b - drop >= 8:
            for k in range(2):
                add(at + k * BEAT / 2, tone(note(melody[((b - drop) * 2 + k) % 16] + 12), 0.3, 9, 5), 0.075, (-1) ** k * 0.5)
        if (b - drop) % 4 == 0:
            add(at, crash, 0.16)
            add(at - BEAT, riser(BEAT), 0.16)
    mix = mix[:n]
    fade = int(RATE * 1.4)
    mix[-fade:] *= np.linspace(1, 0, fade, dtype=np.float32)[:, None]
    mix = np.tanh(mix * 0.95)
    return (mix / np.abs(mix).max() * 0.92 * 32767).astype(np.int16)


def encode(path, size, vertical):
    wav = os.path.join(tempfile.gettempdir(), 'trailer%d.wav' % vertical)
    with wave.open(wav, 'wb') as f:
        f.setnchannels(2); f.setsampwidth(2); f.setframerate(RATE); f.writeframes(music().tobytes())
    ff = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '%dx%d' % size, '-r', str(FPS), '-i', '-',
                           '-i', wav, '-af', 'loudnorm=I=-14:TP=-1.5', '-ar', '44100', '-c:v', 'libx264', '-preset', 'medium', '-crf', '23',
                           '-maxrate', '6M', '-bufsize', '12M', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '160k', '-movflags', '+faststart',
                           '-shortest', path], stdin=subprocess.PIPE)
    count = 0
    for im in frames(size, vertical):
        ff.stdin.write(im.tobytes())
        count += 1
    ff.stdin.close()
    if ff.wait():
        raise SystemExit('ffmpeg fallo')
    print('listo', path, round(count / FPS, 1), 's')


def sheet(path):
    """Hoja de contactos para revisar: un cuadro de cada plano."""
    for vertical, size in ((False, (480, 270)), (True, (270, 480))):
        picks, last, out = [], 0, []
        marks, clock = [], 0.0
        for beats in [HOOK, TITLE] + [s[2] for s in SHOTS] + [END]:
            a = beats_to_frames(clock); clock += beats
            marks.append(a + int((beats_to_frames(clock) - a) * 0.7))
        marks = set(marks)
        full = (1080, 1920) if vertical else (1920, 1080)
        for i, im in enumerate(frames(full, vertical)):
            if i in marks:
                out.append(im.resize(size, Image.LANCZOS))
        cols = 8 if vertical else 4
        page = Image.new('RGB', (cols * size[0], ((len(out) + cols - 1) // cols) * size[1]), (60, 60, 60))
        for i, im in enumerate(out):
            page.paste(im, ((i % cols) * size[0], (i // cols) * size[1]))
        page.save('%s_%s.jpg' % (path, 'v' if vertical else 'h'), quality=85)


# ---------- poster, portada, fondo y capturas ----------

def hero(name, frame, width, height, drop):
    """Recorta un retrato a un panel; 'drop' lo baja (arriba se rellena con el cielo)."""
    if name == 'zombie_cuerpo':   # el zombie entero, no solo la cabeza: recorte alrededor del cuerpo
        src = shot('zombie_v', frame)
        cw = min(940 * width / height, 720)
        ch = cw * height / width
        art = src.resize((width, height), Image.BICUBIC, box=(360 - cw / 2, 90, 360 + cw / 2, 90 + ch))
        return ImageEnhance.Brightness(grade(art, 0.0)).enhance(1.3)
    src = shot(name, frame)
    sky = src.getpixel((8, 8))
    if name.startswith('zombie'):
        drop = int(drop * 0.3)
    tall = Image.new('RGB', (src.width, src.height + drop), sky)
    tall.paste(src, (0, drop))
    art = grade(cover_crop(tall, (width, height), 1.0, 0.5, 0.0), 0.0)
    return ImageEnhance.Brightness(art).enhance(1.3) if name.startswith('zombie') else art


def panels(size, drop, heroes=(('heroe1', 4), ('heroe2', 6), ('zombie_v', 154))):
    """Tres heroes en franjas inclinadas; el del medio, mas ancho."""
    w, h = size
    page = Image.new('RGB', size, BG)
    lean = int(w * 0.09)
    edges = [0, int(w * 0.29), int(w * 0.62), w]
    for k, (name, frame) in enumerate(heroes):
        x0, x1 = edges[k], edges[k + 1]
        span = x1 - x0 + lean * 2
        art = Image.new('RGB', size, BG)
        art.paste(hero(name, frame, int(span * 1.25), h, drop + (0 if k == 1 else int(h * 0.05))), (x0 - lean - int(span * 0.125), 0))
        mask = Image.new('L', size, 0)
        left = (x0 + lean if k else -lean, x0 - lean if k else -lean)
        right = (x1 + lean if k < 2 else w + lean, x1 - lean if k < 2 else w + lean)
        ImageDraw.Draw(mask).polygon([(left[0], 0), (right[0], 0), (right[1], h), (left[1], h)], fill=255)
        page.paste(art, (0, 0), mask)
    d = ImageDraw.Draw(page)
    for x in edges[1:3]:
        d.line([(x + lean, 0), (x - lean, h)], fill=ORANGE, width=max(4, w // 160))
    return page


def fade_band(page, y0, y1, a0, a1):
    """Degradado oscuro vertical entre y0 e y1."""
    w = page.width
    alpha = np.linspace(a0, a1, y1 - y0).clip(0, 255).astype(np.uint8)
    mask = Image.fromarray(np.repeat(alpha[:, None], w, 1), 'L')
    page.paste(Image.new('RGB', (w, y1 - y0), BG), (0, y0), mask)


def poster():
    w, h = 2000, 3000
    page = panels((w, h), 620)
    fade_band(page, 0, 620, 255, 255)
    fade_band(page, 620, 1150, 255, 0)
    fade_band(page, 1900, 2350, 0, 235)
    fade_band(page, 2350, h, 235, 255)
    d = ImageDraw.Draw(page, 'RGBA')
    stamp(page, label('ARENA', 400, WHITE, 1760), w / 2, 270)
    stamp(page, label('DUEL', 540, ORANGE, 1760), w / 2, 640)
    stamp(page, label('ZOMBIES · ONLINE · GRATIS', 110, WHITE, 1760), w / 2, 930)
    stamp(page, label('9 MODOS · HASTA 8 JUGADORES', 100, WHITE, 1800), w / 2, 2340)
    slab(d, 360, 2460, 1640, 2690, ORANGE + (255,), 70)
    stamp(page, label('JUEGA GRATIS', 140, BLACK, 1150, stroke=0), w / 2, 2575)
    stamp(page, label(URL, 84, ORANGE, 1800), w / 2, 2780)
    stamp(page, label('PC · TABLET · CELULAR', 68, WHITE, 1800), w / 2, 2905)
    return page


def page_images():
    folder = os.path.join(OUT, 'itch_page')
    os.makedirs(folder, exist_ok=True)
    art = poster()
    art.save(os.path.join(folder, 'poster_2000x3000.jpg'), quality=92)
    art.resize((1440, 2160), Image.LANCZOS).save(os.path.join(folder, 'poster_itch_1440x2160.jpg'), quality=92)   # itch admite hasta 3840x2160
    # Portada 630x500 (itch la muestra chica: titulo grande y poco texto).
    w, h = 1260, 1000
    cover = panels((w, h), 90)
    fade_band(cover, 560, 760, 0, 215)
    fade_band(cover, 760, h, 215, 250)
    stamp(cover, label('ARENA DUEL', 220, ORANGE, 1200), w / 2, 770)
    stamp(cover, label('GRATIS · ZOMBIES', 120, WHITE, 1160), w / 2, 925)
    cover.resize((630, 500), Image.LANCZOS).save(os.path.join(folder, 'portada_630x500.png'))
    back = cover_crop(shot('bandera', 40), (1920, 1080), 1.05).filter(ImageFilter.GaussianBlur(3))
    ImageEnhance.Brightness(grade(back, 0.5)).enhance(0.7).save(os.path.join(folder, 'fondo_1920x1080.jpg'), quality=90)
    picks = [('juego_equipos', 3, 'equipos'), ('horda', 252, 'supervivencia'), ('juego_bandera', 3, 'bandera'), ('juego_rts', 4, 'historia_rts'),
             ('juego_moba', 3, 'moba'), ('cerca', 85, 'accion'), ('horda', 4, 'horda'), ('general', 25, 'jefe')]
    for old in glob.glob(os.path.join(folder, 'captura_*.png')):
        os.remove(old)
    for n, (name, at, title) in enumerate(picks):
        shot(name, at).resize((1280, 720), Image.LANCZOS).save(os.path.join(folder, 'captura_%d_%s.png' % (n + 1, title)), optimize=True)


# ---------- imagenes promocionales de itch (mismos nombres que sus casilleros) ----------

def title_art(size, title_y, big, sub=None, sub_size=0):
    """Los tres heroes con el nombre encima."""
    w, h = size
    art = panels(size, int(h * 0.07), (('heroe1', 4), ('heroe2', 6), ('zombie_cuerpo', 154)))
    fade_band(art, int(h * 0.48), int(h * 0.74), 0, 220)
    fade_band(art, int(h * 0.74), h, 220, 250)
    stamp(art, label('ARENA DUEL', big, ORANGE, int(w * 0.92)), w / 2, h * title_y)
    if sub:
        stamp(art, label(sub, sub_size, WHITE, int(w * 0.9)), w / 2, h * 0.91)
    return art


def mark(text_size, parts, gap):
    """Palabras en linea sobre transparente, con borde oscuro y filo blanco: se leen en fondo blanco o negro."""
    f = font(text_size)
    probe = ImageDraw.Draw(Image.new('L', (1, 1)))
    dark, edge = text_size // 9, text_size // 30
    widths = [probe.textlength(t, font=f) for t, _ in parts]
    box = probe.textbbox((0, 0), ''.join(t for t, _ in parts), font=f, stroke_width=dark)
    pad = dark
    im = Image.new('RGBA', (int(sum(widths) + gap * (len(parts) - 1) + pad * 4), box[3] - box[1] + pad * 2))
    d = ImageDraw.Draw(im)
    for stroke, stroke_color, only_edge in ((dark, (12, 14, 22), False), (edge, WHITE, True)):
        x = pad * 2
        for (t, color), width in zip(parts, widths):
            d.text((x, pad - box[1]), t, font=f, fill=color + (255,), stroke_width=stroke, stroke_fill=stroke_color + (255,))
            x += width + gap
    x = pad * 2
    for (t, color), width in zip(parts, widths):
        d.text((x, pad - box[1]), t, font=f, fill=color + (255,))
        x += width + gap
    return im


def promo():
    folder = os.path.join(OUT, 'itch_page')
    os.makedirs(folder, exist_ok=True)
    title_art((630, 500), 0.79, 96, 'GRATIS · ZOMBIES', 46).save(os.path.join(folder, 'Cover image.png'))
    title_art((1200, 630), 0.77, 150, 'ZOMBIES · ONLINE · JUEGA GRATIS', 46).save(os.path.join(folder, 'Social media image.png'))
    title_art((2520, 1080), 0.76, 250, '9 MODOS · HASTA 8 JUGADORES · ZOMBIES · GRATIS EN TU NAVEGADOR', 70).save(os.path.join(folder, 'Wide cover.png'))
    # En dos lineas (unos 4:1): en una sola quedaba de 12:1 y itch lo mostraba diminuto.
    top, bottom = mark(260, [('ARENA', WHITE)], 0), mark(260, [('DUEL', ORANGE)], 0)
    bottom = bottom.resize((top.width, round(bottom.height * 1.15)), Image.LANCZOS)
    logo = Image.new('RGBA', (top.width, top.height + bottom.height + 16))
    logo.alpha_composite(top, (0, 0))
    logo.alpha_composite(bottom, (0, top.height + 16))
    logo = logo.resize((960, round(960 * logo.height / logo.width)), Image.LANCZOS)
    logo.save(os.path.join(folder, 'Logo.png'))
    icon = Image.new('RGBA', (512, 512), (0, 0, 0, 0))
    d = ImageDraw.Draw(icon)
    d.rounded_rectangle([0, 0, 511, 511], 96, fill=BG + (255,), outline=ORANGE + (255,), width=26)
    letters = mark(250, [('A', WHITE), ('D', ORANGE)], 4)
    letters.thumbnail((410, 410), Image.LANCZOS)
    icon.alpha_composite(letters, ((512 - letters.width) // 2, (512 - letters.height) // 2))
    icon.resize((256, 256), Image.LANCZOS).save(os.path.join(folder, 'Favicon.png'))


def theme():
    """Imagenes del tema de la pagina: Banner, Background y Embed BG."""
    folder = os.path.join(OUT, 'itch_page')
    trio = (('heroe1', 4), ('heroe2', 6), ('zombie_cuerpo', 154))

    def veil(im, color, alpha):
        return Image.blend(im, Image.new('RGB', im.size, color), alpha)

    banner = panels((960, 260), 12, trio)
    fade_band(banner, 70, 200, 0, 225)
    fade_band(banner, 200, 260, 225, 250)
    stamp(banner, label('ARENA DUEL', 84, ORANGE, 800), 480, 180)
    stamp(banner, label('9 MODOS · ZOMBIES · ONLINE · GRATIS', 24, WHITE, 860), 480, 237)
    banner.save(os.path.join(folder, 'Banner.png'))

    def moment(name, size, blur):
        im = Image.open(os.path.join(folder, name)).convert('RGB')
        return cover_crop(im, size).filter(ImageFilter.GaussianBlur(blur))

    # El fondo va detras de la columna de texto: una partida muy oscura, que no compita con la lectura.
    back = veil(moment('captura_7_horda.png', (1920, 1080), 3), (11, 14, 22), 0.78)
    fade_band(back, 600, 1080, 0, 255)
    # Los costados tambien funden al color BG: en pantallas mas anchas que la imagen no queda corte.
    side = np.zeros(1920, np.float32)
    side[:240] = np.linspace(255, 0, 240)
    side[-240:] = np.linspace(0, 255, 240)
    back.paste((11, 14, 22), (0, 0), Image.fromarray(np.repeat(side.astype(np.uint8)[None, :], 1080, 0), 'L'))
    back.save(os.path.join(folder, 'Background.jpg'), quality=88)

    # Detras del boton "Run game": accion a la vista, sin repetir el titulo del banner.
    # 960x540: el ancho de la columna de itch. El recuadro del juego tiene que medir lo mismo.
    embed = veil(moment('captura_6_accion.png', (960, 540), 1), (11, 14, 22), 0.45)
    fade_band(embed, 375, 540, 0, 235)
    stamp(embed, label('¡ENTRA A LA ARENA!', 40, ORANGE, 820), 480, 488)
    embed.save(os.path.join(folder, 'Embed BG.jpg'), quality=90)


os.makedirs(OUT, exist_ok=True)
if ONLY == 'promo':
    promo()
    theme()
if ONLY in ('', 'imagenes'):
    page_images()
if ONLY == 'hoja':
    sheet(os.path.join(OUT, 'hoja'))
if ONLY in ('', 'trailer'):
    encode(os.path.join(OUT, 'ArenaDuel_trailer_PC.mp4'), (1920, 1080), False)
if ONLY in ('', 'reel'):
    encode(os.path.join(OUT, 'ArenaDuel_trailer_reel.mp4'), (1080, 1920), True)
