#!/usr/bin/env python3
"""Mide los clips que el juego usa y los 3 sintetizados. Uso: medir_audio.py <carpeta de CSV y WAV>

Escribe audio.csv y audio_criterios.csv y comprueba V7.3 y V8.1 a V8.4 de Docs/GRAFICAS_PROPUESTA.md.
"""
import csv, pathlib, subprocess, sys
import numpy as np

ROOT = pathlib.Path(__file__).resolve().parents[2]
ASSETS = ROOT / 'Assets'
RATE = 22050
WINDOW = RATE // 20                      # 50 ms
BAND = (2500, 5500)                      # Kumar et al. 2008, JASA 124(6): zona de sonidos desagradables
PEAK_MAX, SPREAD_MAX, BAND_MAX, MIX_MAX = -1.0, 6.0, 15.0, -3.0   # criterios propios
SYNTH = ('fail', 'punch', 'spree', 'tick', 'levelup', 'rankup', 'rankdown', 'go')
MUSIC, SHOTS, ALERTS, CODE = 'Música', 'Disparos y golpes', 'Avisos', 'Hechos por código'


def used_clips():
    """Clips cuyo guid aparece en un prefab, escena o asset, o que estan en una carpeta Resources."""
    refs = ''.join(p.read_text(errors='ignore') for ext in ('*.prefab', '*.unity', '*.asset') for p in ASSETS.rglob(ext))
    found = []
    for path in sorted((ASSETS / '_Redes').rglob('*')):
        if path.suffix.lower() not in ('.wav', '.mp3', '.ogg'):
            continue
        meta = pathlib.Path(str(path) + '.meta')
        guid = next((l.split()[1] for l in meta.read_text().splitlines() if l.startswith('guid:')), None) if meta.exists() else None
        if 'Resources' in path.parts or (guid and guid in refs):
            found.append(path)
    return found


def group(name):
    if any(k in name for k in ('Music', 'Match', 'BGM', 'Ambien')):
        return MUSIC
    if any(name.startswith(k) for k in ('Shot', 'Shoot', 'Hit', 'TakeDamage', 'ObstacleHit', 'Bomb')):
        return SHOTS
    return ALERTS


def repeated(name):
    """Los que mas se repiten: disparos, golpe y dano recibido."""
    return name == 'Hit' or name.startswith('Shot') or name.startswith('TakeDamage')


def db(x):
    return 20 * np.log10(max(x, 1e-9))


def measure(path):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-ac', '1', '-ar', str(RATE), '-f', 'f32le', '-'],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(raw, dtype=np.float32).astype(np.float64)
    n = min(WINDOW, len(x))
    energy = np.concatenate(([0.0], np.cumsum(x * x)))
    loudest = np.sqrt(max(np.max(energy[n:] - energy[:-n]), 0) / n)
    power = np.abs(np.fft.rfft(x)) ** 2
    freq = np.fft.rfftfreq(len(x), 1 / RATE)
    share = 100 * power[(freq >= BAND[0]) & (freq <= BAND[1])].sum() / max(power.sum(), 1e-20)
    return len(x) / RATE, db(np.max(np.abs(x))), db(loudest), share


def main(folder):
    folder = pathlib.Path(folder)
    used = used_clips()
    clips = [(p, group(p.stem)) for p in used] + [(folder / f'{n}.wav', CODE) for n in SYNTH]
    rows = [(p.stem, g, *measure(p)) for p, g in clips]
    with open(folder / 'audio.csv', 'w', newline='') as f:
        w = csv.writer(f)
        w.writerow(['file', 'group', 'seconds', 'peak_db', 'loud_db', 'band_pct'])
        w.writerows([r[0], r[1], f'{r[2]:.3f}', f'{r[3]:.2f}', f'{r[4]:.2f}', f'{r[5]:.2f}'] for r in rows)
    with open(folder / 'audio_criterios.csv', 'w', newline='') as f:
        w = csv.writer(f)
        w.writerow(['name', 'value'])
        w.writerows([['peak_max', PEAK_MAX], ['spread_max', SPREAD_MAX], ['band_max', BAND_MAX],
                     ['band_low', BAND[0]], ['band_high', BAND[1]],
                     ['repeated', ';'.join(r[0] for r in rows if repeated(r[0]))]])

    failed = []

    def check(name, ok, detail):
        print(('OK    ' if ok else 'FALLA ') + name + '  ' + detail)
        if not ok:
            failed.append(name)

    voices = list(csv.DictReader(open(folder / 'voces.csv')))
    voiced = {p.stem for p in used if 'Voices' in p.parts}   # de a una: no se suman entre si
    effect = max((r for r in rows if r[1] != MUSIC and r[0] not in voiced), key=lambda r: r[4])
    mix = effect[4] + float(voices[-1]['sum_db'])
    check('V7.3', mix <= MIX_MAX, f'{effect[0]} {effect[4]:.1f} dBFS + 12 sonidos = {mix:.1f} dBFS (limite {MIX_MAX})')
    names = [r[0] for r in rows]
    check('V8.1', len(rows) == len(used) + len(SYNTH) and len(set(names)) == len(names),
          f'{len(rows)} filas: {len(used)} archivos usados + {len(SYNTH)} sintetizados')
    top = max(rows, key=lambda r: r[3])
    check('V8.2', top[3] <= PEAK_MAX, f'pico mas alto {top[3]:.1f} dBFS ({top[0]})')
    loud = [r[4] for r in rows if repeated(r[0])]
    check('V8.3', max(loud) - min(loud) <= SPREAD_MAX,
          f'disparos, golpe y dano: {max(loud):.1f} a {min(loud):.1f} dBFS, diferencia {max(loud) - min(loud):.1f} dB')
    rough = max(rows, key=lambda r: r[5])
    check('V8.4', rough[5] <= BAND_MAX, f'mas energia en 2,5-5,5 kHz: {rough[5]:.1f} % ({rough[0]})')
    return 1 if failed else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1]))
