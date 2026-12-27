"""Divide el video de todos los modos en partes que se puedan mandar (menos de 30 MB), cortando entre modos.
python Tools/partes.py <carpeta_grabaciones> <video> <carpeta_salida>"""
import json, os, sys
from fractions import Fraction
import av

REC, SRC, OUT = sys.argv[1:4]
PARTS = [('1_versus', ['teams', 'solo', 'flags', 'limo']), ('2_supervivencia_y_campana_1-2', ['supervivencia', 'c0', 'c1']),
         ('3_campana_3-6', ['c2', 'c3', 'c4', 'c5']), ('4_pantalla_partida_y_en_linea', ['split', 'online'])]
FPS = 20


def seconds(case):   # placa de entrada (2 s) + partida + placa final (1,5 s), como en peli.py
    frames = json.load(open(os.path.join(REC, case, 'frames.json'), encoding='utf-8'))['frames']
    return 2 + int((frames[-1][1] - frames[0][1]) * 30) / 30 + 1.5


def cut(name, start, end):
    path = os.path.join(OUT, f'ArenaDuel_modos_parte{name}.mp4')
    with av.open(SRC) as a, av.open(path, 'w') as b:
        video = b.add_stream('libx264', rate=Fraction(FPS))
        video.width, video.height, video.pix_fmt = 854, 480, 'yuv420p'
        video.options = {'crf': '30', 'preset': 'medium'}
        audio = b.add_stream('aac', rate=44100, layout='mono')
        audio.bit_rate = 64000
        a.seek(int(start * 1e6))
        n, next_t = 0, start
        for frame in a.decode(video=0):
            if frame.time >= end:
                break
            if frame.time + 1e-6 < next_t:
                continue
            next_t += 1 / FPS
            small = frame.reformat(854, 480, 'yuv420p')
            small.pts, small.time_base = n, Fraction(1, FPS)
            n += 1
            for p in video.encode(small):
                b.mux(p)
        for p in video.encode():
            b.mux(p)
        a.seek(int(start * 1e6))
        for frame in a.decode(audio=0):
            if frame.time >= end:
                break
            if frame.time < start:
                continue
            frame.pts = None
            for p in audio.encode(frame):
                b.mux(p)
        for p in audio.encode():
            b.mux(p)
    print(os.path.basename(path), round(n / FPS), 's', round(os.path.getsize(path) / 1048576, 1), 'MB')


with av.open(SRC) as c:
    total = c.duration / 1e6
# peli.py escribe a 30 cuadros por segundo: placa general de 3 s y despues los modos en orden.
at = 3.0
start = 0.0
for i, (name, cases) in enumerate(PARTS):
    at += sum(seconds(c) for c in cases)
    end = total if i == len(PARTS) - 1 else at
    cut(name, start, end)
    start = end
