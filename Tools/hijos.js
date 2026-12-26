// node Tools/hijos.js perfil.cpuprofile NombreFuncion [profundidad]: que se ejecuta debajo de una funcion
const p = JSON.parse(require('fs').readFileSync(process.argv[2])), by = new Map(p.nodes.map(n => [n.id, n])), dt = {}
p.samples.forEach((s, i) => { dt[s] = (dt[s] || 0) + (p.timeDeltas[i] || 0) / 1000 })
const tot = id => (dt[id] || 0) + (by.get(id).children || []).reduce((a, c) => a + tot(c), 0)
const root = p.nodes.filter(n => n.callFrame.functionName.includes(process.argv[3])).sort((a, b) => tot(b.id) - tot(a.id))[0]
const show = (id, d) => { const n = by.get(id); console.log(' '.repeat(d) + tot(id).toFixed(0) + 'ms ' + n.callFrame.functionName.slice(0, 110)); if (d < +(process.argv[4] || 8)) (n.children || []).filter(c => tot(c) > 700).sort((a, b) => tot(b) - tot(a)).slice(0, 4).forEach(c => show(c, d + 1)) }
if (root) show(root.id, 0)
