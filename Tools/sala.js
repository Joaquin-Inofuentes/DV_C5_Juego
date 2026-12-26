// En linea en la PC: crea una sala solo y arranca con START NOW. node Tools/sala.js <carpeta>
const fs = require('fs'), path = require('path')
const lib = fs.readFileSync(path.join(__dirname, 'video.js'), 'utf8').split(';(async () => {')[0]
const outDir = process.argv[2]
process.argv[2] = 'split'; process.argv[3] = outDir
eval(lib + `
;(async () => {
  const tab = await cdp(9334)
  await tab.send('Emulation.setDeviceMetricsOverride', { width: 1024, height: 600, deviceScaleFactor: 1, mobile: false })
  await tab.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 })
  await tab.goto(URL_BASE + '&touch=1&w=1024&verbose=1&modo=1&jug=6'); await sleep(3000); await waitReady(tab); await tab.eval("document.documentElement.requestFullscreen = null")
  await menu(tab, 'online'); await sleep(6000)
  await tab.tap(512 - 600 * .178, 600 * .429); await sleep(500); await tab.tap(512, 600 * .745); await sleep(12000); await tab.shot('sala.png')
  await tab.tap(512, 600 - 60); await sleep(9000); await tab.shot('sala_juego.png'); log('estado', JSON.stringify(await tab.state()))
  const bad = tab.logs.filter(l => /Exception|Error/.test(l) && !/UnityCache|EXT_|indexedDB/.test(l))
  log('errores', bad.length, JSON.stringify([...new Set(bad.map(l => l.slice(13, 240)))].slice(0, 5)))
  tab.close(); process.exit(0)
})().catch(e => { console.error(e); process.exit(1) })
`)
