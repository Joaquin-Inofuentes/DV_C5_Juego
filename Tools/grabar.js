// Graba partidas reales del juego con reloj virtual: cada cuadro dura 1/30 s aunque dibujarlo tarde mas.
// node Tools/grabar.js <carpetaBuildWebGL> <carpetaSalida>
const http = require('http'), fs = require('fs'), path = require('path'), { chromium } = require('playwright')
const ROOT = path.resolve(process.argv[2]), OUT = path.resolve(process.argv[3]), PORT = 8298
const TYPES = { '.html': 'text/html', '.js': 'application/javascript', '.wasm': 'application/wasm', '.data': 'application/octet-stream', '.json': 'application/json' }
const CLOCK = `(() => {
  let vt = 0, manual = false; const raf = requestAnimationFrame.bind(window), now = performance.now.bind(performance), queue = []
  window.requestAnimationFrame = cb => manual ? queue.push(cb) : raf(cb)
  performance.now = () => manual ? vt : now()
  window.__manual = () => { vt = now(); manual = true }
  window.__step = ms => { vt += ms; queue.splice(0).forEach(c => c(vt)) }
})()`
// nombre, parametros, segundos de juego antes de grabar, segundos grabados, saltar la escena de campaña
const CLIPS = [
  ['color', '', 6, 2.5], ['equipos', 'modo=1&jug=8', 12, 4], ['supervivencia', 'modo=4&jug=4', 45, 4], ['bandera', 'modo=2&jug=8', 14, 3.5],
  ['jefe', 'modo=5&jug=4&nivel=17', 30, 4, true], ['ventisca', 'modo=4&jug=4&mapa=48', 38, 4], ['moba', 'modo=6&jug=6', 30, 3.5],
  ['rts', 'modo=7&jug=4', 35, 3.5], ['escolta', 'modo=3&jug=8', 14, 3], ['versus', 'modo=8&jug=6', 25, 3], ['menu', '', 6, 2]
]
http.createServer((req, res) => {
  let file = path.join(ROOT, decodeURIComponent(req.url.split('?')[0])); if (file.endsWith('/') || file === ROOT) file = path.join(ROOT, 'index.html')
  fs.readFile(file, (err, data) => { if (err) { res.writeHead(404); return res.end() } res.writeHead(200, { 'Content-Type': TYPES[path.extname(file)] || 'application/octet-stream' }); res.end(data) })
}).listen(PORT, async () => {
  const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
  for (const [name, query, warm, seconds, skip] of CLIPS) {
    if (process.argv[4] && !process.argv[4].split(',').includes(name)) continue
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1.5 })
    await page.addInitScript(CLOCK)
    const args = query ? `?${query}&bots=1&auto=1&verbose=1&color=0` : name === 'menu' ? '?color=0' : ''
    await page.goto(`http://localhost:${PORT}/${args}`, { timeout: 90000 })
    await page.waitForTimeout(9000)
    await page.addStyleTag({ content: '#nav{display:none!important}' })
    if (query) {   // VS AI y START
      await page.mouse.click(640, 471); await page.waitForTimeout(2500); await page.mouse.click(868, 660); await page.waitForTimeout(4000)
      if (skip) await page.mouse.click(1174, 42)
    }
    await page.waitForTimeout(warm * 1000)
    await page.evaluate(() => window.__manual()); await page.waitForTimeout(300)
    const dir = path.join(OUT, name); fs.mkdirSync(dir, { recursive: true })
    const cdp = await page.context().newCDPSession(page)
    for (let i = 0; i < seconds * 30; i++) {
      await page.evaluate(() => window.__step(1000 / 30))
      const shot = await cdp.send('Page.captureScreenshot', { format: 'jpeg', quality: 92 })
      fs.writeFileSync(path.join(dir, String(i).padStart(4, '0') + '.jpg'), Buffer.from(shot.data, 'base64'))
    }
    console.log('listo', name)
    await page.close()
  }
  await browser.close(); process.exit(0)
})
