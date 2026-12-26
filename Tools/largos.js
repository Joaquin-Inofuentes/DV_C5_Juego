// Que se ejecuta dentro de los frames largos (>150 ms) de un perfil.
const p = JSON.parse(require('fs').readFileSync(process.argv[2])), by = new Map(p.nodes.map(n => [n.id, n])), par = new Map()
p.nodes.forEach(n => (n.children || []).forEach(c => par.set(c, n.id)))
const stack = id => { const s = []; for (let x = id; x; x = par.get(x)) s.push(by.get(x).callFrame.functionName || '(anon)'); return s }
const frames = []; let cur = null
p.samples.forEach((id, i) => {
  const dt = (p.timeDeltas[i] || 0) / 1000, s = stack(id), inside = s.includes('Browser_mainLoop_runner')
  if (inside) { cur = cur || { t: 0, items: [] }; cur.t += dt; cur.items.push([s, dt]) } else if (cur) { frames.push(cur); cur = null }
})
const long = frames.filter(f => f.t > 150)
console.log('frames', frames.length, 'largos', long.length, 'ms en largos', long.reduce((a, f) => a + f.t, 0).toFixed(0), 'mediana largo', long.map(f => f.t).sort((a, b) => a - b)[long.length >> 1]?.toFixed(0))
const self = {}, incl = {}; let T = 0
long.forEach(f => f.items.forEach(([s, dt]) => { T += dt; self[s[0]] = (self[s[0]] || 0) + dt; new Set(s).forEach(n => { incl[n] = (incl[n] || 0) + dt }) }))
const short = n => n.replace(/_m[0-9A-F]{40}.*/, '').slice(0, 100)
const top = (o, k) => Object.entries(o).sort((a, b) => b[1] - a[1]).slice(0, k).forEach(([n, t]) => console.log((100 * t / T).toFixed(1).padStart(5) + '%  ' + short(n)))
console.log('--- propio'); top(self, 14); console.log('--- inclusivo (funciones del juego y del motor)')
Object.keys(incl).forEach(k => { if (/invoke|dynCall|^\d+$|il2cpp|Scripting|Runtime|callUser|runIter|browserIter|MainLoop|mainLoop|root|PlayerLoop|FontTexture/i.test(k)) delete incl[k] }); top(incl, 45)
