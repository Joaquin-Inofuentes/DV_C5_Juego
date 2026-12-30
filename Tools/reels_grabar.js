// Tomas verticales (y la tabla final apaisada) para los reels. Reloj virtual: cada cuadro dura 1/30 s.
// node Tools/reels_grabar.js <carpetaBuildWebGL> <carpetaSalida> [toma1,toma2]
const http = require('http'), fs = require('fs'), path = require('path'), { chromium } = require('playwright')
const ROOT = path.resolve(process.argv[2]), OUT = path.resolve(process.argv[3]), PORT = 8297, ONLY = process.argv[4] && process.argv[4].split(',')
const TYPES = { '.html': 'text/html', '.js': 'application/javascript', '.wasm': 'application/wasm' }
const CLOCK = `(() => {
  let vt = 0, manual = false; const raf = requestAnimationFrame.bind(window), now = performance.now.bind(performance), queue = []
  window.requestAnimationFrame = cb => manual ? queue.push(cb) : raf(cb)
  performance.now = () => manual ? vt : now()
  window.__manual = () => { vt = now(); manual = true }
  window.__step = ms => { vt += ms; queue.splice(0).forEach(c => c(vt)) }
})()`
// nombre, modo, parametros, segundos de espera, segundos grabados
const CLIPS = [
  ['horda', 4, 'jug=4&cine=1', 18, 7], ['zombie', 4, 'jug=4&mapa=7&cine=6', 24, 7], ['jefe', 5, 'jug=4&nivel=17&cine=2', 28, 4],
  ['ventisca', 4, 'jug=4&mapa=48&cine=3', 30, 4], ['orbita', 1, 'jug=8&cine=2', 12, 4], ['cerca', 1, 'jug=8&cine=4', 16, 4],
  ['solo', 0, 'jug=8&cine=1', 11, 4], ['bandera', 2, 'jug=8&cine=1', 15, 4], ['escolta', 3, 'jug=8&cine=3', 15, 4],
  ['moba', 6, 'jug=6&cine=3', 30, 4], ['rts', 7, 'nivel=7&jug=4&cine=3', 45, 5], ['versus', 8, 'jug=6&cine=4', 24, 4],
  // Como se ve jugando, con la pantalla del juego.
  ['j_horda', 4, 'jug=4&mapa=7', 16, 12], ['j_equipos', 1, 'jug=8', 12, 8], ['j_moba', 6, 'jug=6', 30, 5], ['j_rts', 7, 'nivel=7&jug=4', 45, 5],
  ['tabla', 1, 'jug=6&matchseconds=25', 0, 6, true]
]
const server = http.createServer((q, r) => {
  let f = path.join(ROOT, q.url.split('?')[0].replace(/\/$/, '/index.html'))
  fs.readFile(f, (e, d) => { if (e) { r.statusCode = 404; return r.end() } let n = f; if (n.endsWith('.br')) { r.setHeader('Content-Encoding', 'br'); n = n.slice(0, -3) } r.setHeader('Content-Type', TYPES[path.extname(n)] || 'application/octet-stream'); r.end(d) })
})
async function record([name, mode, query, warm, seconds, table]) {
  const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
  try {
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1.5 })
    const log = []; page.on('console', m => log.push(m.text()))
    await page.addInitScript(CLOCK)
    await page.goto(`http://localhost:${PORT}/?color=0&modo=${mode}&bots=1&auto=1&verbose=1&nocine=1&nombre=Terminator&${query}`, { timeout: 120000 })
    await page.waitForFunction('window.ready', null, { timeout: 180000 }); await page.waitForTimeout(6000)
    const tap = async (x, y, w = 2000) => { await page.mouse.click(x, y, { delay: 150 }); await page.waitForTimeout(w) }
    await tap(412, 468); await tap(844, 468); await tap(1036, 660)
    if ([1, 2, 3, 6].includes(mode)) await tap(376, 360)
    await tap(1036, 660, 5000)
    await page.addStyleTag({ content: '#nav,#back,#opts,#cmd,#move,#fire,#msg,#rot,#menu{display:none!important}' })
    if (!table) await page.setViewportSize({ width: 720, height: 1280 })
    await page.waitForTimeout(warm * 1000)
    if (table) { for (let i = 0; i < 200 && !log.some(l => /moved the match to Finished/.test(l)); i++) await page.waitForTimeout(500) }
    const dir = path.join(OUT, name); fs.rmSync(dir, { recursive: true, force: true }); fs.mkdirSync(dir, { recursive: true })
    await page.evaluate(() => window.__manual()); await page.waitForTimeout(300)
    // La tabla aparece 1,2 s despues del final: se avanza hasta justo antes para grabar su animacion.
    if (table) for (let i = 0; i < 33; i++) { await page.evaluate(() => window.__step(1000 / 30)); await page.waitForTimeout(60) }
    const cdp = await page.context().newCDPSession(page)
    for (let i = 0; i < seconds * 30; i++) {
      await page.evaluate(() => window.__step(1000 / 30))
      const shot = await cdp.send('Page.captureScreenshot', { format: 'jpeg', quality: 92 })
      fs.writeFileSync(path.join(dir, String(i).padStart(4, '0') + '.jpg'), Buffer.from(shot.data, 'base64'))
    }
    console.log('listo', name, log.some(l => /Phase -> Playing/.test(l)) ? '' : '(NO llego a jugar)')
  } catch (e) { console.log('fallo', name, e.message.split('\n')[0]) }
  await browser.close()
}
server.listen(PORT, async () => {
  const todo = CLIPS.filter(c => !ONLY || ONLY.includes(c[0]))
  const worker = async () => { for (let c; (c = todo.shift());) await record(c) }
  await Promise.all([1, 2, 3].map(worker)); server.close(); process.exit(0)
})
