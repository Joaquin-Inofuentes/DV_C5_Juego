// Graba partidas reales del juego con reloj virtual (cada cuadro dura 1/30 s aunque dibujarlo tarde mas)
// y con la camara de cine del juego (-cine=1..7). Saca tomas horizontales, verticales y fotos sueltas.
// node Tools/grabar.js <carpetaBuildWebGL> <carpetaSalida> [clip1,clip2]
const http = require('http'), fs = require('fs'), path = require('path'), { chromium } = require('playwright')
const ROOT = path.resolve(process.argv[2]), OUT = path.resolve(process.argv[3]), PORT = 8298, ONLY = process.argv[4] && process.argv[4].split(',')
const TYPES = { '.html': 'text/html', '.js': 'application/javascript', '.wasm': 'application/wasm', '.data': 'application/octet-stream', '.json': 'application/json' }
const CLOCK = `(() => {
  let vt = 0, manual = false; const raf = requestAnimationFrame.bind(window), now = performance.now.bind(performance), queue = []
  window.requestAnimationFrame = cb => manual ? queue.push(cb) : raf(cb)
  performance.now = () => manual ? vt : now()
  window.__manual = () => { vt = now(); manual = true }
  window.__step = ms => { vt += ms; queue.splice(0).forEach(c => c(vt)) }
})()`
// nombre, parametros, segundos de juego antes de grabar, segundos grabados
const CLIPS = [
  ['persecucion', 'modo=4&jug=4&cine=1', 16, 14], ['horda', 'modo=4&jug=4&cine=2&mapa=7', 24, 14],
  ['orbita', 'modo=1&jug=8&cine=2', 12, 3], ['cerca', 'modo=1&jug=8&cine=4', 16, 3],
  ['bandera', 'modo=2&jug=8&cine=1', 14, 3], ['escolta', 'modo=3&jug=8&cine=3', 14, 3],
  ['jefe', 'modo=5&jug=4&nivel=17&cine=2', 28, 3], ['ventisca', 'modo=4&jug=4&mapa=48&cine=3', 34, 3],
  ['versus', 'modo=8&jug=6&cine=4', 24, 3], ['moba', 'modo=6&jug=6&cine=3', 30, 3],
  ['rts', 'modo=7&nivel=7&jug=4&cine=3', 45, 8], ['general', 'modo=7&nivel=10&jug=4&cine=2', 40, 3],
  ['solo', 'modo=0&jug=8&cine=1', 10, 3], ['zombie', 'modo=4&jug=4&mapa=7&cine=6', 24, 14], ['aerea', 'modo=1&jug=8', 12, 5]
]
// Fotos sueltas: retratos para el poster.
const STILLS = [['heroe0', 'modo=4&jug=4&cine=5&color=0', 30], ['heroe1', 'modo=1&jug=8&cine=5&color=1', 14], ['heroe2', 'modo=1&jug=8&cine=7&color=2', 14], ['heroe4', 'modo=4&jug=4&cine=4&color=4&mapa=48', 35],
  // Capturas del juego tal como se ve al jugar.
  ['juego_equipos', 'modo=1&jug=8', 14, 'l'], ['juego_horda', 'modo=4&jug=4&mapa=7', 22, 'l'], ['juego_bandera', 'modo=2&jug=8', 16, 'l'],
  ['juego_rts', 'modo=7&nivel=7&jug=4', 50, 'l'], ['juego_moba', 'modo=6&jug=6', 35, 'l']]

const server = http.createServer((req, res) => {
  let file = path.join(ROOT, decodeURIComponent(req.url.split('?')[0])); if (file.endsWith('/') || file === ROOT) file = path.join(ROOT, 'index.html')
  fs.readFile(file, (err, data) => { if (err) { res.writeHead(404); return res.end() } const br = file.endsWith('.br'), ext = path.extname(br ? file.slice(0, -3) : file)
    res.writeHead(200, { 'Content-Type': TYPES[ext] || 'application/octet-stream', ...(br ? { 'Content-Encoding': 'br' } : {}) }); res.end(data) })
})

async function open(browser, query, width, height, scale) {
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: scale })
  await page.addInitScript(CLOCK)
  const color = /color=/.test(query) ? '' : '&color=0'
  await page.goto(`http://localhost:${PORT}/?${query}&bots=1&auto=1&verbose=1&nocine=1${color}`, { timeout: 120000 })
  await page.waitForFunction('window.ready', null, { timeout: 180000 }); await page.waitForTimeout(6000)
  // Jugar, Solo, Siguiente (modo), equipo (si el modo lo pide) y Empezar.
  const mode = Number((/modo=(\d+)/.exec(query) || [0, 1])[1])
  const tap = async (x, y, wait) => { await page.mouse.click(x, y, { delay: 150 }); await page.waitForTimeout(wait) }
  await tap(413, 473, 3000); await tap(843, 467, 3000); await tap(1033, 660, 3000)
  if (mode !== 4 && mode !== 5) await tap(373, 360, 3000)
  await tap(1033, 660, 8000)
  await page.addStyleTag({ content: '#nav,#cmd,#move,#fire,#msg,#rot,#menu{display:none!important}' })
  await page.setViewportSize({ width, height })
  return page
}

server.listen(PORT, async () => {
  const jobs = []
  for (const [name, query, warm, seconds] of CLIPS) for (const [suffix, w, h] of [['', 1280, 720], ['_v', 720, 1280]]) jobs.push({ name: name + suffix, query, warm, seconds, w, h, scale: 1.5 })
  for (const [name, query, warm, wide] of STILLS) jobs.push({ name, query, warm, still: 8, w: wide ? 1280 : 1000, h: wide ? 720 : 1500, scale: wide ? 1.5 : 2 })
  const todo = jobs.filter(j => !ONLY || ONLY.some(o => j.name.startsWith(o)))
  const worker = async () => {
    for (let job; (job = todo.shift());) {
      const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
      try {
        const page = await open(browser, job.query, job.w, job.h, job.scale)
        await page.waitForTimeout(job.warm * 1000)
        const dir = path.join(OUT, job.name); fs.rmSync(dir, { recursive: true, force: true }); fs.mkdirSync(dir, { recursive: true })
        await page.evaluate(() => window.__manual()); await page.waitForTimeout(300)
        const cdp = await page.context().newCDPSession(page)
        const frames = job.still || job.seconds * 30
        for (let i = 0; i < frames; i++) {
          // Las fotos sueltas se separan medio segundo de juego entre si.
          for (let k = 0; k < (job.still ? 15 : 1); k++) await page.evaluate(() => window.__step(1000 / 30))
          const shot = await cdp.send('Page.captureScreenshot', { format: 'jpeg', quality: 93 })
          fs.writeFileSync(path.join(dir, String(i).padStart(4, '0') + '.jpg'), Buffer.from(shot.data, 'base64'))
        }
        console.log('listo', job.name)
      } catch (e) { console.log('fallo', job.name, e.message.split('\n')[0]) }
      await browser.close()
    }
  }
  await Promise.all([1, 2, 3, 4].map(worker)); server.close(); process.exit(0)
})
