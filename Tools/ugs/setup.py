"""Deja listo el proyecto de Unity Cloud: entornos, rankings, eventos (events.json) e informes SQL (reports.json).
Usa las variables de entorno Unity_Gmail y Unity_Pass; no guarda ni muestra credenciales. Se puede repetir sin duplicar.
python3 Tools/ugs/setup.py"""
import json, os, sys, time, urllib.error, urllib.request

ORG, PROJECT = '4673106180139', 'f01ee1cf-dc7b-4d02-9bb6-014a523a3266'
ENVIRONMENTS = ['production', 'pruebas']
BOARDS = [('general', 'General')] + [('modo_%d' % i, n) for i, n in enumerate(
    ['Solo', 'Equipos', 'Banderas', 'Escolta', 'Supervivencia', 'Campana', 'Carriles', 'Estrategia', 'Versus'])]
API = 'https://services.unity.com/api'


def call(method, url, body=None, token=None):
    headers = {'Content-Type': 'application/json', 'User-Agent': 'generic-client'}
    if token:
        headers['Authorization'] = 'Bearer ' + token
    req = urllib.request.Request(url, json.dumps(body).encode() if body is not None else None, headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=30) as res:
            raw = res.read()
            return res.status, json.loads(raw) if raw else {}
    except urllib.error.HTTPError as e:
        return e.code, e.read()[:300].decode('utf8', 'replace')


def token():
    code, res = call('POST', 'https://core.cloud.unity3d.com/api/login',
                     {'username': os.environ['Unity_Gmail'], 'password': os.environ['Unity_Pass'], 'grant_type': 'PASSWORD'})
    if code != 200:
        sys.exit('No se pudo iniciar sesion (%s)' % code)
    code, res = call('POST', API + '/auth/v1/genesis-token-exchange/unity', {'token': res['access_token']})
    return res['token']


def main():
    key = token()
    catalog = json.load(open(os.path.join(os.path.dirname(__file__), 'events.json')))
    envs_url = '%s/unity/v1/projects/%s/environments' % (API, PROJECT)
    envs = {e['name']: e['id'] for e in call('GET', envs_url, token=key)[1]['results']}
    for name in ENVIRONMENTS:
        if name not in envs:
            code, res = call('POST', envs_url, {'name': name}, key)
            envs[name] = res['id']
    for name in ENVIRONMENTS:
        boards = '%s/leaderboards/v1/projects/%s/environments/%s/leaderboards' % (API, PROJECT, envs[name])
        have = {b['id'] for b in call('GET', boards + '?limit=50', token=key)[1].get('results', [])}
        for board, title in BOARDS:
            if board not in have:
                call('POST', boards, {'id': board, 'name': title, 'sortOrder': 'desc', 'updateType': 'keepBest'}, key)
        base = '%s/live-ops/events/v3/organizations/%s/projects/%s/environments/%s' % (API, ORG, PROJECT, envs[name])
        params = {p['name'] for p in call('GET', base + '/parameters', token=key)[1]}
        for p, spec in catalog['parameters'].items():
            if p not in params:
                code, res = call('POST', base + '/parameters', {'name': p, **spec}, key)
                if code >= 300:
                    print('parametro', p, code, res)
        have = {s['name']: s for s in call('GET', base + '/schemas', token=key)[1]}
        for event, spec in catalog['events'].items():
            body = {'name': event, 'description': spec['description'], 'parameters': [{'name': p, 'required': False} for p in spec['parameters']]}
            old = have.get(event)
            if old is None:
                code, res = call('POST', base + '/schemas', body, key)
            elif set(spec['parameters']) - {p['name'] for p in old['parameters']}:
                code, res = call('PUT', base + '/schemas/' + event, body, key)
            else:
                continue
            if code >= 300:
                print('evento', event, code, res)
        schemas = {s['name']: s for s in call('GET', base + '/schemas', token=key)[1]}
        rows = ['%s:%d' % (e, len(set(json.loads(schemas[e]['schema'])['properties']['eventParams']['properties']) & set(catalog['parameters']))) if e in schemas else e + ':FALTA' for e in catalog['events']]
        reports(key, envs[name])
        total = len(call('GET', boards + '?limit=50', token=key)[1].get('results', []))
        print(name, envs[name], '| rankings', total, '| eventos', ' '.join(rows), '| activos', [s.get('enabled', s.get('isEnabled')) for n, s in schemas.items() if n in catalog['events']][:3])


def reports(key, env):
    """Informes guardados del SQL Data Explorer. Cada consulta se ejecuta una vez para saber que no falla."""
    queries = json.load(open(os.path.join(os.path.dirname(__file__), 'reports.json')))
    run = '%s/live-ops/composer/v2/projects/%s/environments/%s/charts/sql_de' % (API, PROJECT, env)
    saved = '%s/live-ops/charts/v3/projects/%s/environments/%s/charts' % (API, PROJECT, env)
    have = {c['name'] for c in call('GET', saved + '?type=SQL_DATA_EXPLORER', token=key)[1]}
    for name, sql in queries.items():
        for _ in range(30):
            code, res = call('POST', run, {'sql': sql}, key)
            status = res['job']['status'] if code == 200 else 'ERROR %s %s' % (code, res)
            if status != 'EXECUTING':
                break
            time.sleep(2)
        if status != 'COMPLETE':
            print('consulta con error:', name, status, json.dumps(res)[:300])
            continue
        if name not in have:
            series = [{'visualization': 'LINE', 'yAxisDataSource': '', 'yAxisDataType': '', 'yAxisLabel': '', 'yAxisOrder': '0'}]
            code, res = call('POST', saved, {'name': name, 'description': '', 'type': 'SQL_DATA_EXPLORER', 'graphElements': [
                {'query': sql, 'jobType': 'DIRECT', 'elementName': 'mainChart', 'xAxisDataSource': '', 'xAxisDataType': '', 'xAxisLabel': '', 'series': series}]}, key)
            if code >= 300:
                print('no se guardo:', name, code, res)


if __name__ == '__main__':
    main()
