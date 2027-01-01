"""GIF de accion para la portada de itch (630x500, menos de 3 MB, en bucle) a partir de Tools/grabar.js.
python Tools/gif.py <carpeta_grabada> <carpeta_salida>"""
import glob, os, subprocess, sys, tempfile
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

REC, OUT = sys.argv[1], sys.argv[2]
W, H, FPS, LIMIT = 630, 500, 12, 3_000_000
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, 'Assets/_Redes/Art/Fonts/ScienceGothic-ExtraBold.ttf')
ORANGE, WHITE = (255, 138, 28), (255, 255, 255)
# (toma, primer cuadro de la grabacion, segundos, cartel)
CUTS = [('horda', 250, 0.9, '¡ZOMBIES!'), ('cerca', 20, 0.8, '¡FUEGO!'), ('bandera', 20, 0.8, '¡ROBA LA BANDERA!'),
        ('ventisca', 20, 0.8, '60 MAPAS'), ('jefe', 20, 0.8, 'JEFES'), ('moba', 20, 0.7, 'DERRIBA SU BASE')]
COVER = ('horda', 250)


def font(size):
    return ImageFont.truetype(FONT, size)


def frame(name, index, zoom=1.0):
    files = sorted(glob.glob(os.path.join(REC, name, '*.jpg')))
    if not files:
        raise SystemExit('falta la toma ' + name)
    im = Image.open(files[min(index, len(files) - 1)]).convert('RGB')
    cw, ch = im.height * W / H / zoom, im.height / zoom
    x, y = (im.width - cw) / 2, (im.height - ch) / 2
    im = im.resize((W, H), Image.LANCZOS, box=(x, y, x + cw, y + ch))
    return ImageEnhance.Color(ImageEnhance.Contrast(im).enhance(1.1)).enhance(1.18)


def write(im, text, y, size, color=WHITE):
    """Texto centrado con borde; se achica hasta entrar en el ancho."""
    d = ImageDraw.Draw(im)
    while d.textlength(text, font=font(size)) > W * 0.9:
        size -= 2
    d.text((W / 2, y), text, font=font(size), fill=color, anchor='mm', stroke_width=max(3, size // 11), stroke_fill=(10, 8, 18))


def title(im, lines):
    veil = Image.new('L', (W, H), 0)
    ImageDraw.Draw(veil).rectangle([0, H * 0.56, W, H], fill=170)
    im.paste((8, 8, 16), (0, 0), veil.filter(ImageFilter.GaussianBlur(40)))
    for text, y, size, color in lines:
        write(im, text, y, size, color)
    return im


def frames():
    cover = title(frame(*COVER), [('ARENA DUEL', 370, 86, ORANGE), ('ZOMBIES · ONLINE · GRATIS', 445, 32, WHITE)])
    for _ in range(int(FPS * 0.9)):
        yield cover
    for name, start, seconds, word in CUTS:
        for i in range(int(seconds * FPS)):
            im = frame(name, start + i * 30 // FPS, 1.0 + 0.12 * max(0.0, 1 - i / 4))
            if i == 0:
                im = Image.blend(im, Image.new('RGB', im.size, WHITE), 0.45)
            write(im, word, 425, 66 if i > 1 else 80, ORANGE if i < 2 else WHITE)
            yield im
    end = ImageEnhance.Brightness(frame(*COVER).filter(ImageFilter.GaussianBlur(6))).enhance(0.45)
    write(end, 'ARENA DUEL', 190, 90, ORANGE)
    write(end, '¡JUEGA GRATIS!', 285, 52)
    write(end, '9 MODOS · 8 JUGADORES', 350, 34)
    for _ in range(int(FPS * 1.1)):
        yield end


def main():
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, 'ArenaDuel_accion.gif')
    with tempfile.TemporaryDirectory() as tmp:
        for n, im in enumerate(frames()):
            im.save(os.path.join(tmp, '%04d.png' % n))
        # Menos colores (y al final menos cuadros) hasta entrar en el limite de itch.
        for colors, fps in ((200, 12), (128, 12), (96, 10), (64, 10), (48, 8)):
            subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', str(FPS), '-i', os.path.join(tmp, '%04d.png'), '-vf',
                            f'fps={fps},split[a][b];[a]palettegen=max_colors={colors}:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle',
                            '-loop', '0', out], check=True)
            if os.path.getsize(out) <= LIMIT:
                break
    print('listo', out, round(os.path.getsize(out) / 1e6, 2), 'MB', colors, 'colores', fps, 'fps')


main()
