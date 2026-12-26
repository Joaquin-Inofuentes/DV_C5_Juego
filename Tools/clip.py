"""Clip de objetos: la grabacion de la tablet con el nombre de cada objeto al recogerlo.
python Tools/clip.py <carpeta de objetos.sh> <salida.mp4>"""
import json, os, sys, datetime
from fractions import Fraction
import av
from PIL import Image, ImageDraw, ImageFont

SRC, OUT = sys.argv[1], sys.argv[2]
FPS = 20
NAMES = {'Shotgun': 'ESCOPETA', 'MachineGun': 'AMETRALLADORA', 'Sniper': 'FRANCOTIRADOR', 'Rocket': 'COHETE', 'Triple': 'TRIPLE',
         'Health': 'VIDA +50', 'Speed': 'VELOCIDAD', 'Damage': 'DOBLE DANO', 'Teleport': 'TELETRANSPORTE'}
font = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 40)
meta = json.load(open(os.path.join(SRC, 'objetos.json')))
day = datetime.datetime.fromtimestamp(meta['started'], datetime.timezone.utc).date()
marks = [(n, datetime.datetime.combine(day, datetime.time.fromisoformat(t), datetime.timezone.utc).timestamp() - meta['started']) for n, t in meta['marks']]
start, end = max(0.0, marks[0][1] - 4), marks[-1][1] + 3


def frames():
    with av.open(os.path.join(SRC, 'objetos.mp4')) as c:
        first = None
        for f in c.decode(video=0):
            first = f.time if first is None else first
            im = f.to_image()
            if im.height > im.width:
                im = im.rotate(90, expand=True)
            yield f.time - first, im.resize((1280, round(1280 * im.height / im.width)), Image.BILINEAR)


with av.open(OUT, 'w') as out:
    stream, t, last = None, start, None
    for time, im in frames():
        while last is not None and t < min(time, end):
            picture = last.copy()
            d = ImageDraw.Draw(picture)
            current = [(i, n) for i, (n, at) in enumerate(marks) if at - 0.3 <= t < at + 1.6]
            if current:
                i, n = current[-1]
                text = f'{i + 1}/9  {NAMES[n]}'
                w = d.textlength(text, font=font)
                d.rectangle((640 - w / 2 - 18, 24, 640 + w / 2 + 18, 82), fill=(10, 14, 24))
                d.text((640 - w / 2, 30), text, font=font, fill=(255, 160, 50))
            if stream is None:
                stream = out.add_stream('libx264', rate=Fraction(FPS))
                stream.width, stream.height, stream.pix_fmt = picture.width, picture.height - picture.height % 2, 'yuv420p'
                stream.options = {'crf': '22', 'preset': 'veryfast'}
            for packet in stream.encode(av.VideoFrame.from_image(picture.crop((0, 0, stream.width, stream.height)))):
                out.mux(packet)
            t += 1 / FPS
        last = im
    for packet in stream.encode():
        out.mux(packet)
print('listo', round(end - start), 's', [(n, round(a - start, 1)) for n, a in marks])
