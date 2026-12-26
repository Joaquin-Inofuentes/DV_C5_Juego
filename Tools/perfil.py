# Resume un .cpuprofile: tiempo propio por funcion, y tiempo total bajo las que interesan. python Tools/perfil.py <archivo> [N]
import json, sys, collections
p = json.load(open(sys.argv[1], encoding='utf-8'))
nodes = {n['id']: n for n in p['nodes']}
self_ = collections.Counter()
for sample, delta in zip(p['samples'], p['timeDeltas']): self_[sample] += delta
total = sum(self_.values())
parent = {c: n['id'] for n in p['nodes'] for c in n.get('children', [])}
own, inclusive = collections.Counter(), collections.Counter()
for i, t in self_.items():
    own[nodes[i]['callFrame']['functionName']] += t
    seen, j = set(), i
    while j:
        name = nodes[j]['callFrame']['functionName']
        if name not in seen: inclusive[name] += t; seen.add(name)
        j = parent.get(j)
n = int(sys.argv[2]) if len(sys.argv) > 2 else 40
print('== propio')
for name, t in own.most_common(n): print(f'{100*t/total:5.1f}%  {name[:150]}')
print('== incluido (juego)')
keys = ('Redes', 'BotBrain', 'Zombies', 'MatchNetworkController', 'PlayerMovement', 'PlayerShooting', 'Projectile', 'Animator', 'Animation', 'Skin', 'Canvas', 'UGUI', 'Physics', 'px', 'Fusion', 'Camera_Render', 'Render', 'ParticleSystem', 'GC_', 'Update')
for name, t in sorted(((k, v) for k, v in inclusive.items() if any(x in k for x in keys)), key=lambda kv: -kv[1])[:n * 2]:
    print(f'{100*t/total:5.1f}%  {name[:150]}')
