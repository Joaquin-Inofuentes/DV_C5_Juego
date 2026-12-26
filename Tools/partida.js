// Partida automatica PC (host, Chrome) contra tablet (join, por CDP) y percentiles de frame.
// node Tools/partida.js http://192.168.0.207:8080/   (requiere build -testbot y `adb forward tcp:9333 localabstract:chrome_devtools_remote`)
const fs = require('fs'), path = require('path'), os = require('os'), { spawn } = require('child_process')
const CHROME = 'C:/Program Files/Google/Chrome/Application/chrome.exe'
const base = process.argv[2], out = path.resolve(process.argv[3] || 'Tools/evidencia'), secs = +(process.argv[4] || 30), extra = process.argv[5] || ''
fs.mkdirSync(out, { recursive: true })

async function cdp (port) {
  const list = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()
  const t = list.find(x => x.type === 'page' && x.webSocketDebuggerUrl)
  if (!t) throw new Error('no hay pestania en el puerto ' + port)
  const ws = new WebSocket(t.webSocketDebuggerUrl); await new Promise((r, j) => { ws.onopen = r; ws.onerror = j })
  let id = 0; const wait = new Map(), logs = []
  ws.onmessage = e => {
    const m = JSON.parse(e.data)
    if (m.id) { wait.get(m.id)?.(m); wait.delete(m.id) } else if (m.method === 'Runtime.consoleAPICalled') logs.push(m.params.args.map(a => a.value).join(' '))
    else if (m.method === 'Runtime.exceptionThrown') logs.push('Exception ' + (m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text))
  }
  const send = (method, params = {}) => new Promise(r => { wait.set(++id, r); ws.send(JSON.stringify({ id, method, params })) })
  await send('Runtime.enable'); await send('Page.enable')
  return {
    logs, send, close: () => ws.close(),
    goto: url => send('Page.navigate', { url }),
    eval: async x => (await send('Runtime.evaluate', { expression: x, returnByValue: true, awaitPromise: true })).result?.result?.value,
    shot: async file => { const r = await send('Page.captureScreenshot'); if (r.result) fs.writeFileSync(file, Buffer.from(r.result.data, 'base64')) }
  }
}

const sleep = ms => new Promise(r => setTimeout(r, ms))
async function until (fn, ms, what) { const t = Date.now(); while (Date.now() - t < ms) { if (await fn()) return (Date.now() - t) / 1000; await sleep(500) } throw new Error('timeout: ' + what) }

;(async () => {
  // Chrome headless propio (no abre ventana ni toma el foco)
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'redes-pc-'))
  const chrome = spawn(CHROME, ['--headless=new', '--remote-debugging-port=9334', '--user-data-dir=' + profile, '--window-size=1280,720',
    '--enable-gpu', '--use-angle=d3d11', '--ignore-gpu-blocklist', '--mute-audio', '--autoplay-policy=no-user-gesture-required', 'about:blank'], { stdio: 'ignore' })
  process.on('exit', () => { try { require('child_process').execSync('taskkill /F /T /PID ' + chrome.pid, { stdio: 'ignore' }) } catch {} })   // nunca dejar Chrome hosteando salas
  await until(() => fetch('http://127.0.0.1:9334/json/version').then(() => true, () => false), 30000, 'chrome PC')
  await sleep(1000)
  const pc = await cdp(9334), tab = await cdp(9333), pcLogs = pc.logs
  const result = {}
  try {
    await pc.goto(base + '?autoplay=host&w=1280')
    result.pcCarga = await until(() => pc.eval('!!window.ready'), 120000, 'carga PC')
    await tab.goto(base + '?autoplay=join&hud=1' + extra)
    await sleep(3000)
    result.tabletCarga = await until(() => tab.eval('!!window.ready'), 240000, 'carga tablet') + 3
    await until(() => tab.logs.some(l => /OK match 1 playing/.test(l)), 150000, 'partida en la tablet')
    await sleep(3000)
    await pc.eval('perfReset()'); await tab.eval('perfReset()')
    if (process.env.PROFILE) { await tab.send('Profiler.enable'); await tab.send('Profiler.setSamplingInterval', { interval: 2000 }); await tab.send('Profiler.start') }
    await sleep(secs * 500)
    await pc.shot(path.join(out, 'pc_partida.png'))
    await tab.shot(path.join(out, 'tablet_partida.png'))
    await sleep(secs * 500)
    if (process.env.PROFILE) fs.writeFileSync(path.join(out, 'tablet.cpuprofile'), JSON.stringify((await tab.send('Profiler.stop')).result.profile))
    result.pc = await pc.eval('perfReport()'); result.tablet = await tab.eval('perfReport()')
    result.sync = { pc: pcLogs.filter(l => /view of/.test(l)).slice(-2), tablet: tab.logs.filter(l => /view of/.test(l)).slice(-2) }
  } catch (e) { result.error = e.message }
  result.errores = { pc: pcLogs.filter(l => /\[ERROR\]|Exception|TIMEOUT/i.test(l)).slice(0, 8), tablet: tab.logs.filter(l => /Exception|TIMEOUT|abort/i.test(l)).slice(0, 8) }
  fs.writeFileSync(path.join(out, 'metricas.json'), JSON.stringify(result, null, 1))
  fs.writeFileSync(path.join(out, 'pc.log'), pcLogs.join('\n')); fs.writeFileSync(path.join(out, 'tablet.log'), tab.logs.join('\n'))
  console.log(JSON.stringify(result, null, 1))
  tab.close(); pc.close(); chrome.kill(); process.exit(result.error ? 1 : 0)
})()
