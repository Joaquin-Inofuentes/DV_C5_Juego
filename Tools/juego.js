// Recorre una partida contra la IA (o menu y selector) en Chrome headless (9334).
// node Tools/juego.js <carpetaSalida> <mapa> [segundos]
const fs = require('fs'), path = require('path')
const lib = fs.readFileSync(path.join(__dirname, 'video.js'), 'utf8').split(';(async () => {')[0]
const map = +(process.argv[3] || 0), seconds = +(process.argv[4] || 30), outDir = process.argv[2]
process.argv[2] = 'split'; process.argv[3] = outDir
eval(lib + `
;(async () => {
  const tab = await cdp(9334)
  await tab.send('Emulation.setDeviceMetricsOverride', { width: 1024, height: 600, deviceScaleFactor: 1, mobile: false })
  await tab.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 })
  await tab.goto(URL_BASE + '&touch=1&w=1024&verbose=1'); await sleep(3000); await waitReady(tab); await tab.eval("document.documentElement.requestFullscreen = null")
  await tab.shot('menu.png')
  await menu(tab, 'bot'); await sleep(2500); await tab.shot('selector.png'); await card(tab, map); await playing(tab); log('contra la IA, mapa', map)
  const start = await tab.state(); log('inicio', JSON.stringify(start.players))
  const t0 = Date.now()
  const snap = (async () => { for (let i = 0; i < 6 && i * 3500 + 1500 < seconds * 1000; i++) { await sleep(Math.max(0, i * 3500 + 1500 - (Date.now() - t0))); await tab.shot('j' + i + '.png'); log(JSON.stringify((await tab.state())?.players)) } })()
  await fight([{ page: tab, ids: ['move', 'fire'], brain: brain(+(process.env.SKILL || .5)), pick: s => [s.players.find(p => p.local), s.players.find(p => !p.local)] }], seconds * 1000)
  await snap
  await sleep(3500); await tab.shot('resultado.png')
  fs.writeFileSync(path.join(out, 'consola.log'), tab.logs.join(String.fromCharCode(10)))
  const seen = tab.logs.filter(l => /Exception|rror|pickup|result/.test(l) && !/UnityCache|EXT_/.test(l))
  log('avisos', JSON.stringify([...new Set(seen.map(l => l.slice(13, 220)))].slice(0, 14)))
  tab.close(); process.exit(0)
})().catch(e => { console.error(e); process.exit(1) })
`)
