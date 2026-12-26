// Juega (o mira) cada modo contra la IA en Chrome headless (9334).
// node Tools/modos.js <carpeta> <caso> [segundos]   caso = nombre:modo:jugadores:nivel
const fs = require('fs'), path = require('path')
const lib = fs.readFileSync(path.join(__dirname, 'video.js'), 'utf8').split(';(async () => {')[0]
const [name, gm, size, level] = process.argv[3].split(':'), seconds = +(process.argv[4] || 30), outDir = process.argv[2]
process.argv[2] = 'split'; process.argv[3] = outDir
eval(lib + `
;(async () => {
  const PORT = +(process.env.TAB_PORT || 9334), tab = await cdp(PORT)   // 9333 = la tablet
  if (PORT === 9334) {
    await tab.send('Emulation.setDeviceMetricsOverride', { width: 1024, height: 600, deviceScaleFactor: 1, mobile: false })
    await tab.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 })
  }
  await tab.goto(URL_BASE + (PORT === 9334 ? '&touch=1&w=1024' : '') + '&modo=' + gm + '&jug=' + size + '&nivel=' + (level || 0)); await sleep(3000); await waitReady(tab); if (PORT === 9334) await tab.eval("document.documentElement.requestFullscreen = null"); else await fullscreen(tab)
  await menu(tab, 'bot'); await sleep(2500); await tab.shot(name + '_setup.png'); await start(tab)
  if (gm === '5') { await sleep(9000); await tab.shot(name + '_cine.png'); await sleep(2500); await setup(tab, 425, 270); await sleep(500) }
  await playing(tab); log(name, 'arranco', JSON.stringify((await tab.state()).players.length)); await sleep(3000); await tab.eval('perfReset()')
  if (process.env.PROFILE) { await tab.send('Profiler.enable'); await tab.send('Profiler.setSamplingInterval', { interval: 2000 }); await tab.send('Profiler.start') }
  const t0 = Date.now()
  const snap = (async () => { for (const [i, at] of [3000, 12000, 22000].entries()) { if (at > seconds * 1000) break; await sleep(Math.max(0, at - (Date.now() - t0))); await tab.shot(name + '_' + i + '.png') } })()
  const near = s => { const me = s.players.find(p => p.local), others = s.players.filter(p => !p.local && p.hp > 0 && (gm === '0' || p.id % 2 !== me.id % 2)); others.sort((a, b) => Math.hypot(a.x - me.x, a.z - me.z) - Math.hypot(b.x - me.x, b.z - me.z)); return [me, others[0] || { x: me.x + 4, z: me.z }] }
  if (gm < '4') await fight([{ page: tab, ids: ['move', 'fire'], brain: brain(.6), pick: near }], seconds * 1000)
  else { const c = await centers(tab, ['move', 'fire']); await tab.touch('touchStart', c.map((p, i) => ({ x: p.x, y: p.y, id: i })))
    while (Date.now() - t0 < seconds * 1000 && (await tab.state())?.playing) { const a = Date.now() / 600; await tab.touch('touchMove', [{ x: c[0].x + Math.cos(a / 3) * 40, y: c[0].y + Math.sin(a / 3) * 40, id: 0 }, { x: c[1].x + Math.cos(a * 2) * 55, y: c[1].y + Math.sin(a * 2) * 55, id: 1 }]); await sleep(90) }
    await tab.touch('touchEnd', []) }
  await snap
  if (process.env.PROFILE) { const r = await tab.send('Profiler.stop'); fs.writeFileSync(path.join(out, name + '.cpuprofile'), JSON.stringify(r.result.profile)) }
  log(name, 'perf', JSON.stringify(await tab.eval('perfReport()')))
  await sleep(1500); await tab.shot(name + '_fin.png')
  if (process.env.NEXT) {   // gano el nivel: saltar la escena, siguiente nivel, y ver que arranca el que sigue
    await setup(tab, 425, 270); await sleep(1500); await tab.shot(name + '_res.png'); await tab.tap(512, 327); await sleep(14000); await tab.shot(name + '_next.png')
  }
  fs.writeFileSync(path.join(out, name + '.log'), tab.logs.join(String.fromCharCode(10)))
  const bad = tab.logs.filter(l => /Exception|NullReference|IndexOutOf|Error/.test(l) && !/UnityCache|EXT_|indexedDB/.test(l))
  log(name, 'errores', bad.length, JSON.stringify([...new Set(bad.map(l => l.slice(13, 260)))].slice(0, 5)))
  log(name, 'resultado', tab.logs.filter(l => /Announcing result/.test(l)).map(l => l.slice(30, 150)).join(' | ') || 'sigue en juego', 'vivos', JSON.stringify((await tab.state())?.players.map(p => p.hp)))
  tab.close(); process.exit(0)
})().catch(e => { console.error(e); process.exit(1) })
`)
