"""Retoca el render del menu (ArtBake): cielo de atardecer con ciudad, brillo de lava y disparos, y vineta.
python Tools/fondo.py  ->  Assets/_Redes/Art/UI/UI_MenuBackground.png"""
import random
from PIL import Image, ImageChops, ImageDraw, ImageFilter

random.seed(7)
src = Image.open('Respaldo/menu_render.png').convert('RGB')
W, H = src.size
HORIZON = 213

# cielo: del azul noche al naranja en el horizonte
sky = Image.new('RGB', (W, H))
d = ImageDraw.Draw(sky)
stops = [(0, (14, 18, 40)), (0.45, (60, 36, 74)), (0.75, (176, 70, 58)), (1, (255, 160, 66))]
for y in range(HORIZON + 1):
    t = y / HORIZON
    for (a, ca), (b, cb) in zip(stops, stops[1:]):
        if a <= t <= b:
            k = (t - a) / (b - a)
            d.line([(0, y), (W, y)], fill=tuple(int(ca[i] + (cb[i] - ca[i]) * k) for i in range(3)))
sun = Image.new('RGB', (W, H))
ImageDraw.Draw(sun).ellipse((W / 2 - 120, HORIZON - 90, W / 2 + 120, HORIZON + 150), fill=(255, 190, 90))
sky = ImageChops.screen(sky, sun.filter(ImageFilter.GaussianBlur(45)))
# dos hileras de edificios
d = ImageDraw.Draw(sky)
for color, tall, windows in (((74, 38, 62), 120, 0.03), ((28, 18, 34), 80, 0.08)):
    x = -10
    while x < W:
        w, h = random.randint(34, 92), random.randint(int(tall * 0.35), tall)
        d.rectangle((x, HORIZON - h, x + w, HORIZON + 2), fill=color)
        for wx in range(x + 6, x + w - 6, 11):
            for wy in range(HORIZON - h + 8, HORIZON - 8, 13):
                if random.random() < windows * 3:
                    d.rectangle((wx, wy, wx + 3, wy + 4), fill=(255, 196, 96))
        x += w + random.randint(-4, 10)

out = src.copy()
out.paste(sky.crop((0, 0, W, HORIZON)), (0, 0))


def glow(mask_of, radius, strength):
    light = Image.new('RGB', (W, H))
    light.putdata([p if mask_of(p) else (0, 0, 0) for p in src.getdata()])
    return light.filter(ImageFilter.GaussianBlur(radius)).point(lambda v: int(v * strength))


lava = glow(lambda p: p[0] > 230 and 70 < p[1] < 150 and p[2] < 60, 26, 0.75)
shots = glow(lambda p: p[0] > 230 and p[1] > 190 and p[2] < 120, 9, 2.6)
out = ImageChops.screen(ImageChops.screen(out, lava), shots)

# chispas y brasas
sparks = Image.new('RGB', (W, H))
d = ImageDraw.Draw(sparks)
for _ in range(240):
    x, y, r = random.uniform(0, W), random.triangular(120, H, H * 0.8), random.uniform(0.6, 2.4)
    d.ellipse((x - r, y - r, x + r, y + r), fill=(255, random.randint(120, 210), 60))
out = ImageChops.screen(out, ImageChops.screen(sparks, sparks.filter(ImageFilter.GaussianBlur(4))))

# vineta: los bordes se apagan y el centro (botones) queda un poco mas oscuro
shade = Image.new('L', (W, H), 90)
ImageDraw.Draw(shade).ellipse((-W * 0.12, -H * 0.2, W * 1.12, H * 1.15), fill=255)
shade = shade.filter(ImageFilter.GaussianBlur(130))
out = ImageChops.multiply(out, Image.merge('RGB', (shade, shade, shade)))
out = out.point(lambda v: min(255, int(255 * (v / 255) ** 0.78)))   # el menu le pone un velo oscuro encima
out.save('Assets/_Redes/Art/UI/UI_MenuBackground.png')
