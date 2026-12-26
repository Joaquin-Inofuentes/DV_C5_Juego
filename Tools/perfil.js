// Resume un .cpuprofile: tiempo propio e inclusivo por funcion.
const p = JSON.parse(require('fs').readFileSync(process.argv[2]))
const byId = new Map(p.nodes.map(n => [n.id, n])), parent = new Map()
p.nodes.forEach(n => (n.children || []).forEach(c => parent.set(c, n.id)))
const self = {}, incl = {}; let total = 0
p.samples.forEach((id, i) => {
  const dt = (p.timeDeltas[i] || 0) / 1000; total += dt
  const name = x => byId.get(x).callFrame.functionName || '(anon)'
  self[name(id)] = (self[name(id)] || 0) + dt
  const seen = new Set()
  for (let x = id; x; x = parent.get(x)) { const n = name(x); if (!seen.has(n)) { seen.add(n); incl[n] = (incl[n] || 0) + dt } }
})
const top = (o, k) => Object.entries(o).sort((a, b) => b[1] - a[1]).slice(0, k).forEach(([n, t]) => console.log((100 * t / total).toFixed(1).padStart(5) + '%  ' + n.slice(0, 150)))
console.log('total ms', total.toFixed(0)); console.log('--- propio'); top(self, 30); console.log('--- inclusivo'); top(incl, 70)
