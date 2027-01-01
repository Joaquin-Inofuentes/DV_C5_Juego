#!/usr/bin/env python3
"""Dibuja las 8 graficas de Docs/graficas. Uso: plot.py <salida> <carpeta de CSV>

Solo lee CSV: ninguna formula ni numero del juego esta escrito aqui.
"""
import csv, pathlib, sys
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.lines import Line2D
from matplotlib.ticker import FuncFormatter

OUT, DATA = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
BLUE, ORANGE, GREEN, YELLOW, PINK, ADJUST, TEAM = '#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17', '#6a4ce2'
INK, SOFT, REF, ZONE = '#1c1c1c', '#6b6b6b', '#999999', '#f1f1f1'
MODEL = 'Modelo: sale de Balance/… con una entrada fija. No es una partida medida.'
SIMULATED = 'SIMULADO: la vida del equipo y las bajas son inventadas para el ejemplo.'
VOICES = 'Cálculo a partir de Balance/AudioRules.cs. Supone sonidos que no se suman en fase.'
MEASURED = 'Medido con ffmpeg sobre los archivos que usa el juego.'
NAMES = {
    'MenuMusic': 'Música del menú', 'MatchCalm': 'Música calma', 'MatchAction': 'Música de acción',
    'Shot1': 'Disparo 1', 'Shot2': 'Disparo 2', 'Shot3': 'Disparo 3', 'Hit': 'Golpe', 'Bomb': 'Bomba',
    'ObstacleHit': 'Golpe a obstáculo', 'TakeDamage1': 'Daño recibido 1', 'TakeDamage2': 'Daño recibido 2',
    'TakeDamage3': 'Daño recibido 3', 'TakeDamage4': 'Daño recibido 4', 'UiClick': 'Clic', 'Reloading': 'Recarga',
    'Win': 'Victoria', 'Lose': 'Derrota', 'fail': 'No se puede', 'punch': 'Puñetazo', 'spree': 'Sube la racha', 'tick': 'Contador', 'levelup': 'Sube de nivel', 'rankup': 'Sube de puesto', 'rankdown': 'Baja de puesto', 'go': 'A la siguiente',
}
plt.rcParams.update({
    'font.family': 'DejaVu Sans', 'font.size': 11, 'axes.edgecolor': '#cccccc', 'axes.labelcolor': SOFT,
    'xtick.color': SOFT, 'ytick.color': SOFT, 'text.color': INK, 'axes.spines.top': False,
    'axes.spines.right': False, 'axes.grid': True, 'grid.color': '#ececec', 'axes.titlesize': 11,
    'axes.titleweight': 'bold', 'axes.titlelocation': 'left', 'legend.frameon': False, 'lines.linewidth': 2,
    'axes.axisbelow': True,
})


def table(name):
    return list(csv.DictReader(open(DATA / f'{name}.csv', encoding='utf-8')))


def load(name):
    rows = table(name)
    return {k: [float(r[k]) for r in rows] for k in rows[0]}


K = {r['name']: float(r['value']) for r in table('constantes')}


def num(v, decimals=2):
    return f'{v:.{decimals}f}'.replace('.', ',').replace('-', '−')


def short(v):
    return f'{round(v, 4):g}'.replace('.', ',').replace('-', '−')


def pct(v):
    return short(round(v * 100, 2))


COMMA = FuncFormatter(lambda v, _: short(v))


def commas(ax):
    ax.xaxis.set_major_formatter(COMMA)
    ax.yaxis.set_major_formatter(COMMA)


def figure(width, height, title, subtitle=None):
    """Figura con titulo (y subtitulo) arriba a la izquierda. Devuelve la figura y la altura libre."""
    fig = plt.figure(figsize=(width, height))
    fig.text(0.15 / width, 1 - 0.15 / height, title, fontsize=13, fontweight='bold', va='top')
    if subtitle:
        fig.text(0.15 / width, 1 - 0.48 / height, subtitle, fontsize=10, color=SOFT, va='top')
    return fig


def area(fig, left, right, bottom, top, **kw):
    """Rejilla con margenes en pulgadas."""
    w, h = fig.get_size_inches()
    return fig.add_gridspec(left=left / w, right=1 - right / w, bottom=bottom / h, top=1 - top / h, **kw)


def footer(fig, text, x=0.15):
    w, h = fig.get_size_inches()
    fig.text(x / w, 0.1 / h, text, fontsize=9, color=SOFT, va='bottom')


def save(fig, name):
    fig.savefig(OUT / f'{name}.png', dpi=150, facecolor='white')
    plt.close(fig)


def hline(ax, y, ls=':', lw=1):
    ax.axhline(y, color=REF, ls=ls, lw=lw, zorder=1.5)


def side(ax, x, y, text, dx=6, size=10, color=INK, **kw):
    ax.annotate(text, (x, y), xytext=(dx, 0), textcoords='offset points', va=kw.pop('va', 'center'),
                fontsize=size, color=color, annotation_clip=False, **kw)


def progress_chart():
    fig = figure(11, 7.4, '1. Con el tiempo: más vida, más rápidos, más enemigos y pegan menos',
                 f'Línea: equipo entre {pct(K["comfort_low"])} y {pct(K["comfort_high"])} % de vida. '
                 'Banda: de un equipo muy golpeado a uno intacto.')
    grid = area(fig, 0.55, 0.65, 0.85, 1.15, nrows=2, ncols=3, wspace=0.46, hspace=0.42)
    runs = {n: load(n) for n in ('medio', 'fuerte', 'debil', 'bots_medio', 'bots_fuerte', 'bots_debil')}
    panels = [('Vida', 'health', BLUE, ''), ('Velocidad', 'speed', ORANGE, ''), ('Daño por golpe', 'damage', GREEN, ''),
              ('Enemigos por oleada', 'wave', YELLOW, ''), ('Ritmo de aparición (media)', 'spawn', YELLOW, ''),
              ('Puntería y reflejos de los bots', 'bots', PINK, 'bots_')]
    for i, (title, key, color, prefix) in enumerate(panels):
        ax = fig.add_subplot(grid[i // 3, i % 3])
        mid, low, high = (runs[prefix + n] for n in ('medio', 'debil', 'fuerte'))
        x = [t / 60 for t in mid['t']]
        flat = all(abs(a - b) < 0.001 and abs(a - c) < 0.001 for a, b, c in zip(mid[key], low[key], high[key]))
        if not flat:
            ax.fill_between(x, [min(v) for v in zip(low[key], mid[key], high[key])],
                            [max(v) for v in zip(low[key], mid[key], high[key])], color=color, alpha=0.2, lw=0)
        hline(ax, 1, '-')
        ax.plot(x, mid[key], color=color, lw=2.8)
        end = mid[key][-1]
        ax.set(title=title, ylim=(0.4, 2.2), xlim=(0, x[-1]), xticks=[0, 1, 2, 3] if prefix else [0, 5, 10, 15])
        ax.set_yticks([0.4, 0.7, 1.0, 1.3, 1.6, 1.9, 2.2])
        commas(ax)
        side(ax, x[-1], end, f'×{num(end)}', fontweight='bold')
        for v in (low[key][-1], high[key][-1]):
            if abs(v - end) >= 0.07:
                # separado de la etiqueta central para que no se toquen
                y = end + max(abs(v - end), 0.15) * (1 if v > end else -1)
                side(ax, x[-1], y, f'×{num(v)}', size=8.5, color=SOFT)
        if flat:
            ax.text(x[-1] / 2, 1.95, 'igual para todos', ha='center', fontsize=10, color=SOFT)
        if prefix:
            ax.text(x[-1] / 2, 2.03, 'partida de 3 minutos', ha='center', fontsize=10, color=SOFT)
        if i >= 3:
            ax.set_xlabel('minutos')
    footer(fig, MODEL)
    save(fig, '1_progreso')


def adjust_chart():
    d = load('escalon')
    t, team, adj = d['t'], [v * 100 for v in d['team']], d['adjust']
    steps = [t[i] for i in range(1, len(t)) if d['team'][i] != d['team'][i - 1]]
    peak = max(a for x, a in zip(t, adj) if x <= steps[1])
    up = next(x for x, a in zip(t, adj) if a >= peak - 0.005)
    floor = min(a for x, a in zip(t, adj) if x >= steps[1])
    down = next(x for x, a in zip(t, adj) if x >= steps[1] and a <= floor + 0.02)
    about = lambda v: int(5 * round(v / 5))
    fig = figure(11, 6.4, '2. El ajuste aprieta despacio y afloja rápido (simulado)')
    grid = area(fig, 0.9, 0.4, 0.95, 0.65, nrows=2, ncols=1, height_ratios=[1, 2.4], hspace=0.12)
    top = fig.add_subplot(grid[0])
    top.axhspan(K['comfort_low'] * 100, K['comfort_high'] * 100, color='#e9e9e9', lw=0)
    top.text(199, (K['comfort_low'] + K['comfort_high']) * 50, 'zona cómoda', ha='right', va='center', fontsize=9, color=SOFT)
    top.plot(t, team, color=TEAM, drawstyle='steps-post')
    top.set(ylim=(0, 112), ylabel='vida del\nequipo (%)', yticks=[0, 50, 100], xlim=(0, t[-1]))
    for x, y, text in ((20, team[0], 'vida del equipo'),):
        top.text(x, y - 7, text, ha='center', va='top', fontsize=10)
    top.tick_params(labelbottom=False)
    ax = fig.add_subplot(grid[1], sharex=top)
    ax.axvspan(0, K['grace'], color='#e9e9e9', lw=0)
    ax.text(K['grace'] / 2, max(adj) + 0.045, f'{short(K["grace"])} s de gracia', ha='center', fontsize=9.5, color=SOFT)
    hline(ax, 1, '-')
    for v in (min(adj), max(adj)):
        hline(ax, v)
        side(ax, t[-1], v, num(v), dx=4, size=9.5, color=SOFT)
    ax.plot(t, adj, color=ADJUST, lw=2.6)
    ax.set(ylim=(min(adj) - 0.08, max(adj) + 0.08), ylabel='ajuste', xlabel='segundos', xticks=range(0, 201, 20))
    commas(ax)
    ax.text(12, 1.015, 'ajuste', fontsize=10)
    arrow = dict(arrowstyle='->', color=SOFT, lw=1)
    mid = (steps[0] + up) / 2
    ax.annotate(f'sube en ~{about(up - steps[0])} s', (mid, adj[t.index(round(mid * 2) / 2)]), xytext=(mid + 24, 1.06),
                arrowprops=arrow, fontsize=10.5, ha='center')
    mid = (steps[1] + down) / 2
    ax.annotate(f'baja en ~{about(down - steps[1])} s', (mid, adj[t.index(round(mid * 2) / 2)]), xytext=(mid + 27, 0.95),
                arrowprops=arrow, fontsize=10.5, ha='center')
    footer(fig, SIMULATED)
    save(fig, '2_ajuste')


def match_chart():
    d = load('partido')
    x = [v / 60 for v in d['t']]
    fig = figure(12, 9.2, '3. Partida simulada: cuando el equipo cae, el juego afloja en segundos y vuelve a apretar de a poco')
    grid = area(fig, 0.85, 2.2, 0.9, 0.85, nrows=3, ncols=1, height_ratios=[1, 1, 1.45], hspace=0.28)
    a = fig.add_subplot(grid[0])
    a.axhspan(K['comfort_low'] * 100, K['comfort_high'] * 100, color='#e9e9e9', lw=0)
    a.plot(x, [v * 100 for v in d['team']], color=REF, lw=0.9)
    a.plot(x, [v * 100 for v in d['smooth']], color=TEAM, lw=2.2)
    downs = [(xx, s * 100) for xx, s, n in zip(x, d['smooth'], d['downs']) if n > 0]
    a.plot([p[0] for p in downs], [104] * len(downs), 'v', color=INK, ms=7, clip_on=False)
    a.annotate('caído', (downs[-1][0], 104), xytext=(10, 0), textcoords='offset points', va='center', fontsize=10)
    a.set(ylim=(0, 112), yticks=[0, 50, 100], ylabel='vida %')
    a.set_title('Vida del equipo (%)')
    side(a, x[-1], d['smooth'][-1] * 100 + 8, 'suavizada (violeta)', size=10)
    side(a, x[-1], d['smooth'][-1] * 100 - 8, 'dato crudo (gris)', size=10)
    a.text(9.95, (K['comfort_low'] + K['comfort_high']) * 50, 'zona cómoda', ha='right', va='center', fontsize=9, color=SOFT)
    b = fig.add_subplot(grid[1], sharex=a)
    hline(b, 1, '-')
    for v in (K['lowest'], K['highest']):
        hline(b, v)
        side(b, x[-1], v, f'límite {num(v)}', size=9.5, color=SOFT)
    b.plot(x, d['adjust'], color=ADJUST, lw=2.4)
    b.set(ylim=(0.6, 1.25), ylabel='ajuste')
    b.set_title('Ajuste')
    side(b, x[-1], d['adjust'][-1], f'Ajuste ×{num(d["adjust"][-1])}')
    c = fig.add_subplot(grid[2], sharex=a)
    hline(c, 1, '-')
    for label, key, color in (('Vida', 'health', BLUE), ('Velocidad', 'speed', ORANGE), ('Daño', 'damage', GREEN),
                              ('Ritmo de aparición', 'spawn', YELLOW)):
        c.plot(x, d[key], color=color)
        side(c, x[-1], d[key][-1], f'{label} ×{num(d[key][-1])}')
    c.set(ylim=(0.4, 2.0), xlim=(0, 10), xticks=range(0, 11), ylabel='multiplicador', xlabel='minutos')
    c.set_title('Enemigos (multiplicador final)')
    for ax in (a, b, c):
        commas(ax)
    for ax in (a, b):
        ax.tick_params(labelbottom=False)
    footer(fig, SIMULATED)
    save(fig, '3_partida')


def pace_chart():
    d = load('ritmo')
    s, p = d['s'], d['pace']
    wave, build, peak = K['wave'], K['build'], K['peak']
    cycle = [v for x, v in zip(s, p) if x < wave]
    mean = sum(cycle) / len(cycle)
    fig = figure(11, 4.8, '4. Dentro de cada oleada: sube, pico corto y respiro')
    ax = fig.add_subplot(area(fig, 0.85, 0.3, 0.95, 0.65)[0])
    phases = (('sube', 0, build), ('pico', build, build + peak), ('respiro', build + peak, wave))
    for i, (name, a, b) in enumerate(phases):
        ax.axvspan(a, b, color='#f4f4f4' if i % 2 == 0 else '#e8e8e8', lw=0)
        ax.text((a + b) / 2, 1.88, f'{name} · {short(b - a)} s', ha='center', va='center', fontsize=10)
    hline(ax, 1, ':', 1.3)
    ax.text(2 * wave - 17, 0.96, f'media del ciclo = {num(mean)}', ha='right', va='top', fontsize=9.5, color=SOFT)
    ax.plot(s, p, color=YELLOW, lw=2.6)
    at = lambda x: p[min(range(len(s)), key=lambda i: abs(s[i] - x))]
    for x, y, text in ((1.6, at(0) - 0.12, f'×{short(round(at(0), 2))}'),
                       (build - 2.2, at(build - 0.1) + 0.1, f'×{short(round(at(build - 0.1), 1))}'),
                       (build + peak / 2, at(build + peak / 2) + 0.08, f'×{short(round(at(build + peak / 2), 2))}'),
                       ((build + peak + wave) / 2, at(wave - 1) - 0.14, f'×{short(round(at(wave - 1), 2))}')):
        ax.text(x, y, text, ha='center', va='center', fontsize=10.5)
    ax.set(xlim=(0, 2 * wave), ylim=(0, 2), xticks=range(0, int(2 * wave) + 1, 8),
           xlabel='segundos desde que empieza la oleada', ylabel='ritmo de aparición')
    ax.grid(False)
    commas(ax)
    footer(fig, MODEL)
    save(fig, '4_ritmo')


def target_chart():
    d = load('objetivo')
    h = [v * 100 for v in d['health']]
    low, high = K['comfort_low'] * 100, K['comfort_high'] * 100
    fig = figure(11, 5.2, '5. Sube un poco si el equipo está entero y baja más si está golpeado')
    ax = fig.add_subplot(area(fig, 0.85, 2.1, 0.95, 0.65)[0])
    ax.axvspan(low, high, color=ZONE, lw=0)
    ax.text((low + high) / 2, 1.183, 'zona cómoda:\nno se toca nada', ha='center', va='center', fontsize=9.5, color=SOFT)
    hline(ax, 1, '-')
    for v, va, dy in ((K['highest'], 'bottom', 0.004), (K['lowest'], 'top', -0.006)):
        hline(ax, v)
        ax.text(1, v + dy, num(v), va=va, fontsize=9.5, color=SOFT)
    for key, label, lw, ls in (('d0', 'sin caídos', 3.2, '-'), ('d1', '1 caído reciente', 2.2, '--'), ('d2', '2 caídos recientes', 1.8, ':')):
        ax.plot(h, d[key], color=ADJUST, lw=lw, ls=ls)
        side(ax, h[-1], d[key][-1], f'{label} ×{num(d[key][-1])}')
    ax.set(xlim=(0, 100), ylim=(0.65, 1.2), xticks=range(0, 101, 10),
           xlabel='vida media del equipo, suavizada (%)', ylabel='ajuste al que apunta')
    commas(ax)
    footer(fig, MODEL)
    save(fig, '5_objetivo')


def streak_chart():
    r, d = load('racha'), load('racha_tiempo')
    every, window, fade = K['streak_every'], K['streak_seconds'], K['fade']
    fig = figure(12, 5.3, f'6. Cada {short(every)} bajas seguidas: un poco más rápido, por un rato',
                 f'Se suma al combo (+{pct(K["combo_haste"])} %) y al frenesí (+{pct(K["frenzy_haste"])} %); '
                 f'entre todos nunca pasan de +{pct(K["max_haste"] - 1)} %.')
    grid = area(fig, 0.8, 0.25, 1.0, 1.25, nrows=1, ncols=2, width_ratios=[1, 1.45], wspace=0.08)
    a = fig.add_subplot(grid[0])
    a.step(r['spree'], [v * 100 for v in r['bonus']], where='post', color=BLUE, lw=2.6)
    for tier in range(1, int(K['max_tier']) + 1):
        value = tier * K['speed_per_tier'] * 100
        a.annotate(f'+{short(round(value, 2))} %', (tier * every, value), xytext=(3, 5), textcoords='offset points', fontsize=10.5)
    a.set(xlim=(0, 25), ylim=(0, 28), xticks=range(0, 26, 5), xlabel='bajas seguidas',
          ylabel='velocidad y cadencia extra (%)')
    a.set_title('Cuánto')
    b = fig.add_subplot(grid[1], sharey=a)
    t, bonus = d['t'], [v * 100 for v in d['bonus']]
    b.plot(t, bonus, color=BLUE, lw=2.4)
    kills = [x for x, k in zip(t, d['kill']) if k > 0]
    b.vlines(kills, 0, 1.1, color=INK, lw=1.2)
    b.set(xlim=(0, 80), xticks=range(0, 81, 10), xlabel='segundos')
    b.set_title('Cuánto dura (simulado)')
    b.tick_params(labelleft=False)
    # ultima baja antes de la pausa larga
    last = next(k for k, n in zip(kills, kills[1:]) if n - k > window)
    again = next(k for k in kills if k > last)
    fifth = kills[int(every) - 1]
    arrow = dict(arrowstyle='->', color=SOFT, lw=1)
    at = lambda x: bonus[min(range(len(t)), key=lambda i: abs(t[i] - x))]

    def note(text, point, where, ha='center'):
        b.annotate(text, point, xytext=where, ha=ha, va='center', fontsize=9.5, arrowprops=arrow)

    note(f'cada nivel entra\nen {short(K["rise"])} s', (fifth + K['rise'] / 2, at(fifth + K['rise'] / 2)), (9, 16))
    note(f'{short(window - fade)} s sin bajas:\nempieza a apagarse', (last + window - fade, at(last + window - fade)), (29, 26.3))
    note(f'{short(window)} s: se pierde', (last + window, 1.4), (61, 18))
    note('la racha empieza\nde nuevo', (again, 1.4), (66, 11))
    for ax in (a, b):
        commas(ax)
    b.text(14, 2.0, 'marcas = bajas', fontsize=8.5, color=SOFT)
    footer(fig, MODEL.replace('. No es', '.\nNo es'))
    footer(fig, SIMULATED.replace('son inventadas', 'son\ninventadas'), x=a.figure.get_size_inches()[0] * b.get_position().x0)
    save(fig, '6_racha')


def voices_chart():
    d = load('voces')
    n = d['n']
    fig = figure(11, 5.3, '7. Cuantos más sonidos, más bajo entra el siguiente: el conjunto sube poco',
                 f'Los sonidos propios no se bajan. El mismo sonido de otro jugador pasa como mucho una vez cada '
                 f'{short(round(K["same_clip_gap"] * 1000))} ms.')
    ax = fig.add_subplot(area(fig, 0.85, 3.6, 0.95, 1.0)[0])
    hline(ax, 0, '-')
    ax.text(5.5, 0.3, 'un sonido solo', ha='center', va='bottom', fontsize=9.5, color=SOFT)
    for key, label, color, ls in (('raw_db', 'todo junto si no se bajara nada', REF, ':'),
                                  ('sum_db', 'todo junto suena a', ORANGE, '-'),
                                  ('entry_db', 'cada sonido nuevo entra a', BLUE, '-')):
        ax.plot(n, d[key], color=color, ls=ls, marker='o', ms=5.5)
        v = d[key][-1]
        side(ax, n[-1], v, f'{label} {"+" if v > 0 else ""}{num(v, 1)} dB', dx=10)
    ax.set(xlim=(-0.5, 11.5), ylim=(-8, 12), xticks=range(12), yticks=range(-8, 13, 4),
           xlabel='sonidos que ya están sonando', ylabel='nivel (dB)')
    commas(ax)
    footer(fig, VOICES)
    save(fig, '7_voces')


def audio_chart():
    rows = table('audio')
    for r in rows:
        r.update({k: float(r[k]) for k in ('peak_db', 'loud_db', 'band_pct')})
        r['name'] = NAMES.get(r['file'], r['file'])
    crit = {r['name']: r['value'] for r in table('audio_criterios')}
    peak_max, spread_max, band_max = (float(crit[k]) for k in ('peak_max', 'spread_max', 'band_max'))
    loud = [r['loud_db'] for r in rows if r['file'] in crit['repeated'].split(';')]
    over = [r for r in rows if r['peak_db'] > peak_max]
    rough = [r for r in rows if r['band_pct'] > band_max]
    spread = max(loud) - min(loud)
    if over:
        title = f'8. Un sonido pasa del límite: {over[0]["name"]} llega a {num(over[0]["peak_db"], 1)} dBFS'
    elif spread > spread_max:
        title = f'8. Ningún sonido satura, pero los que más se repiten difieren en {num(spread, 1)} dB'
    elif rough:
        title = f'8. Ningún sonido satura, pero hay que revisar la aspereza de: {", ".join(r["name"] for r in rough)}'
    else:
        title = '8. Ningún sonido satura y los que más se repiten suenan parecido de fuertes'

    lines = []      # (fila, nombre de grupo) o (fila, sonido)
    for group in ('Música', 'Disparos y golpes', 'Avisos', 'Hechos por código'):
        lines.append(group)
        lines += sorted((r for r in rows if r['group'] == group), key=lambda r: -r['loud_db'])
    fig = figure(12, 9.0, title)
    grid = area(fig, 2.25, 0.35, 1.0, 1.25, nrows=1, ncols=2, width_ratios=[1.35, 1], wspace=0.07)
    a, b = fig.add_subplot(grid[0]), None
    b = fig.add_subplot(grid[1], sharey=a)
    for y, r in enumerate(lines):
        if isinstance(r, str):
            continue
        a.plot([r['loud_db'], r['peak_db']], [y, y], color='#cccccc', lw=1.2, zorder=2)
        a.plot(r['loud_db'], y, 'o', color=BLUE, ms=7, zorder=3)
        a.plot(r['peak_db'], y, 'o', color=ORANGE, ms=7, zorder=3)
        bad = r['band_pct'] > band_max
        b.barh(y, r['band_pct'], height=0.45, color=SOFT, edgecolor=INK if bad else 'none', lw=1.5)
        side(b, r['band_pct'], y, f'{num(r["band_pct"], 1)} %' + ('  revisar' if bad else ''), dx=4, size=9.5)
    a.set_yticks(range(len(lines)), [r if isinstance(r, str) else r['name'] for r in lines])
    for label, r in zip(a.get_yticklabels(), lines):
        label.set_color(INK)
        if isinstance(r, str):
            label.set_fontweight('bold')
    a.tick_params(axis='y', length=0)
    b.tick_params(axis='y', length=0, labelleft=False)
    a.set_ylim(len(lines) - 0.4, -0.8)
    a.set(xlim=(-32, 0), xticks=range(-32, 1, 4), xlabel='dBFS (0 = máximo)')
    a.set_title('Qué tan fuerte', pad=30)
    b.set(xlim=(0, 30), xticks=range(0, 31, 5), xlabel='% de la energía entre 2,5 y 5,5 kHz')
    b.set_title('Qué tan áspero', pad=30)
    a.legend(handles=[Line2D([], [], marker='o', ls='', color=BLUE, label='tramo más fuerte (50 ms)'),
                      Line2D([], [], marker='o', ls='', color=ORANGE, label='pico')],
             loc='lower left', bbox_to_anchor=(0, 1.0), ncol=2, fontsize=10, handletextpad=0.3, borderaxespad=0.2)
    for ax, x, text in ((a, peak_max, 'saturación'), (b, band_max, 'revisar si pasa (criterio propio)')):
        ax.axvline(x, color=REF, ls=':', lw=1.3)
        ax.annotate(text, (x, 1.0), xycoords=('data', 'axes fraction'), xytext=(0, 3), textcoords='offset points',
                    ha='right' if ax is a else 'center', va='bottom', fontsize=9, color=SOFT)
    a.grid(axis='y', visible=False)
    b.grid(axis='y', visible=False)
    for ax in (a, b):
        ax.xaxis.set_major_formatter(COMMA)
    footer(fig, MEASURED)
    save(fig, '8_audio')


OUT.mkdir(parents=True, exist_ok=True)
for chart in (progress_chart, adjust_chart, match_chart, pace_chart, target_chart, streak_chart, voices_chart, audio_chart):
    chart()
