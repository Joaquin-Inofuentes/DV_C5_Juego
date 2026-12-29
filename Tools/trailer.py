"""Trailers (PC 16:9 y reel 9:16), portada, fondo y capturas para itch.io, a partir de Tools/grabar.js.
python Tools/trailer.py <carpeta_grabada> <carpeta_salida>"""
import glob, os, subprocess, sys, tempfile, wave
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

REC, OUT = sys.argv[1], sys.argv[2]
FPS, RATE = 30, 44100
BG, ORANGE, WHITE = (16, 21, 31), (242, 128, 32), (255, 255, 255)
FONT = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
URL = 'mmojoaco.itch.io/arena-duel'


def font(size):
    return ImageFont.truetype(FONT, size)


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


def centered(d, width, y, text, size, color):
    while d.textlength(text, font=font(size)) > width - 60 and size > 18:
        size -= 2
    d.text(((width - d.textlength(text, font=font(size))) / 2, y), text, font=font(size), fill=color, stroke_width=max(2, size // 18), stroke_fill=(0, 0, 0))


def shot(name, i):
    files = sorted(glob.glob(os.path.join(REC, name, '*.jpg')))
    return Image.open(files[min(i, len(files) - 1)]).convert('RGB')


def card(size, title, lines, seconds, back):
    w, h = size
    base = back.resize((int(back.width * max(w / back.width, h / back.height)), int(back.height * max(w / back.width, h / back.height))))
    base = base.crop(((base.width - w) // 2, (base.height - h) // 2, (base.width + w) // 2, (base.height + h) // 2))
    base = ImageEnhance.Brightness(base.filter(ImageFilter.GaussianBlur(8))).enhance(0.35)
    for i in range(int(seconds * FPS)):
        im = base.copy()
        d = ImageDraw.Draw(im)
        slide = int(max(0, 8 - i) ** 2 * 3)
        d.rectangle([0, h // 2 - 5, int(w * min(1, i / 10)), h // 2 + 5], fill=ORANGE)
        centered(d, w, h // 2 - int(w * 0.11) - slide, title, w // 11, ORANGE)
        for n, line in enumerate(lines):
            centered(d, w, h // 2 + 36 + n * w // 22 + slide, line, w // 30, WHITE)
        yield im


# (toma, primer cuadro, segundos, texto)
SHOTS = [
    ('color', 0, 1.6, 'ELEGÍ TU COLOR'),
    ('equipos', 0, 3.0, '4 VS 4'),
    ('bandera', 15, 2.6, 'CAPTURÁ LA BANDERA'),
    ('escolta', 0, 2.4, 'ESCOLTÁ LA LIMUSINA'),
    ('supervivencia', 30, 3.0, 'SOBREVIVÍ A LAS OLEADAS'),
    ('ventisca', 30, 3.0, 'QUE NO TE LLEVE LA VENTISCA'),
    ('jefe', 0, 2.6, 'CAMPAÑA DE 18 CAPÍTULOS'),
    ('versus', 0, 2.4, 'JUGÁ DE INFECTADO'),
    ('moba', 0, 2.4, 'MOBA'),
    ('rts', 0, 2.6, 'ESTRATEGIA EN TIEMPO REAL'),
]


def frames(size, vertical):
    w, h = size
    yield from card(size, 'ARENA DUEL', ['9 modos · hasta 8 jugadores'], 1.8, shot('equipos', 60))
    for name, start, seconds, text in SHOTS:
        for i in range(int(seconds * FPS)):
            src = shot(name, start + i)
            zoom = 1.02 + 0.07 * i / (seconds * FPS)
            sw, sh = src.size
            # La botonera de abajo queda fuera del cuadro.
            view_h = sh * 0.9 if name != 'color' else sh
            ch = view_h / zoom
            cw = ch * 0.82 if vertical and name != 'color' else sw / zoom
            if not vertical:
                ch = cw * 9 / 16
            box = (int((sw - cw) / 2), int((view_h - ch) / 2), int((sw + cw) / 2), int((view_h + ch) / 2))
            if vertical:
                im = Image.new('RGB', size, BG)
                view = src.crop(box).resize((w, int(w * ch / cw)), Image.BICUBIC)
                top = (h - view.height) // 2
                im.paste(view, (0, top))
                d = ImageDraw.Draw(im)
                centered(d, w, max(90, top // 2 - 40), 'ARENA DUEL', 88, ORANGE)
                centered(d, w, min(h - 320, top + view.height + 50), text, 68, WHITE)
            else:
                im = src.crop(box).resize(size, Image.BICUBIC)
                d = ImageDraw.Draw(im)
                top = int(h * 0.84)
                d.rectangle([0, top, int(w * min(1, i / 8)), top + 8], fill=ORANGE)
                centered(d, w, top + 40, text, h // 15, WHITE)
            if i < 3:
                im = Image.blend(im, Image.new('RGB', size, WHITE), 0.45 - i * 0.14)
            yield im
    yield from card(size, 'JUGALO GRATIS', ['en el navegador, PC y celular', URL, 'Creado por Joaquin Inofuentes'], 3.2, shot('menu', 30))


def encode(path, size, vertical):
    total = sum(int(s * FPS) for *_, s, _ in SHOTS) + int(1.8 * FPS) + int(3.2 * FPS)
    sound = (music(total / FPS) * 32000).astype(np.int16)
    wav = os.path.join(tempfile.gettempdir(), 'trailer.wav')
    with wave.open(wav, 'wb') as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE); f.writeframes(sound.tobytes())
    ff = subprocess.Popen(['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '%dx%d' % size, '-r', str(FPS), '-i', '-',
                           '-i', wav, '-c:v', 'libx264', '-preset', 'medium', '-crf', '23', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '128k',
                           '-movflags', '+faststart', '-shortest', path], stdin=subprocess.PIPE)
    for im in frames(size, vertical):
        ff.stdin.write(im.tobytes())
    ff.stdin.close()
    if ff.wait():
        raise SystemExit('ffmpeg fallo')
    print('listo', path, round(total / FPS), 's')


def page_images():
    folder = os.path.join(OUT, 'itch_page')
    os.makedirs(folder, exist_ok=True)
    for n, (name, at) in enumerate([('equipos', 70), ('bandera', 60), ('supervivencia', 110), ('ventisca', 115), ('escolta', 40), ('moba', 50), ('rts', 45), ('menu', 30)]):
        shot(name, at).save(os.path.join(folder, 'captura_%d_%s.png' % (n + 1, name)))
    # Portada 630x500: partida real de fondo y el nombre.
    src = shot('equipos', 70)
    side = int(src.height * 0.86)
    cover = src.crop(((src.width - int(side * 1.26)) // 2, 0, (src.width + int(side * 1.26)) // 2, side)).resize((630, 500), Image.LANCZOS)
    shade = Image.new('RGBA', cover.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(shade)
    d.rectangle([0, 0, 630, 130], fill=(10, 13, 20, 215))
    d.rectangle([0, 430, 630, 500], fill=(10, 13, 20, 215))
    d.rectangle([0, 130, 630, 138], fill=ORANGE + (255,))
    cover = Image.alpha_composite(cover.convert('RGBA'), shade)
    d = ImageDraw.Draw(cover)
    centered(d, 630, 22, 'ARENA DUEL', 76, ORANGE)
    centered(d, 630, 448, '9 MODOS · ONLINE · ZOMBIES', 30, WHITE)
    cover.convert('RGB').save(os.path.join(folder, 'portada_630x500.png'))
    # Fondo de la pagina: el menu, oscurecido para que el texto se lea.
    ImageEnhance.Brightness(shot('supervivencia', 75).filter(ImageFilter.GaussianBlur(5))).enhance(0.3).save(os.path.join(folder, 'fondo_1920x1080.jpg'), quality=90)


os.makedirs(OUT, exist_ok=True)
page_images()
encode(os.path.join(OUT, 'ArenaDuel_trailer_PC.mp4'), (1920, 1080), False)
encode(os.path.join(OUT, 'ArenaDuel_trailer_reel.mp4'), (1080, 1920), True)
