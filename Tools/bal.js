// La IA juega sola hasta el final y se anota quien gana y en cuanto. node Tools/bal.js <puerto> <carpeta> nombre:modo:jugadores:nivel[:mapa] ...
const fs = require('fs'), path = require('path')
const lib = fs.readFileSync(path.join(__dirname, 'video.js'), 'utf8').split(';(async () => {')[0].replace('path.join(out, file)', 'path.join(out, globalThis.dir || "", file)')
const REC = !!process.env.REC   // graba cada caso completo (escenas incluidas) en <carpeta>/<nombre>
const [port, outDir, ...cases] = process.argv.slice(2)
process.argv.length = 2; process.argv[2] = 'split'; process.argv[3] = outDir
eval(lib + `
;(async () => {
  // Con GANAR=n un capitulo perdido se vuelve a jugar (hasta n veces) para grabarlo completado.
  const tries = {}
  for (const c of cases) {
    const [name, gm, size, level, map] = c.split(':')
    if (REC) { globalThis.dir = name; fs.mkdirSync(path.join(out, name), { recursive: true }) }
    const tab = await cdp(+port)
    await tab.send('Emulation.setDeviceMetricsOverride', { width: REC ? 1280 : 1024, height: REC ? 720 : 600, deviceScaleFactor: 1, mobile: false })
    await tab.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 })
    await tab.goto('http://192.168.0.207:8081/?estado=1&touch=1&auto=1' + (REC ? '&w=1280' : '&w=640&nocine=1') + '&v=' + Date.now() + '&modo=' + gm + '&jug=' + size + '&nivel=' + (level || 0)); await sleep(3000); await waitReady(tab); await tab.eval("document.documentElement.requestFullscreen = null"); tab.logs.length = 0
    const kind = name.startsWith('split') ? 'split' : name.startsWith('online') ? 'online' : 'bot'
    await menu(tab, kind); await sleep(kind === 'online' ? 6000 : 2000)
    if (REC) await tab.send('Page.startScreencast', { format: 'jpeg', quality: 80, maxWidth: 1280, maxHeight: 720, everyNthFrame: 1 })
    if (kind === 'online') { const W = REC ? 1280 : 1024, H = REC ? 720 : 600; await tab.tap(W / 2 - H * .178, H * .429); await sleep(500); await tab.tap(W / 2, H * .745); await sleep(12000); await tab.tap(REC ? 640 : 512, (REC ? 720 : 600) - (REC ? 72 : 60)) }
    else if (map) await card(tab, +map); else await start(tab)
    const t0 = Date.now(); let line
    while (Date.now() - t0 < +(process.env.LIMITE || 420) * 1000 && !(line = tab.logs.find(l => /Announcing result/.test(l)))) await sleep(2000)
    if (REC) {
      await sleep(line && /team=Blue/.test(line) && gm === '5' ? 24000 : 6000)
      await tab.send('Page.stopScreencast')
      fs.writeFileSync(path.join(out, name, 'frames.json'), JSON.stringify({ frames: tab.frames, result: line || '' }))
      globalThis.dir = ''
    }
    await tab.shot(name + '_fin.png')
    const bad = [...new Set(tab.logs.filter(l => /Exception|NullReference|IndexOutOf/.test(l)).map(l => l.slice(13, 200)))]
    console.log(name, Math.round((Date.now() - t0) / 1000) + 's', line ? line.replace(/^.*Announcing result: /, '').slice(0, 90) : 'NO TERMINO ' + JSON.stringify((await tab.state())?.players.map(p => p.hp)), bad.length ? JSON.stringify(bad.slice(0, 3)) : '')
    tab.close()
    tries[c] = (tries[c] || 0) + 1
    if (gm === '5' && !/team=Blue/.test(line || '') && tries[c] < +(process.env.GANAR || 1)) cases.push(c)
  }
  process.exit(0)
})().catch(e => { console.error(e); process.exit(1) })
`)
