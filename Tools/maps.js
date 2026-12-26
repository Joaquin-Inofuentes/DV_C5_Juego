// Juega una partida en pantalla partida en cada mapa (Chrome headless en 9334) y saca capturas y errores.
// node Tools/maps.js <carpetaSalida> [mapas, ej 0,1,2] [segundos]
const fs = require('fs'), path = require('path')
const lib = fs.readFileSync(path.join(__dirname, 'video.js'), 'utf8').split(';(async () => {')[0]
const maps = (process.argv[3] || '0,1,2,3,4,5').split(',').map(Number), seconds = +(process.argv[4] || 22)
const outDir = process.argv[2]
process.argv[2] = 'split'; process.argv[3] = outDir
eval(lib + `
;(async () => {
  const tab = await cdp(9334)
  await tab.send('Emulation.setDeviceMetricsOverride', { width: 1024, height: 600, deviceScaleFactor: 1, mobile: false })
  await tab.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 })
  for (const map of maps) {
    tab.logs.length = 0
    await tab.goto(URL_BASE + '&touch=1&w=1024&verbose=1&mapa=' + map); await sleep(3000); await waitReady(tab); await tab.eval("document.documentElement.requestFullscreen = null")
    if (map === maps[0]) await tab.shot('menu.png')
    await menu(tab, 'split'); await sleep(2000); if (map === maps[0]) await tab.shot('selector.png'); await card(tab, map); await playing(tab); log('mapa', map)
    // TREN=1: nadie pelea y se fotografia el paso del tren. GIRO=1: cada uno dispara girando en su lugar (barriles).
    const shots = process.env.TREN ? [9500, 10500, 11500, 12000, 12500, 13000] : process.env.GIRO ? [1200, 2000, 2600, 3300, 4200, 5200] : [1500, 5000, 9000, 12500, 16000]
    const still = () => ({ move: [0, 0], aim: [0, 0] }), spin = k => () => ({ move: [0, 0], aim: [Math.cos(Date.now() / 500 + k), Math.sin(Date.now() / 500 + k)] })
    // META="x,z;x,z" (relativo al centro del mapa): cada soldado va ahi y se queda. BARRIL=1: dispara al barril mas cercano.
    const goals = (process.env.META || '').split(';').map(t => t.split(',').map(Number))
    const barrels = [[-4,3],[-2.8,3.6],[4,-3],[2.8,-3.6],[-15,2],[15,-2],[-7,-3],[7,3],[8,11],[9.2,11],[-8,-11],[-9.2,-11],[-16,6],[16,-6]]
    const goTo = k => (me) => {
      const x = me.x - map * 400, gx = goals[k][0] - x, gz = goals[k][1] - me.z, d = Math.hypot(gx, gz)
      let aim = [0, 0]
      if (process.env.BARRIL) { const b = barrels.map(b => [b[0] - x, b[1] - me.z]).sort((a, c) => Math.hypot(...a) - Math.hypot(...c))[0], n = Math.hypot(...b); aim = [b[0] / n, b[1] / n] }
      return { move: d > .8 ? [gx / d, gz / d] : [0, 0], aim }
    }
    const think = k => process.env.META ? goTo(k) : process.env.TREN ? still : process.env.GIRO ? spin(k * 3) : brain(k ? .45 : .55)
    const t0 = Date.now()
    const snap = (async () => { for (const [i, at] of shots.entries()) { if (at > seconds * 1000) break; await sleep(Math.max(0, at - (Date.now() - t0))); await tab.shot('m' + map + '_' + i + '.png') } })()
    await fight([
      { page: tab, ids: ['move', 'fire'], facing: -90, brain: think(0), pick: s => [s.players.find(p => p.local), s.players.find(p => !p.local)] },
      { page: tab, ids: ['move2', 'fire2'], facing: 90, brain: think(1), pick: s => [s.players.find(p => !p.local), s.players.find(p => p.local)] }
    ], seconds * 1000)
    await snap
    if (process.env.RETRY) { await sleep(3500); await tab.tap(512, 326); await sleep(2000); await playing(tab); await sleep(1500); await tab.shot('revancha.png'); log('revancha', JSON.stringify(await tab.state())) }
    const seen = tab.logs.filter(l => /Exception|Error|error|pickup/.test(l))
    log('avisos', seen.length, JSON.stringify([...new Set(seen)].slice(0, 12)))
  }
  tab.close(); process.exit(0)
})().catch(e => { console.error(e); process.exit(1) })
`)
