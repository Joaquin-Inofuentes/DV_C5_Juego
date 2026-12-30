// Prueba local de lo que la prueba en linea no cubre: el tren mata lo que pisa, al caer pasas a un bot libre
// y la musica de accion entra con la pelea. Uso: node Tools/nettest/tren.js <carpeta del build WebGL>
const { chromium } = require('playwright'), http = require('http'), fs = require('fs'), path = require('path');
const root = process.argv[2], out = 'nettest-out';
fs.mkdirSync(out, { recursive: true });
const server = http.createServer((q, r) => {
  let file = path.join(root, q.url.split('?')[0].replace(/\/$/, '/index.html'));
  fs.readFile(file, (error, data) => {
    if (error) { r.statusCode = 404; return r.end(); }
    if (file.endsWith('.br')) { r.setHeader('Content-Encoding', 'br'); file = file.slice(0, -3); }
    r.setHeader('Content-Type', { '.html': 'text/html', '.js': 'application/javascript', '.wasm': 'application/wasm' }[path.extname(file)] || 'application/octet-stream');
    r.end(data);
  });
});
const sleep = ms => new Promise(r => setTimeout(r, ms));
(async () => {
  await new Promise(r => server.listen(8124, r));
  const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
  const log = [];
  page.on('console', m => log.push(m.text().slice(0, 300)));
  page.on('pageerror', e => log.push('PAGEERR ' + e.message));
  await page.addInitScript(() => {
    window.__music = [];
    const play = HTMLMediaElement.prototype.play;
    HTMLMediaElement.prototype.play = function () { if (!window.__music.includes(this)) window.__music.push(this); return play.apply(this, arguments); };
  });
  await page.goto('http://localhost:8124/?verbose=1&estado=1&color=1&modo=4&mapa=1&jug=4&bots=1&nivel=0&sala=tren' + Date.now());
  await page.waitForFunction('window.ready', null, { timeout: 180000 });
  await sleep(8000);
  const click = async (x, y, w = 1500) => { await page.mouse.click(x, y); await sleep(w); };
  await click(868, 468); await click(268, 468); await click(388, 468);
  await sleep(15000);
  await click(1036, 660); await click(1036, 660, 500);
  const state = () => page.evaluate(() => { try { return JSON.parse(window.gameState); } catch (e) { return null; } });
  for (let t = 0; t < 60 && !(await state())?.playing; t++) await sleep(1000);
  const songs = new Set();
  const took = () => log.filter(x => /took over AI soldier/.test(x));
  // Se camina hacia las vias (z = 0) y se espera el tren; al pasar a un bot, se vuelve a caminar.
  let held = null, samples = [], lastZ = 999, stuck = 0;
  const hold = async key => { if (held === key) return; if (held) await page.keyboard.up(held); held = key; if (key) await page.keyboard.down(key); };
  const end = Date.now() + 150000;
  while (Date.now() < end && took().length < 1) {
    const s = await state(), me = s && s.players.find(p => p.local);
    if (me) {
      samples.push(`${me.id} x=${me.x} z=${me.z} hp=${me.hp}`);
      // Si algo lo traba, se corre de costado y vuelve a encarar las vias.
      const far = Math.abs(me.z) > 1.2;
      if (far && Math.abs(me.z - lastZ) < 0.05) stuck++; else stuck = 0;
      lastZ = me.z;
      if (stuck > 2) { await hold(me.x < 400 ? 'd' : 'a'); await sleep(900); stuck = 0; }
      await hold(me.z > 1.2 ? 's' : me.z < -1.2 ? 'w' : null);
    }
    (await page.evaluate(() => window.__music.filter(m => !m.paused && m.volume > 0.05).map(m => Math.round(m.duration)))).forEach(d => songs.add(d));
    await sleep(500);
  }
  await hold(null);
  await page.screenshot({ path: out + '/tren.png' });
  fs.writeFileSync(out + '/tren.log', log.join('\n'));
  fs.writeFileSync(out + '/tren_posiciones.txt', samples.join('\n'));
  console.log('cambios a bot:', took().length); took().forEach(x => console.log('  ' + x));
  console.log('muertes:', log.filter(x => /died|killed|took over/i.test(x)).slice(-12).join('\n  '));
  console.log('temas que sonaron (s):', [...songs].join(', '));
  console.log('nombre del equipo:', await page.evaluate(() => window.deviceName));
  console.log('excepciones:', log.filter(x => /PAGEERR|Exception/.test(x)).length);
  console.log('ultimas posiciones:\n  ' + samples.slice(-8).join('\n  '));
  await browser.close(); server.close();
})();
