// Recorre todas las pantallas del juego publicado y las guarda. node Tools/recorrido.js <puerto> <carpeta> <perfil> <caso>...
// perfil: pc | cel   caso: nombre:tipo:modo:jugadores:nivel:mapa:segundos   (tipo: bot | split | splitv | online)
const fs = require('fs'), path = require('path')
const BASE = process.env.URL_JUEGO || 'https://html-classic.itch.zone/html/21997129/index.html'
const [port, outDir, perfil, ...cases] = process.argv.slice(2)
const out = path.resolve(outDir); fs.mkdirSync(out, { recursive: true })
const sleep = ms => new Promise(r => setTimeout(r, ms))
const P = { pc: { W: 960, H: 540, touch: false }, cel: { W: 844, H: 390, touch: true } }[perfil]

async function open () {
  const t = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(x => x.type === 'page' && x.webSocketDebuggerUrl)
  const ws = new WebSocket(t.webSocketDebuggerUrl); await new Promise((r, j) => { ws.onopen = r; ws.onerror = j })
  let id = 0; const wait = new Map(), logs = []
  const send = (method, params = {}) => new Promise((r, j) => {
    const n = ++id, timer = setTimeout(() => j(new Error(method + ': sin respuesta')), 90000)
    wait.set(n, m => { clearTimeout(timer); r(m) }); ws.send(JSON.stringify({ id: n, method, params }))
  })
  ws.onmessage = e => {
    const m = JSON.parse(e.data)
    if (m.id) { wait.get(m.id)?.(m); wait.delete(m.id) } else if (m.method === 'Runtime.consoleAPICalled') logs.push(m.params.args.map(a => a.value).join(' '))
    else if (m.method === 'Runtime.exceptionThrown') logs.push('Exception ' + (m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text))
  }
  await send('Runtime.enable'); await send('Page.enable')
  const eval_ = async x => (await send('Runtime.evaluate', { expression: x, returnByValue: true, awaitPromise: true })).result?.result?.value
  const tap = async (x, y) => {
    if (P.touch) { await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y, id: 9 }] }); await sleep(350); await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] }) } else {
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y }); await sleep(100)
      await send('Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', buttons: 1, clickCount: 1 }); await sleep(250)
      await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x, y, button: 'left', buttons: 0, clickCount: 1 })
    }
  }
  const shot = async name => fs.writeFileSync(path.join(out, `${perfil}_${name}.png`), Buffer.from((await send('Page.captureScreenshot')).result.data, 'base64'))
  return { send, logs, eval: eval_, tap, shot }
}

// Los botones se ubican en proporcion a la pantalla, medidos en 960x540 (el interfaz escala con el alto).
const at = (dx, y) => [P.W / 2 + dx * P.H / 540, y * P.H / 540]

;(async () => {
  const tab = await open()
  await tab.send('Emulation.setDeviceMetricsOverride', { width: P.W, height: P.H, deviceScaleFactor: 1, mobile: false })
  if (P.touch) await tab.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 })
  for (const c of cases) {
    const [name, kind, mode, size, level, map, secs] = c.split(':')
    tab.logs.length = 0
    await tab.send('Page.navigate', { url: `${BASE}?v=${Date.now()}&estado=1&auto=1&modo=${mode}&jug=${size}&nivel=${level}${P.touch ? '&touch=1' : ''}` })
    await sleep(1500); await tab.shot(name + '_0carga')
    const t = Date.now()
    while (Date.now() - t < 90000 && !(await tab.eval('window.ready === true'))) await sleep(500)
    const load = ((Date.now() - t) / 1000 + 1.5).toFixed(1)
    await tab.eval('document.documentElement.requestFullscreen = null'); await sleep(4000); await tab.shot(name + '_1menu')
    if (kind === 'splitv') { await tab.tap(...at(-126, 482)); await sleep(800); await tab.shot(name + '_1menu_vertical') }
    await tab.tap(...at(0, kind === 'online' ? 289 : kind === 'bot' ? 353 : 418)); await sleep(3000); await tab.shot(name + '_2seleccion')
    if (kind === 'online') {
      await tab.tap(...at(-96, 232)); await sleep(800); await tab.tap(...at(0, 402)); await sleep(12000); await tab.shot(name + '_3sala')
      await tab.tap(...at(0, 480))
    } else {
      if (+map >= 0) { await tab.tap(...at([-161, 0, 161][+map % 3], +map < 3 ? 190 : 305)); await sleep(600) }
      await tab.tap(...at(172, 496))
    }
    await sleep(4000); await tab.shot(name + '_4inicio')
    await sleep(8000); await tab.shot(name + '_5juego')
    let done = false; const t0 = Date.now(); let mid = false
    while (Date.now() - t0 < +secs * 1000 && !done) {
      await sleep(2000)
      done = tab.logs.some(l => /Announcing result/.test(l))
      if (!mid && Date.now() - t0 > 14000) { mid = true; await tab.shot(name + '_6mitad') }
    }
    if (done) { await sleep(1500); await tab.shot(name + '_7final_a'); await sleep(mode === '5' ? 22000 : 5000); await tab.shot(name + '_8resultado') }
    const bad = [...new Set(tab.logs.filter(l => /Exception|NullReference|IndexOutOf|MissingReference/.test(l) && !/indexedDB|UnityCache/.test(l)).map(l => l.slice(0, 200)))]
    console.log(perfil, name, 'carga', load + 's', done ? 'TERMINO' : 'sin final en ' + secs + 's', bad.length ? 'ERRORES ' + JSON.stringify(bad.slice(0, 3)) : 'sin errores')
  }
  process.exit(0)
})().catch(e => { console.error(e.message); process.exit(1) })
