# Que llama cada funcion (tiempo total por hijo directo). python Tools/hijos.py perfil.cpuprofile nombre...
import json, sys, collections
p = json.load(open(sys.argv[1], encoding='utf-8'))
nodes = {n['id']: n for n in p['nodes']}
t = collections.Counter()
for s, d in zip(p['samples'], p['timeDeltas']): t[s] += d
def total(i): return t[i] + sum(total(c) for c in nodes[i].get('children', []))
sys.setrecursionlimit(5000)
memo = {}
def tot(i):
    if i not in memo: memo[i] = t[i] + sum(tot(c) for c in nodes[i].get('children', []))
    return memo[i]
all_ = sum(t.values())
for key in sys.argv[2:]:
    kids = collections.Counter()
    for n in p['nodes']:
        if n['callFrame']['functionName'].startswith(key):
            kids['(propio)'] += t[n['id']]
            for c in n.get('children', []): kids[nodes[c]['callFrame']['functionName'][:80]] += tot(c)
    print('==', key)
    for k, v in kids.most_common(9): print(f'   {100*v/all_:5.1f}%  {k}')
