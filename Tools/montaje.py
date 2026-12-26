"""Arma el video final: un titulo y una escena por carpeta de capturas, mas un solo txt con todos los registros.
python Tools/montaje.py <salida.mp4> "split|TITULO|carpeta" "online|TITULO|carpeta" ..."""
import bisect, collections, json, os, re, sys
from fractions import Fraction
import av
from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageStat

OUT = sys.argv[1]
SEGMENTS = [a.split('|') for a in sys.argv[2:]]
SRC = ''
W, H, FPS = 1920, 1080, 20
BG = (16, 21, 31)


def font(size):
    return ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', size)


def card(title, sub):
    im = Image.new('RGB', (W, H), BG)
    d = ImageDraw.Draw(im)
    for text, size, y, color in ((title, 80, 435, (240, 140, 50)), (sub, 44, 585, (255, 255, 255))):
        d.text(((W - d.textlength(text, font=font(size))) / 2, y), text, font=font(size), fill=color)
    return im


def tablet_frames(path):
    with av.open(path) as c:
        first = None
        for f in c.decode(video=0):
            first = f.time if first is None else first
            im = f.to_image()
            if im.height > im.width:          # la grabacion sale en la orientacion nativa del panel
                im = im.rotate(90, expand=True)
            yield f.time - first, im


REHEARSAL = False


def source(name):
    """Cuadros de la tablet (screenrecord) o, en el ensayo, del screencast de Chrome."""
    if not REHEARSAL:
        yield from tablet_frames(os.path.join(SRC, name + '.mp4'))
        return
    meta = json.load(open(os.path.join(SRC, name + '_frames.json')))
    for file, stamp in meta['frames']:
        yield max(0.0, stamp - meta['tabletStart']), Image.open(os.path.join(SRC, file)).convert('RGB')


def resample(frames):
    """De cuadros a ritmo variable a FPS fijo."""
    t, last = 0.0, None
    for time, im in frames:
        while last is not None and t < time:
            yield t, last
            t += 1.0 / FPS
        last = im
    if last is not None:
        yield t, last


def without_waits(frames, keep=1.6, tail=0.8):
    """Corta las esperas largas en las que nada cambia (cargas, sala, cuenta regresiva); deja el principio y el final.
    frames: (t, [imagenes]); alcanza con que se mueva una de las pantallas para no cortar."""
    prev, still = None, 0
    held = collections.deque(maxlen=int(tail * FPS))
    for t, ims in frames:
        small = [im.resize((64, 36)).convert('L') for im in ims]
        moved = prev is None or any(ImageStat.Stat(ImageChops.difference(a, b)).mean[0] > 1.2 for a, b in zip(small, prev))
        still = 0 if moved else still + 1
        prev = small
        if still > keep * FPS:
            held.append((t, ims))
            continue
        yield from held
        held.clear()
        yield t, ims


def blank(name):
    """La tablet no mostraba el juego: screenrecord solo guarda cuadros cuando la pantalla cambia."""
    if REHEARSAL:
        return False
    with av.open(os.path.join(SRC, name + '.mp4')) as c:
        return sum(1 for _ in c.demux(video=0)) < 300


def split_scene():
    for _, (im,) in without_waits((t, [im]) for t, im in resample(source('split'))):
        canvas = Image.new('RGB', (W, H), BG)
        d = ImageDraw.Draw(canvas)
        d.text((160, 40), TITLE + '  (tablet, sin conexion)', font=font(46), fill=(240, 140, 50))
        canvas.paste(im.resize((1600, 938), Image.BILINEAR), (160, 118))
        yield canvas


def online_scene():
    meta = json.load(open(os.path.join(SRC, 'pc_frames.json')))
    stamps = [s for _, s in meta['frames']]
    cache = (None, None)

    def pc_at(t):
        nonlocal cache
        i = max(0, bisect.bisect_right(stamps, meta['tabletStart'] + 0.6 + t) - 1)
        if cache[0] != i:
            cache = (i, Image.open(os.path.join(SRC, meta['frames'][i][0])).convert('RGB'))
        return cache[1]

    for _, (pc, tablet) in without_waits((t, [pc_at(t), im]) for t, im in resample(source('online'))):
        canvas = Image.new('RGB', (W, H), BG)
        d = ImageDraw.Draw(canvas)
        d.text((40, 70), TITLE + '  (PC crea la sala, la tablet se une)', font=font(46), fill=(240, 140, 50))
        for x, label, im in ((5, 'PC', pc), (965, 'SEGUNDO NAVEGADOR (PC)' if REHEARSAL else 'TABLET', tablet)):
            im = im.resize((950, round(950 * im.height / im.width)), Image.BILINEAR)
            d.text((x + 4, 200), label, font=font(38), fill=(255, 255, 255))
            canvas.paste(im, (x, 262))
        yield canvas


# El navegador avisa siempre que no puede guardar la build en cache por no ser HTTPS: no es una falla del juego.
BAD = re.compile(r'error|exception|desync|failed|FALLO|abort', re.I)
EXPECTED = re.compile(r'UnityCache')


def summary(logs):
    """Resumen de un segmento: resultados, FPS y lineas de error de cada registro."""
    out = []
    for name, body in logs:
        lines = body.splitlines()
        if name.endswith('_guion.log'):
            out += ['  ' + l[13:].split('[{')[0].strip() for l in lines if 'fin de la pelea' in l]
            for key, value in json.loads(body[body.index('\n{') + 1:]).items():   # el informe de video.js va al final
                perf = value.get('perf', value) if isinstance(value, dict) else {}
                if 'fps' in perf:
                    out.append(f"  {key}: {perf['fps']} fps, p95 {perf['p95']} ms")
        else:
            bad = [l for l in lines if BAD.search(l) and not EXPECTED.search(l)]
            out.append(f'  {name}: {len(lines)} lineas, {len(bad)} de error')
            out += ['    ' + l[:300] for l in bad]
            out += ['    ' + l for l in lines if re.search(r'result received|Split screen result', l)]
    return out


def main():
    with av.open(OUT, 'w') as out:
        stream = out.add_stream('libx264', rate=Fraction(FPS))
        stream.width, stream.height, stream.pix_fmt = W, H, 'yuv420p'
        stream.options = {'crf': '23', 'preset': 'veryfast'}

        def put(im):
            for packet in stream.encode(av.VideoFrame.from_image(im)):
                out.mux(packet)

        global SRC, TITLE
        total = 0
        text, index, skipped, number = [], [], [], 0
        for kind, title, folder in SEGMENTS:
            SRC, TITLE = folder, title
            if blank(kind):
                skipped.append(title)
                index.append(f'\nOMITIDO: {title} - la grabacion de la tablet no muestra el juego, hay que regrabar')
                continue
            number += 1
            at = total / FPS
            intro = card(f'{number}. {title}', 'Pantalla partida, dos jugadores en la tablet' if kind == 'split' else 'Internet: a la izquierda la PC, a la derecha la tablet')
            for _ in range(int(FPS * 2.5)):
                put(intro)
                total += 1
            for im in (split_scene if kind == 'split' else online_scene)():
                put(im)
                total += 1
            text.append(f"\n{'=' * 90}\nSEGMENTO {number}: {title}  (en el video desde {int(at // 60)}:{int(at % 60):02d})\n{'=' * 90}")
            logs = [(name, open(os.path.join(folder, name), encoding='utf-8', errors='replace').read()) for name in sorted(os.listdir(folder)) if name.endswith('.log')]
            text += [f'\n--- {name} ---\n{body}' for name, body in logs]
            index += [f'\n{number}. {title}  ({int(at // 60)}:{int(at % 60):02d} a {int(total / FPS // 60)}:{int(total / FPS % 60):02d} del video)'] + summary(logs)
        with open(os.path.splitext(OUT)[0] + '.txt', 'w', encoding='utf-8') as f:
            f.write('RESUMEN (los registros completos de cada equipo estan mas abajo; las horas son UTC)\n' + '\n'.join(index) + '\n' + '\n'.join(text))
        for packet in stream.encode():
            out.mux(packet)
    print('listo', OUT, round(total / FPS), 's')
    if skipped:
        sys.exit('FALTA REGRABAR: ' + ', '.join(skipped))


main()
