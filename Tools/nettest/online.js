// Prueba en linea con dos navegadores (anfitrion e invitado) contra Photon.
// Uso: node Tools/nettest/online.js <carpeta del build WebGL>
const { chromium } = require('playwright'), http = require('http'), fs = require('fs'), path = require('path');
const root = process.argv[2], out = 'nettest-out';
fs.mkdirSync(out, { recursive: true });

const server = http.createServer((q, r) => {
  const file = path.join(root, q.url.split('?')[0].replace(/\/$/, '/index.html'));
  fs.readFile(file, (error, data) => {
    if (error) { r.statusCode = 404; return r.end(); }
    let name = file;
    if (name.endsWith('.br')) { r.setHeader('Content-Encoding', 'br'); name = name.slice(0, -3); }
    r.setHeader('Content-Type', { '.html': 'text/html', '.js': 'application/javascript', '.wasm': 'application/wasm' }[path.extname(name)] || 'application/octet-stream');
    r.end(data);
  });
});

const results = [], seen = [];
const sleep = ms => new Promise(r => setTimeout(r, ms));

// Un navegador por jugador: una pestana oculta se frena y falsearia la prueba.
async function player(name, query) {
  const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
  const p = { name, browser, page, log: [] };
  page.on('console', m => p.log.push(m.text().slice(0, 220)));
  page.on('pageerror', e => p.log.push('PAGEERR ' + e.message));
  seen.push(p);
  await page.goto('http://localhost:8123/?verbose=1' + (query || ''));
  await page.waitForFunction('window.ready', null, { timeout: 180000 });
  await sleep(8000);
  return p;
}
const click = async (p, x, y, wait = 1500) => { await p.page.mouse.click(x, y); await sleep(wait); };
const shot = (p, name) => p.page.screenshot({ path: `${out}/${name}.png` }).catch(() => {});
const count = (p, re) => p.log.filter(x => re.test(x)).length;
async function until(p, re, seconds, times = 1) {
  for (let t = 0; t < seconds; t++) { if (count(p, re) >= times) return true; await sleep(1000); }
  return false;
}
function check(name, ok, detail) { results.push({ name, ok, detail: detail || '' }); console.log((ok ? 'OK    ' : 'FALLA ') + name + ' ' + (detail || '')); }
const close = p => p.browser.close().catch(() => {});

async function room(query) {
  const host = await player('anfitrion', query);
  await click(host, 640, 387, 8000);          // PLAY ONLINE
  await click(host, 640, 527);                // CREATE ROOM
  const created = await until(host, /Phase -> WaitingForPlayers/, 45);
  const guest = await player('invitado');
  await click(guest, 640, 387, 10000);
  await shot(guest, 'lista_de_salas');
  let joined = false;
  for (const y of [400, 430, 375]) {          // primera sala de la lista
    await click(guest, 640, y);
    if (await until(host, /Player .* joined/, 25, 2)) { joined = true; break; }
  }
  if (joined) {
    await sleep(3000);
    await shot(host, 'sala_antes_de_start');
    for (const y of [685, 670, 700]) {        // START NOW: la sala no se llena con 2 de 4
      await click(host, 640, y, 500);
      if (await until(host, /Phase -> (Countdown|Playing)/, 8)) break;
    }
  }
  return { host, guest, created, joined };
}

async function scenario(name, run) {
  try { await run(); }
  catch (e) { check(name + ': la prueba termino', false, e.message.slice(0, 200)); }
  finally {
    for (const p of seen.splice(0)) {
      fs.writeFileSync(`${out}/${name}_${p.name}.log`, p.log.join('\n'));
      const errors = p.log.filter(x => /PAGEERR|Exception|NullReference/.test(x));
      check(`${name}: ${p.name} sin excepciones`, errors.length === 0, errors.slice(0, 2).join(' | '));
      await close(p);
    }
  }
}

(async () => {
  await new Promise(r => server.listen(8123, r));

  await scenario('salida_invitado', async () => {
    const { host, guest, created, joined } = await room();
    check('el anfitrion crea la sala', created);
    check('el invitado entra', joined);
    check('arranca la partida en el anfitrion', await until(host, /Phase -> Playing/, 60));
    check('arranca la partida en el invitado', await until(guest, /Phase -> Playing/, 60));
    await guest.page.keyboard.down('d'); await sleep(2500); await guest.page.keyboard.up('d');
    await sleep(3000);
    await shot(host, 'partida_anfitrion'); await shot(guest, 'partida_invitado');
    await close(guest);
    check('el anfitrion detecta que el invitado se fue', await until(host, /Player .* left/, 40));
    await sleep(8000);
    await shot(host, 'anfitrion_sin_invitado');
  });

  await scenario('salida_anfitrion', async () => {
    const { host, guest, joined } = await room();
    check('segunda sala: el invitado entra', joined);
    check('segunda sala: arranca la partida', await until(guest, /Phase -> Playing/, 60));
    await close(host);
    check('el invitado detecta la caida y vuelve', await until(guest, /Phase -> (Lobby|MainMenu)/, 60));
    await sleep(12000);
    await shot(guest, 'invitado_tras_caida');
    const before = count(guest, /Watching the session list/);
    check('el invitado vuelve a mirar la lista de salas', before >= 2, 'veces: ' + before);
  });

  await scenario('revancha', async () => {
    const { host, guest, joined } = await room('&auto=1');
    check('revancha: el invitado entra', joined);
    check('la partida termina', await until(host, /Announcing result/, 420));
    await sleep(8000);
    await shot(host, 'resultado_anfitrion'); await shot(guest, 'resultado_invitado');
    await click(host, 640, 392); await click(guest, 640, 392);
    check('revancha con los dos: el anfitrion vuelve a jugar', await until(host, /Phase -> Playing/, 90, 2));
    check('revancha con los dos: el invitado vuelve a jugar', await until(guest, /Phase -> Playing/, 90, 2));
    await sleep(5000);
    await shot(guest, 'revancha_invitado');
  });

  server.close();
  const failed = results.filter(r => !r.ok).length;
  const summary = results.map(r => `${r.ok ? 'OK' : 'FALLA'} ${r.name} ${r.detail}`).join('\n');
  const net = fs.readdirSync(out).filter(f => f.endsWith('.log')).map(f => '== ' + f + '\n' + fs.readFileSync(`${out}/${f}`, 'utf8').split('\n')
    .filter(x => /\[REDES\]\[(NET|LOBBY|MATCH|BOOT)\]|WebSocket|PAGEERR|Exception/.test(x)).slice(-25).join('\n')).join('\n');
  const escape = s => s.replace(/%/g, '%25').replace(/\r/g, '').replace(/\n/g, '%0A');
  console.log(`::notice title=resultado::${escape(`fallas=${failed}\n${summary}`)}`);
  console.log(`::notice title=registros::${escape(net.slice(0, 60000))}`);
  process.exit(failed ? 1 : 0);
})();
