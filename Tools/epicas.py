"""Capturas "epicas" para la pagina: instantes reales del juego, acercados a la accion y titulados.
python Tools/epicas.py <carpeta_de_Tools/grabar.js> <carpeta_salida>"""
import os, sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT = os.path.join(ROOT, 'Assets/_Redes/Art/Fonts/ScienceGothic-ExtraBold.ttf')
W, H = 1920, 1080
# toma (de Tools/grabar.js), cuadro, centro de la accion (x, y), acercamiento, titulo, bajada, colores, arriba
SHOTS = [
    ('horda', 245, 0.5, 0.5, 1.15, '¡FUEGO!', 'QUE LA HORDA NO SE ACERQUE', ((255, 240, 90), (255, 90, 0)), False),
    ('general', 52, 0.6, 0.48, 1.15, 'JEFE FINAL', 'EL GENERAL DE HIERRO NO PERDONA', ((255, 120, 90), (190, 0, 20)), False),
    ('bandera', 37, 0.5, 0.52, 1.1, '¡ROBA LA BANDERA!', 'TÓMALA Y LLÉVALA A TU BASE', ((255, 245, 130), (255, 130, 0)), True),
    ('versus', 22, 0.42, 0.5, 1.2, 'CAOS TOTAL', 'SOBREVIVIENTES CONTRA INFECTADOS', ((200, 255, 90), (20, 160, 40)), False),
    ('escolta', 37, 0.5, 0.52, 1.2, '¡DEFIENDE AL VIP!', 'TODOS DISPARAN A LA LIMUSINA', ((150, 230, 255), (20, 100, 255)), True),
    ('ventisca', 52, 0.5, 0.5, 1.15, 'FRÍO MORTAL', 'LA HORDA NO SE CONGELA', ((235, 250, 255), (60, 160, 255)), True),
    ('horda', 105, 0.62, 0.48, 1.25, 'INFIERNO ZOMBIE', 'NO PARAN DE LLEGAR', ((255, 200, 80), (230, 30, 0)), False),
    ('juego_moba', 2, 0.45, 0.55, 1.6, '¡A LA CARGA!', 'MOBA: DERRIBA SU BASE', ((240, 170, 255), (130, 30, 230)), False),
]


NAMES = ['horda', 'rts', 'bandera', 'versus', 'escolta', 'ventisca', 'horda2', 'moba']   # los mismos archivos de siempre


def word(text, size, top, bottom, width):
    """Titulo de videojuego: degradado, borde grueso, brillo del color e inclinacion."""
    probe = ImageDraw.Draw(Image.new('L', (1, 1)))
    while probe.textlength(text, font=ImageFont.truetype(FONT, size)) > width:
        size -= 4
    f = ImageFont.truetype(FONT, size)
    box = probe.textbbox((0, 0), text, font=f, stroke_width=size // 9)
    pad = size // 2
    wh = (box[2] - box[0] + pad * 2, box[3] - box[1] + pad * 2)
    at = (pad - box[0], pad - box[1])

    def mask(stroke):
        m = Image.new('L', wh, 0)
        ImageDraw.Draw(m).text(at, text, font=f, fill=255, stroke_width=stroke, stroke_fill=255)
        return m

    layer = Image.new('RGBA', wh)
    glow = mask(size // 7).filter(ImageFilter.GaussianBlur(size // 6))
    layer.paste(bottom + (255,), (0, 0), glow)
    for stroke, color, drop in ((size // 9, (10, 6, 14), size // 14), (size // 9, (10, 6, 14), 0), (size // 24, (255, 255, 255), 0)):
        layer.paste(color + (255,), (0, drop), mask(stroke))
    ramp = np.linspace(0, 1, size)[:, None]
    colors = (np.array(top) * (1 - ramp) + np.array(bottom) * ramp).astype(np.uint8)
    grad = Image.new('RGB', wh, bottom)
    grad.paste(Image.fromarray(np.repeat(colors[:, None, :], wh[0], 1), 'RGB'), (0, pad))
    layer.paste(grad, (0, 0), mask(0))
    shear = 0.18
    return layer.transform((wh[0] + int(wh[1] * shear), wh[1]), Image.AFFINE, (1, shear, -wh[1] * shear, 0, 1, 0), Image.BICUBIC)


def make(name, frame, cx, cy, zoom, title, sub, colors, up):
    src = Image.open(os.path.join(SRC, name, '%04d.jpg' % frame)).convert('RGB')
    cw, ch = src.width / zoom, src.height / zoom
    x = min(max(cx * src.width - cw / 2, 0), src.width - cw)
    y = min(max(cy * src.height - ch / 2, 0), src.height - ch)
    im = src.resize((W, H), Image.LANCZOS, box=(x, y, x + cw, y + ch))
    im = ImageEnhance.Color(ImageEnhance.Contrast(im).enhance(1.14)).enhance(1.25)
    im = im.filter(ImageFilter.UnsharpMask(2, 80, 2))
    yy, xx = np.ogrid[-1:1:H * 1j, -1:1:W * 1j]
    edge = np.clip((np.sqrt(xx * xx + yy * yy) - 0.6) / 0.8, 0, 1)
    im = ImageChops.multiply(im, Image.fromarray((255 * (1 - 0.6 * edge)).astype(np.uint8), 'L').convert('RGB'))
    # Sombra detras del titulo.
    band = np.zeros(H, np.float32)
    band[:420] = np.linspace(225, 0, 420)
    if not up:
        band = band[::-1]
    im.paste((6, 6, 14), (0, 0), Image.fromarray(np.repeat(band.astype(np.uint8)[:, None], W, 1), 'L'))
    big = word(title, 190, colors[0], colors[1], 1560)
    ty = 160 if up else H - 215
    im.paste(big, ((W - big.width) // 2, ty - big.height // 2), big)
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype(FONT, 40)
    tw = d.textlength(sub, font=f)
    sy = 305 if up else H - 75
    d.polygon([(W / 2 - tw / 2 - 24, sy - 34), (W / 2 + tw / 2 + 44, sy - 34), (W / 2 + tw / 2 + 24, sy + 34), (W / 2 - tw / 2 - 44, sy + 34)], fill=(10, 8, 18), outline=colors[1], width=5)
    d.text((W / 2, sy), sub, font=f, fill=(255, 255, 255), anchor='mm')
    # Marca en una esquina libre.
    mark = word('ARENA DUEL', 46, (255, 190, 80), (255, 110, 10), 500)
    im.paste(mark, (10, H - mark.height + 6) if up else (10, -6), mark)
    return im


os.makedirs(OUT, exist_ok=True)
for n, shot_ in enumerate(SHOTS):
    make(*shot_).save(os.path.join(OUT, 'epica_%d_%s.jpg' % (n + 1, NAMES[n])), quality=92)
    print('listo', shot_[0])
