#!/usr/bin/env python3
"""Reglas de capas de Arena Duel. Sale con error si alguna se rompe.

Core y Balance no conocen a nadie; Art solo a Core; Gameplay y Photon (el modelo) no conocen ni vistas
ni controladores: avisan por GameBus y quien dibuja o decide la pantalla escucha.
"""
import glob, re, sys

BASE = 'Assets/_Redes/Scripts/'
PROHIBIDO = {
    'Core': ['Views', 'Controllers', 'Photon', 'Modes', 'Maps', 'Player', 'Art', 'Services'],
    'Balance': ['Views', 'Controllers', 'Photon', 'Modes', 'Maps', 'Player', 'Art', 'Services'],
    'Art': ['Views', 'Controllers', 'Photon', 'Services'],
    'Gameplay': ['Views', 'Controllers', 'Services'],
    'Photon': ['Views', 'Controllers', 'Services'],
    'MVC/Models': ['Views', 'Controllers'],
}

def clases(folder):
    """Nombres de clases declaradas en una capa: atrapa tambien las que no tienen espacio de nombres."""
    names = set()
    for path in glob.glob(BASE + folder + '/**/*.cs', recursive=True):
        names.update(re.findall(r'\b(?:class|struct)\s+([A-Z]\w+)', open(path, encoding='utf-8-sig').read()))
    return names

def violations():
    folders = {'Views': 'MVC/Views', 'Controllers': 'MVC/Controllers'}
    for layer, banned in PROHIBIDO.items():
        words = [r'(?:Redes\.)?\b(?:%s)\.' % '|'.join(banned)]
        for name in banned:
            if name in folders:
                found = '|'.join(sorted(clases(folders[name]) - clases(layer)))
                # Solo usos de verdad (Clase.algo, new Clase, <Clase>): un miembro con el mismo nombre no cuenta.
                words += [r'(?<![\w.])(?:%s)\??\.' % found, r'(?:\bnew\s+|<)(?:%s)\b' % found]
        pattern = re.compile('|'.join(words))
        for path in glob.glob(BASE + layer + '/**/*.cs', recursive=True):
            for n, line in enumerate(open(path, encoding='utf-8-sig'), 1):
                code = re.sub(r'"(?:[^"\\\\]|\\\\.)*"', '""', line).split('//')[0]
                if pattern.search(code):
                    yield '%s:%d  %s' % (path[len(BASE):], n, code.strip())

def sizes(top=6):
    rows = [(sum(1 for _ in open(p, encoding='utf-8-sig')), p[len(BASE):]) for p in glob.glob(BASE + '**/*.cs', recursive=True)]
    return sorted(rows, reverse=True)[:top]

if __name__ == '__main__':
    bad = sorted(violations())
    print('\n'.join(bad))
    print('%d dependencias prohibidas' % len(bad))
    print('Clases mas grandes: ' + ', '.join('%s %d' % (p.split('/')[-1], n) for n, p in sizes()))
    sys.exit(1 if bad else 0)
