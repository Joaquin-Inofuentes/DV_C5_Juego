// Control de una pestaña por CDP: node Tools/cdp.js <puerto> <comando...>
//   goto URL | shot archivo.png | eval "js" | tap x y | drag x y dx dy ms | dos x1 y1 dx1 dy1 x2 y2 dx2 dy2 ms
const fs = require('fs')
const [port, cmd, ...a] = process.argv.slice(2)
const sleep = ms => new Promise(r => setTimeout(r, ms))
// Tope duro: si la pestaña muere (p. ej. se queda sin memoria) el script no puede quedarse esperando para siempre.
setTimeout(() => { console.error('cdp.js: sin respuesta, corto'); process.exit(2) }, 120000).unref()
;(async () => {
  const t = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find(x => x.type === 'page' && x.webSocketDebuggerUrl)
  const ws = new WebSocket(t.webSocketDebuggerUrl); await new Promise((r, j) => { ws.onopen = r; ws.onerror = j })
  let id = 0; const wait = new Map()
  ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) wait.get(m.id)?.(m) }
  const send = (method, params = {}) => new Promise(r => { wait.set(++id, r); ws.send(JSON.stringify({ id, method, params })) })
  const touch = (type, pts) => send('Input.dispatchTouchEvent', { type, touchPoints: pts.map((p, i) => ({ x: p[0], y: p[1], id: i })) })
  const mouse = (type, x, y) => send('Input.dispatchMouseEvent', { type, x, y, button: 'left', buttons: type === 'mouseReleased' ? 0 : 1, clickCount: 1 })
  if (cmd === 'perfil') {   // perfil de CPU: archivo segundos
    await send('Profiler.enable'); await send('Profiler.setSamplingInterval', { interval: 1500 }); await send('Profiler.start')
    await sleep(+a[1] * 1000)
    fs.writeFileSync(a[0], JSON.stringify((await send('Profiler.stop')).result.profile))
  }
  if (cmd === 'goto') await send('Page.navigate', { url: a[0] })
  if (cmd === 'eval') console.log(JSON.stringify((await send('Runtime.evaluate', { expression: a[0], returnByValue: true, awaitPromise: true })).result?.result?.value))
  if (cmd === 'shot') { const r = await send('Page.captureScreenshot'); fs.writeFileSync(a[0], Buffer.from(r.result.data, 'base64')) }
  if (cmd === 'tap') {
    const [x, y] = a.map(Number)
    if (port === '9333') { await touch('touchStart', [[x, y]]); await sleep(400); await touch('touchEnd', []) } else { await mouse('mouseMoved', x, y); await mouse('mousePressed', x, y); await sleep(150); await mouse('mouseReleased', x, y) }
  }
  if (cmd === 'sticks') {   // los dos sticks a la vez durante N segundos, girando
    const [lx, ly, rx, ry, secs] = a.map(Number), R = 60
    await touch('touchStart', [[lx, ly], [rx, ry]])
    for (let t0 = Date.now(); Date.now() - t0 < secs * 1000;) {
      const s = (Date.now() - t0) / 1000
      await touch('touchMove', [[lx + R * Math.cos(s * 1.3), ly + R * Math.sin(s * 1.3)], [rx + R * Math.cos(s * .7 + 2), ry + R * Math.sin(s * .7 + 2)]])
      await sleep(120)
    }
    await touch('touchEnd', [])
  }
  ws.close()
})()
