"""Arma la version para itch.io (Brotli) a partir de Builds/WebGL y, con butler, la sube.

python Tools/publicar.py            arma Builds/itch y la sube con butler
python Tools/publicar.py --armar    solo arma Builds/itch y Entrega/ArenaDuel_itch.zip, no sube
Sube la ultima compilacion que haya en la PC: no compila (para eso, Tools/build.sh).
"""
import glob, os, shutil, subprocess, sys, zipfile

import unityfs

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(ROOT)
SRC, OUT, ZIP = 'Builds/WebGL', 'Builds/itch', 'Entrega/ArenaDuel_itch.zip'
CHANNEL = 'mmojoaco/arena-duel:html5'
PACKED = ['WebGL.data', 'WebGL.wasm', 'WebGL.framework.js']


def build_folder(make_zip):
    import brotli
    with open(f'{SRC}/index.html', encoding='utf-8') as f:
        html = f.read()
    for name in PACKED:
        assert name + "'" in html, 'index.html no nombra ' + name
        html = html.replace(name + "'", name + ".br'")
    shutil.rmtree(OUT, ignore_errors=True)
    os.makedirs(OUT + '/Build')
    with open(OUT + '/index.html', 'w', encoding='utf-8', newline='') as f:
        f.write(html)
    shutil.copy(f'{SRC}/Build/WebGL.loader.js', OUT + '/Build/')

    # Lo que la pagina pide aparte del juego (como se juega, el mordisco, la configuracion de Unity).
    for path in glob.glob(SRC + '/*.png') + glob.glob(SRC + '/*.js'):
        shutil.copy(path, OUT)
    if os.path.isdir(SRC + '/StreamingAssets'):
        shutil.copytree(SRC + '/StreamingAssets', OUT + '/StreamingAssets')
    for name in PACKED:
        with open(f'{SRC}/Build/{name}', 'rb') as f:
            raw = f.read()
        if name == 'WebGL.data':
            raw = unityfs.web_data(raw)
        data = brotli.compress(raw, quality=11, lgwin=24)
        with open(f'{OUT}/Build/{name}.br', 'wb') as f:
            f.write(data)
    if not make_zip:
        return print('armado', OUT)
    with zipfile.ZipFile(ZIP, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for path in glob.glob(OUT + '/**/*', recursive=True):
            if os.path.isfile(path):
                z.write(path, os.path.relpath(path, OUT), zipfile.ZIP_STORED if path.endswith('.br') else zipfile.ZIP_DEFLATED)
    print('armado', OUT, 'y', ZIP, round(os.path.getsize(ZIP) / 1e6, 1), 'MB')


def butler():
    local = os.path.join(os.path.dirname(ROOT), '_herramientas', 'butler', 'butler.exe')
    return shutil.which('butler') or (local if os.path.exists(local) else None)


if __name__ == '__main__':
    build_folder('--armar' in sys.argv)   # al hacer push no se toca el zip versionado
    if '--armar' in sys.argv:
        sys.exit(0)
    exe = butler()
    if not exe:
        sys.exit('No esta butler: no se subio nada a itch.io.')
    sys.exit(subprocess.call([exe, 'push', OUT, CHANNEL]))
