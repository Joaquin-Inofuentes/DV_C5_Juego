"""Crea (si faltan) la base y el Worker del ranking, propios de este juego. Uso: CLOUDFLARE_API_TOKEN=... python3 deploy.py"""
import json, os, pathlib, subprocess

NAME = 'arenaduel-scores'
HERE = pathlib.Path(__file__).parent
API = 'https://api.cloudflare.com/client/v4'
TOKEN = os.environ.get('CLOUDFLARE_API_TOKEN', 'proxy')


def call(method, path, *extra):
    out = subprocess.run(['curl', '-s', '-X', method, API + path, '-H', 'Authorization: Bearer ' + TOKEN, *extra], capture_output=True, text=True).stdout
    data = json.loads(out)
    if not data.get('success'):
        raise SystemExit(f'{method} {path}: {data.get("errors")}')
    return data['result']


account = call('GET', '/accounts')[0]['id']
base = f'/accounts/{account}'
db = next((d for d in call('GET', base + '/d1/database') if d['name'] == NAME), None)
if db is None:
    db = call('POST', base + '/d1/database', '-H', 'Content-Type: application/json', '--data', json.dumps({'name': NAME}))
for statement in (HERE / 'schema.sql').read_text().split(';'):
    if statement.strip():
        call('POST', f'{base}/d1/database/{db["uuid"]}/query', '-H', 'Content-Type: application/json', '--data', json.dumps({'sql': statement}))
metadata = {'main_module': 'worker.js', 'compatibility_date': '2026-09-01', 'bindings': [{'type': 'd1', 'name': 'DB', 'id': db['uuid']}]}
call('PUT', f'{base}/workers/scripts/{NAME}', '-F', 'metadata=' + json.dumps(metadata) + ';type=application/json',
     '-F', f'worker.js=@{HERE / "worker.js"};type=application/javascript+module')
call('POST', f'{base}/workers/scripts/{NAME}/subdomain', '-H', 'Content-Type: application/json', '--data', '{"enabled":true}')
print('https://%s.%s.workers.dev' % (NAME, call('GET', base + '/workers/subdomain')['subdomain']))
