"""Copia liviana de un video (para que entre en GitHub). python Tools/reducir.py entrada salida ancho alto fps crf"""
import sys
from fractions import Fraction
import av

src, dst, w, h, fps, crf = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), sys.argv[6]
with av.open(src) as a, av.open(dst, 'w') as b:
    video = b.add_stream('libx264', rate=Fraction(fps))
    video.width, video.height, video.pix_fmt = w, h, 'yuv420p'
    video.options = {'crf': crf, 'preset': 'medium'}
    audio = b.add_stream('aac', rate=44100, layout='mono')
    audio.bit_rate = 64000
    next_t, n = 0.0, 0
    for frame in a.decode(video=0):
        if frame.time + 1e-6 < next_t:
            continue
        next_t += 1 / fps
        small = frame.reformat(w, h, 'yuv420p')
        small.pts, small.time_base = n, Fraction(1, fps)
        n += 1
        for p in video.encode(small):
            b.mux(p)
    for p in video.encode():
        b.mux(p)
    a.seek(0)
    for frame in a.decode(audio=0):
        frame.pts = None
        for p in audio.encode(frame):
            b.mux(p)
    for p in audio.encode():
        b.mux(p)
