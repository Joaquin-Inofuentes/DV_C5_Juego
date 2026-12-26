// Juega los dos modos con toques reales (CDP) y graba. Requiere build, servidor en el 8081 y `adb forward tcp:9333`.
// node Tools/video.js split <carpetaSalida>      pantalla partida en la tablet (las dos divisiones)
// node Tools/video.js online <carpetaSalida>     PC (host, Chrome headless en 9334) contra tablet
const fs = require('fs'), path = require('path'), { spawn, execFileSync } = require('child_process')
const ADB = 'C:/_Proyectos privados/_herramientas/android-sdk/platform-tools/adb.exe'
const DIBUJOS = fs.readFileSync(path.join(__dirname, 'dibujos.js'), 'utf8')
const SERIAL = process.env.SERIAL || 'L144650KKHG22110'
const URL_BASE = 'http://192.168.0.207:' + (process.env.PUERTO || 8081) + '/?estado=1&hud=1&v=' + Date.now() + (process.env.EXTRA || '')
const mode = process.argv[2], out = path.resolve(process.argv[3] || 'Tools/evidencia/video')
fs.mkdirSync(out, { recursive: true })
const sleep = ms => new Promise(r => setTimeout(r, ms))
const log = (...a) => { historia.push(stamp() + ' ' + a.join(' ')); console.log(((Date.now() - T0) / 1000).toFixed(1).padStart(6), ...a) }
const T0 = Date.now()
const stamp = () => new Date().toISOString().slice(11, 23)
// Todo lo que dijo cada equipo y el guion, en un txt junto al video.
const historia = [], dump = (who, page) => fs.writeFileSync(path.join(out, `${mode}_${who}.log`), page.logs.join('\n') + '\n')

async function cdp (port) {
  const pages = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).filter(x => x.type === 'page' && x.webSocketDebuggerUrl)
  const t = pages.find(x => x.url.includes(':8081/')) || pages[0]   // la pestaña del juego, sin tocar las otras
  const ws = new WebSocket(t.webSocketDebuggerUrl); await new Promise((r, j) => { ws.onopen = r; ws.onerror = j })
  let id = 0; const wait = new Map(), logs = [], frames = []
  const send = (method, params = {}) => new Promise((r, j) => {
    const n = ++id, timer = setTimeout(() => j(new Error(`${port} ${method}: sin respuesta`)), 60000)
    wait.set(n, m => { clearTimeout(timer); r(m) }); ws.send(JSON.stringify({ id: n, method, params }))
  })
  ws.onmessage = e => {
    const m = JSON.parse(e.data)
    if (m.id) { wait.get(m.id)?.(m); wait.delete(m.id) } else if (m.method === 'Runtime.consoleAPICalled') logs.push(stamp() + ' ' + m.params.args.map(a => a.value).join(' ').trim())
    else if (m.method === 'Runtime.exceptionThrown') logs.push(stamp() + ' Exception ' + (m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text))
    else if (m.method === 'Page.screencastFrame') {
      const file = `f${mode}_${port}_${String(frames.length).padStart(5, '0')}.jpg`
      fs.writeFileSync(path.join(out, file), Buffer.from(m.params.data, 'base64'))
      frames.push([file, m.params.metadata.timestamp])
      send('Page.screencastFrameAck', { sessionId: m.params.sessionId }).catch(() => {})
    }
  }
  await send('Runtime.enable'); await send('Page.enable'); await send('Network.enable')
  const self = {
    port, send, logs, frames, close: () => ws.close(),
    eval: async x => (await send('Runtime.evaluate', { expression: x, returnByValue: true, awaitPromise: true })).result?.result?.value,
    goto: url => send('Page.navigate', { url }),
    shot: async file => fs.writeFileSync(path.join(out, file), Buffer.from((await send('Page.captureScreenshot')).result.data, 'base64')),
    touch: (type, pts) => send('Input.dispatchTouchEvent', { type, touchPoints: pts.map(p => ({ x: p.x, y: p.y, id: p.id })) }),
    tap: async (x, y) => { await self.touch('touchStart', [{ x, y, id: 9 }]); await sleep(350); await self.touch('touchEnd', []) },
    state: async () => JSON.parse(await self.eval('window.gameState || "null"'))
  }
  return self
}

async function until (fn, ms, what) { const t = Date.now(); while (Date.now() - t < ms) { if (await fn()) return; await sleep(500) } throw new Error('timeout: ' + what) }

// ---- jugador automatico que solo toca los sticks, como una persona ----
function brain (skill) {
  let last = null, lastAt = 0, detour = 0, turn = 0, fails = 0
  return (me, foe, t) => {
    const dx = foe.x - me.x, dz = foe.z - me.z, d = Math.hypot(dx, dz) || 1
    if (t - lastAt > 700) {   // trabado contra algo: rodear, cada vez con un angulo y un tiempo distintos
      if (last && d > 4 && Math.hypot(me.x - last.x, me.z - last.z) < 1.8 && t > detour) {
        fails++; turn = (Math.random() < .5 ? -1 : 1) * (1.1 + Math.random() * 1.4); detour = t + 600 + Math.random() * 600 * Math.min(fails, 4)
      } else if (t > detour) fails = Math.max(0, fails - 1)
      last = { x: me.x, z: me.z }; lastAt = t
    }
    let mx = dx / d, mz = dz / d
    if (t < detour) { const x = mx; mx = x * Math.cos(turn) - mz * Math.sin(turn); mz = x * Math.sin(turn) + mz * Math.cos(turn) } else if (d < 6) { const s = Math.sin(t / 700 + skill * 3) > 0 ? 1 : -1, x = mx; mx = -mz * s; mz = x * s }
    const err = Math.sin(t / 430 + skill * 5) * (1 - skill) * 1.2
    const ax = (dx / d) * Math.cos(err) - (dz / d) * Math.sin(err), az = (dx / d) * Math.sin(err) + (dz / d) * Math.cos(err)
    const fire = d < 14 && (t + skill * 2000) % 1900 < 500 + 700 * skill
    return { move: [mx, mz], aim: fire ? [ax, az] : [ax * .3, az * .3] }   // en el mundo: x, z
  }
}

// Centro de cada stick segun la pagina.
const centers = (page, ids) => page.eval(`${JSON.stringify(ids)}.map(function(i){var r=document.getElementById(i).children[0].getBoundingClientRect();return {x:r.left+r.width/2,y:r.top+r.height/2}})`)

// Lo que el jugador ve como "adelante" no es lo mismo en pantalla si esta sentado de costado o enfrente.
const onScreen = (v, facing = 0) => { const a = facing * Math.PI / 180; return [v[0] * Math.cos(a) - v[1] * Math.sin(a), v[0] * Math.sin(a) + v[1] * Math.cos(a)] }

// Empuja el stick de mover hacia "adelante" de cada jugador y comprueba que el soldado avance (z crece).
async function checkForward (page, pilots) {
  for (const p of pilots) {
    const c = (await centers(page, p.ids))[0], before = p.pick(await page.state())[0], v = onScreen([0, 1], p.facing)
    await page.touch('touchStart', [{ x: c.x, y: c.y, id: 0 }])
    await page.touch('touchMove', [{ x: c.x + v[0] * 58, y: c.y - v[1] * 58, id: 0 }]); await sleep(700)
    await page.touch('touchEnd', [])
    await sleep(500)
    const after = p.pick(await page.state())[0]
    log(p.ids[0], 'adelante: dx', (after.x - before.x).toFixed(1), 'dz', (after.z - before.z).toFixed(1))
  }
}

// pilots: [{page, ids:[move,fire], pick(state)->[yo, rival]}]. Juega hasta que termina la partida.
async function fight (pilots, maxMs, midShot) {
  const pages = [...new Set(pilots.map(p => p.page))]
  for (const p of pilots) p.at = await centers(p.page, p.ids)
  const touches = page => pilots.filter(p => p.page === page).flatMap((p, i) => p.at.map((c, k) => ({ x: c.x, y: c.y, id: i * 2 + k, c })))
  const active = new Map(pages.map(pg => [pg, touches(pg)]))
  for (const [pg, pts] of active) await pg.touch('touchStart', pts)
  const t0 = Date.now(); let shot = false
  while (Date.now() - t0 < maxMs) {
    for (const [pg, pts] of active) {
      const st = await pg.state(); if (!st || st.players.length < 2) continue
      pilots.filter(p => p.page === pg).forEach((p, i) => {
        const [me, foe] = p.pick(st), o = p.brain(me, foe, Date.now()), R = 58
        ;[o.move, o.aim].forEach((v, k) => { const q = pts[i * 2 + k]; const s = onScreen(v, p.facing); q.x = q.c.x + s[0] * R; q.y = q.c.y - s[1] * R })
      })
      await pg.touch('touchMove', pts)
    }
    const st = await pages[0].state()
    if (st && !st.playing && Date.now() - t0 > 3000) break
    if (!shot && midShot && Date.now() - t0 > 9000) { shot = true; await midShot(st) }
    await sleep(90)
  }
  for (const pg of pages) await pg.touch('touchEnd', [])
  const end = await pages[0].state()
  log('fin de la pelea en', ((Date.now() - t0) / 1000).toFixed(1), 's', JSON.stringify(end && end.players))
}

function record (name, seconds) {
  const remote = `/sdcard/${name}.mp4`
  const p = spawn(ADB, ['-s', SERIAL, 'shell', 'screenrecord', '--bit-rate', '5000000', '--time-limit', String(seconds), remote])
  const started = Date.now() / 1000
  const done = new Promise(r => p.on('exit', r))
  return {
    started,
    async save () { await done; await sleep(2000); execFileSync(ADB, ['-s', SERIAL, 'pull', remote, path.join(out, `${name}.mp4`)]); execFileSync(ADB, ['-s', SERIAL, 'shell', 'rm', remote]); log('grabado', name) }
  }
}

// Ensayo en la PC: sin screenrecord, se graba la pestaña con el screencast de Chrome.
async function screencast (page, name) {
  const started = Date.now() / 1000
  await page.send('Page.startScreencast', { format: 'jpeg', quality: 75, maxWidth: 1024, maxHeight: 600, everyNthFrame: 4 })
  return { started, async save () { await page.send('Page.stopScreencast'); fs.writeFileSync(path.join(out, `${name}_frames.json`), JSON.stringify({ tabletStart: started, frames: page.frames })); log('grabado', name) } }
}

const waitReady = async page => { await until(() => page.eval('!!window.ready'), 240000, 'carga'); await sleep(2500) }
// Menu y selector, como fracciones de la pantalla (lienzo 1024x600).
const MENU = { online: [.5, .537], bot: [.5, .652], split: [.5, .767], stacked: [.365, .883], arenas: [.635, .883] }
const menu = async (page, what) => { const [w, h] = await page.eval('[innerWidth, innerHeight]'); await page.tap(w * MENU[what][0], h * MENU[what][1]) }
// Pantalla de preparacion: (x, y) en el lienzo de 1024x600 desde el centro, y hacia arriba.
const setup = async (page, x, y) => { const [w, h] = await page.eval('[innerWidth, innerHeight]'), k = Math.min(w / 1024, h / 600); await page.tap(w / 2 + x * k, h / 2 - y * k) }
const start = page => setup(page, 190, -250)
const card = async (page, map) => { await setup(page, (map % 3 - 1) * 235, map < 3 ? 14 : -128); await sleep(900); await start(page) }
// En la tablet el primer toque pide pantalla completa y cambia las medidas: se hace antes de calcular coordenadas.
const fullscreen = async page => { if (page.port !== 9333) return; await page.tap(12, 40); await sleep(3500); const r = await page.eval('innerWidth+"x"+innerHeight+" completa="+!!document.fullscreenElement'); log('pantalla', r); if (!/=true$/.test(r)) throw new Error('la tablet no quedo en pantalla completa: ' + r) }
const playing = page => until(async () => (await page.state())?.playing, 90000, 'que empiece la partida')

;(async () => {
  const TAB = +(process.env.TAB_PORT || 9333)   // 9334 = ensayo en la PC, sin grabar
  if (TAB === 9333) {   // si el forward fallo, en ese puerto puede contestar otro Chrome de la PC: no tocarlo
    const v = await (await fetch('http://127.0.0.1:9333/json/version')).json()
    if (!v['Android-Package'] && !/Android/.test(v['User-Agent'] || '')) throw new Error('en el 9333 no esta la tablet: ' + v['User-Agent'])
  }
  const tab = await cdp(TAB)
  if (TAB !== 9333 && mode === 'split') { await tab.send('Emulation.setDeviceMetricsOverride', { width: 1024, height: 600, deviceScaleFactor: 1, mobile: false }); await tab.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 }) }
  const URL = URL_BASE + (TAB !== 9333 ? '&touch=1&w=1024' : '')
  const report = { mode }
  if (mode === 'objetos') {   // VS IA quieta; los nueve objetos aparecen alternando en (-4,-12) y (4,-12) del mapa
    const map = +(process.env.MAPA || 5)
    await tab.goto(URL + '&demo=1'); await sleep(3000); await waitReady(tab); await fullscreen(tab)
    const rec = TAB === 9333 ? record('objetos', 75) : await screencast(tab, 'objetos')
    await sleep(1500); await menu(tab, 'bot'); await sleep(2500); await card(tab, map); await playing(tab)
    const c = (await centers(tab, ['move']))[0], picked = () => tab.logs.filter(l => / pickup \w+ ->/.test(l)).length
    await tab.touch('touchStart', [{ x: c.x, y: c.y, id: 0 }])
    for (const t0 = Date.now(); picked() < 9 && Date.now() - t0 < 55000;) {
      const me = (await tab.state()).players.find(p => p.local), dx = map * 400 + (picked() % 2 === 0 ? -4 : 4) - me.x, dz = -12 - me.z, d = Math.hypot(dx, dz)
      const k = d > .6 ? 58 * Math.min(1, d / 2) / d : 0
      await tab.touch('touchMove', [{ x: c.x + dx * k, y: c.y - dz * k, id: 0 }]); await sleep(90)
    }
    await sleep(2000); await tab.touch('touchEnd', [])
    await rec.save()
    dump('tablet', tab)
    const marks = tab.logs.filter(l => / pickup \w+ ->/.test(l)).map(l => [l.match(/pickup (\w+)/)[1], l.slice(0, 12)])
    fs.writeFileSync(path.join(out, 'objetos.json'), JSON.stringify({ started: rec.started, marks }))
    log('recogidos', marks.length, marks.map(m => m[0]).join(' '))
    tab.close(); process.exit(0)
  }
  if (mode === 'split') {
    await tab.goto(URL); await sleep(3000); await waitReady(tab); await fullscreen(tab)
    await tab.send('Network.emulateNetworkConditions', { offline: true, latency: 0, downloadThroughput: -1, uploadThroughput: -1 })
    log('red del navegador cortada')
    const rec = process.env.NOREC ? { save: async () => {} } : TAB === 9333 ? record('split', 170) : await screencast(tab, 'split')
    await sleep(3000)
    await tab.shot('menu.png')
    const map = +(process.env.MAPA || 0)
    for (const stacked of [false, true]) {
      const tag = stacked ? 'arriba_abajo' : 'izq_der'
      if (stacked) { await menu(tab, 'stacked'); await sleep(1500); await tab.shot('menu_check.png') }
      await menu(tab, 'split'); await sleep(2500); await tab.shot('selector.png'); await card(tab, map); log('SPLIT SCREEN', tag)
      await playing(tab); await tab.shot(`${tag}_inicio.png`); await tab.eval('perfReset()')
      await checkForward(tab, [
        { ids: ['move', 'fire'], facing: stacked ? 0 : -90, pick: s => [s.players.find(p => p.local)] },
        { ids: ['move2', 'fire2'], facing: stacked ? 180 : 90, pick: s => [s.players.find(p => !p.local)] }])
      await fight([
        { page: tab, ids: ['move', 'fire'], facing: stacked ? 0 : -90, brain: brain(stacked ? .45 : .85), pick: s => [s.players.find(p => p.local), s.players.find(p => !p.local)] },
        { page: tab, ids: ['move2', 'fire2'], facing: stacked ? 180 : 90, brain: brain(stacked ? .85 : .45), pick: s => [s.players.find(p => !p.local), s.players.find(p => p.local)] }
      ], 66000, async () => { if (process.env.PERFIL) {   // 7 s de perfil de CPU en plena pelea
          await tab.send('Profiler.enable'); await tab.send('Profiler.setSamplingInterval', { interval: 2000 }); await tab.send('Profiler.start')
          await sleep(7000)
          fs.writeFileSync(path.join(out, tag + '.cpuprofile'), JSON.stringify((await tab.send('Profiler.stop')).result.profile))
        }
        if (process.env.NOREC) report[tag + '_dibujos'] = await tab.eval(DIBUJOS); else await tab.shot(`${tag}_pelea.png`) })
      report[tag] = { perf: await tab.eval('perfReport()'), players: (await tab.state()).players }
      await sleep(3500); await tab.shot(`${tag}_resultado.png`)
      if (!stacked) { const [lx, ly] = await tab.eval('[innerWidth*Number(' + (process.env.LOBBY_X || .5) + '), innerHeight*Number(' + (process.env.LOBBY_Y || .65) + ')]'); await tab.tap(lx, ly); await sleep(9000); await tab.shot('menu_vuelta.png') }
    }
    await rec.save()
    await tab.send('Network.emulateNetworkConditions', { offline: false, latency: 0, downloadThroughput: -1, uploadThroughput: -1 })
  } else {
    const pc = await cdp(9334)
    await pc.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 })
    await pc.goto(URL_BASE + '&touch=1&w=1280' + (process.env.PC_EXTRA || '')); await tab.goto(URL); await sleep(3000)
    await waitReady(pc); await waitReady(tab); await fullscreen(tab)
    const rec = process.env.NOREC ? { started: 0, save: async () => {} } : TAB === 9333 ? record('online', 150) : await screencast(tab, 'online')
    if (!process.env.NOREC) await pc.send('Page.startScreencast', { format: 'jpeg', quality: 70, maxWidth: 1024, maxHeight: 600, everyNthFrame: 3 })
    await sleep(2000)
    const [pw, ph] = await pc.eval('[innerWidth, innerHeight]'), [tw, th] = await tab.eval('[innerWidth, innerHeight]')
    await menu(pc, 'online'); await menu(tab, 'online'); log('PLAY ONLINE'); await sleep(6000)
    await pc.tap(pw / 2 - ph * .178, ph * .429); await sleep(500)   // con touch=1 la PC se llamaria "TabletNN": boton Rambo
    await pc.tap(pw / 2, ph * .745); log('crear sala'); await sleep(14000); await tab.shot('lobby_tablet.png')
    await tab.tap(tw / 2, th * Number(process.env.JOIN_Y || .525)); log('unirse')
    await playing(pc); await playing(tab); await tab.eval('perfReset()'); await pc.eval('perfReset()')
    const mine = s => [s.players.find(p => p.local), s.players.find(p => !p.local)]
    await fight([{ page: tab, ids: ['move', 'fire'], brain: brain(.75), pick: mine }, { page: pc, ids: ['move', 'fire'], brain: brain(.6), pick: mine }],
      66000, async () => { if (process.env.NOREC) { report.dibujos = await tab.eval(DIBUJOS); await tab.shot('online_tablet_pelea.png') } else { await tab.shot('online_tablet_pelea.png'); await pc.shot('online_pc_pelea.png') } })
    report.tablet = await tab.eval('perfReport()'); report.pc = await pc.eval('perfReport()')
    await sleep(4000); await tab.shot('online_tablet_resultado.png'); await pc.shot('online_pc_resultado.png')
    if (!process.env.NOREC) await pc.send('Page.stopScreencast')
    fs.writeFileSync(path.join(out, 'pc_frames.json'), JSON.stringify({ tabletStart: rec.started, frames: pc.frames }))
    await rec.save()
    dump('pc', pc)
    report.pcLog = pc.logs.filter(l => /ERROR|Exception|result|joined/i.test(l)).slice(-12)
    pc.close()
  }
  dump('tablet', tab)
  fs.writeFileSync(path.join(out, `${mode}_guion.log`), historia.concat(JSON.stringify(report, null, 1)).join('\n') + '\n')
  report.tabletLog = tab.logs.filter(l => /ERROR|Exception|result|spawned|Split/i.test(l)).slice(-14)
  fs.writeFileSync(path.join(out, `${mode}.json`), JSON.stringify(report, null, 1))
  console.log(JSON.stringify(report, null, 1))
  tab.close(); process.exit(0)
})().catch(e => { console.error('FALLO', e.message); process.exit(1) })
