// Prueba en linea con dos navegadores (anfitrion e invitado) contra Photon.
// Uso: node Tools/nettest/online.js <carpeta del build WebGL> [modo 0..8] [jugadores 1..5]
// Sin modo corre los escenarios de salida y revancha; con modo, tres jugadores en ese modo.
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

// Lista de salas propia de esta corrida: la prueba nunca entra en la partida de una persona.
const LOBBY = 'prueba' + (process.env.GITHUB_RUN_ID || Date.now());

// Un navegador por jugador: una pestana oculta se frena y falsearia la prueba.
async function player(name, query) {
  const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
  const p = { name, browser, page, log: [] };
  page.on('console', m => p.log.push(m.text().slice(0, /Exception/.test(m.text()) ? 1500 : 220)));
  page.on('pageerror', e => p.log.push('PAGEERR ' + e.message));
  seen.push(p);
  // Imita una pestana oculta: el navegador deja de dar cuadros y marca document.hidden.
  await page.addInitScript(() => {
    window.__music = [];
    const play = HTMLMediaElement.prototype.play;
    HTMLMediaElement.prototype.play = function () { if (!window.__music.includes(this)) window.__music.push(this); return play.apply(this, arguments); };
    const raf = window.requestAnimationFrame.bind(window);
    window.__hidden = false;
    window.requestAnimationFrame = f => raf(t => { if (!window.__hidden) f(t); });
    Object.defineProperty(document, 'hidden', { get: () => window.__hidden });
  });
  await page.goto('http://localhost:8123/?verbose=1&sala=' + LOBBY + (query || ''));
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

const hide = (p, hidden) => p.page.evaluate(h => { window.__hidden = h; document.dispatchEvent(new Event('visibilitychange')); }, hidden);

// El invitado tiene que ver lo mismo que el anfitrion: nombres, equipos, puestos, fase y marcador.
async function inSync(label, host, guest) {
  const last = p => p.log.filter(x => x.includes('SNAP ')).slice(-3).map(x => x.slice(x.indexOf('SNAP ')).trim());
  let a = [], b = [], ok = false;
  for (let t = 0; t < 8 && !ok; t++) {
    a = last(host); b = last(guest);
    ok = b.some(x => a.includes(x));
    if (!ok) await sleep(1500);
  }
  check(`${label}: ${guest.name} ve lo mismo que el anfitrion`, ok, ok ? '' : `anfitrion[${a.at(-1)}] invitado[${b.at(-1)}]`);
}

async function room(query, { start = true, guestQuery = '', hideHost = false } = {}) {
  const host = await player('anfitrion', query);
  await click(host, 640, 387, 8000);          // PLAY ONLINE
  await click(host, 640, 527);                // CREATE ROOM
  const created = await until(host, /Phase -> WaitingForPlayers/, 45);
  if (hideHost) await hide(host, true);
  const guest = await player('invitado', guestQuery);
  await click(guest, 640, 387, 10000);
  await shot(guest, 'lista_de_salas');
  let joined = false;
  for (const y of [400, 430, 375]) {          // primera sala de la lista
    await click(guest, 640, y);
    if (await until(host, /Player .* joined/, 25, 2)) { joined = true; break; }
  }
  if (joined && start) {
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
      check(`${name}: ${p.name} sin excepciones`, errors.length === 0, errors.slice(0, 2).join(' | ').slice(0, 1800));
      await close(p);
    }
  }
}

const MODES = ['solos', 'equipos', 'banderas', 'limusina', 'supervivencia', 'campana', 'moba', 'rts', 'versus'];

// La cinematica de la campana tapa la sala: se pasa tocando el centro.
async function skipIntro(p) { for (let i = 0; i < 16; i++) await click(p, 640, 360, 400); }

// Moverse y disparar un rato, como un jugador.
async function playAround(p) {
  for (const key of ['d', 'w', 'a', 's']) {
    await p.page.mouse.move(900, 300);
    await p.page.mouse.down(); await p.page.keyboard.down(key); await sleep(2500);
    await p.page.keyboard.up(key); await p.page.mouse.up();
  }
}

async function match(mode, players) {
  const name = `${MODES[mode]} x${players}`;
  // Todos cargan y abren el lobby antes de crear la sala: si no, los ultimos llegan con la partida terminada.
  const host = await player('anfitrion', `&modo=${mode}&jug=4&bots=1&nivel=0`);
  const guests = [];
  for (let n = 1; n < players; n++) guests.push(await player('invitado' + n));
  for (const g of guests) await click(g, 640, 387, 500);
  await click(host, 640, 387, 8000);
  await click(host, 640, 527);
  check(`${name}: se crea la sala`, await until(host, /Phase -> WaitingForPlayers/, 45));
  await sleep(4000);
  const JOINED = /Player \[Player:\d+\] joined \(server=True/;
  for (let n = 1; n < players; n++) {
    let joined = false;
    for (const y of [400, 430, 375]) {
      await click(guests[n - 1], 640, y, 300);
      if (await until(host, JOINED, 8, n + 1)) { joined = true; break; }
    }
    check(`${name}: entra el invitado ${n}`, joined);
  }
  const all = [host, ...guests];
  if (mode === 5) await Promise.all(all.map(skipIntro));
  await sleep(3000);
  await shot(host, 'sala');
  for (const y of [685, 670, 700]) {
    await click(host, 640, y, 500);
    if (await until(host, /Phase -> (Countdown|Playing)/, 8)) break;
  }
  for (const p of all) check(`${name}: arranca en ${p.name}`, await until(p, /Phase -> Playing/, 60));
  await Promise.all(all.map(playAround));
  await sleep(20000);
  for (const g of guests) await inSync(name, host, g);
  for (const p of all) {
    await shot(p, `${name}_${p.name}`);
    const lost = p.log.filter(x => /Game Network Runner' shut down|Connection failed/.test(x));
    check(`${name}: ${p.name} sigue conectado`, lost.length === 0, lost[0]);
  }
  const roster = (host.log.filter(x => x.includes('SNAP ')).at(-1) || '').split('roster=')[1] || '';
  check(`${name}: hay un soldado por persona`, roster.split(',').length >= Math.max(players, 2), roster);
  if (!guests.length) return;
  await shot(guests[0], 'invitado_en_partida');
  await close(guests[guests.length - 1]);
  guests.pop();
  check(`${name}: se va un invitado y el anfitrion lo detecta`, await until(host, /Player .* left/, 40));
  await sleep(5000);
  for (const g of guests) check(`${name}: ${g.name} sigue en la partida`, count(g, /Game Network Runner' shut down/) === 0);
  await close(host);
  if (!guests.length) return;
  check(`${name}: cae el anfitrion y el invitado vuelve`, await until(guests[0], /Phase -> (Lobby|MainMenu)/, 60));
}

// Al pasar de nivel en la campana no tiene que sumarse ni faltar ningun soldado.
async function campaignLevels() {
  const { host, guest, joined } = await room('&modo=5&nivel=0&jug=4&bots=1&auto=1&nocine=1&matchseconds=40', { start: false });
  check('campana: el invitado entra', joined);
  await Promise.all([host, guest].map(skipIntro));
  for (const y of [685, 670, 700]) {
    await click(host, 640, y, 500);
    if (await until(host, /Phase -> (Countdown|Playing)/, 8)) break;
  }
  const roster = p => ((p.log.filter(x => x.includes('SNAP ')).at(-1) || '').split('roster=')[1] || '').split(',').filter(Boolean);
  for (let level = 1; level <= 4; level++) {
    for (const p of [host, guest]) check(`campana nivel ${level}: arranca en ${p.name}`, await until(p, /Phase -> Playing/, 90, level));
    await sleep(8000);
    for (const p of [host, guest]) check(`campana nivel ${level}: 4 soldados en ${p.name}`, roster(p).length === 4, roster(p).join(','));
    await shot(guest, 'campana_nivel' + level);
    if (level === 4) break;
    check(`campana nivel ${level}: termina`, await until(host, /Announcing result/, 120, level));
    await sleep(6000);
    // En una maquina lenta un clic instantaneo puede caer entre dos cuadros: se mantiene apretado y se repite.
    const ready = p => count(host, p === host ? /Rematch ready from \[Player:None\]/ : /Rematch ready from \[Player:\d+\]/);
    for (const p of [host, guest])
      for (let attempt = 0; attempt < 4 && ready(p) < level; attempt++) { await p.page.mouse.click(640, 392, { delay: 300 }); await sleep(3000); }
    check(`campana nivel ${level}: los dos piden seguir`, ready(host) >= level && ready(guest) >= level);
  }
}

(async () => {
  await new Promise(r => server.listen(8123, r));
  if (process.argv[3] === 'niveles') { await scenario('campana_niveles', campaignLevels); return finish(); }
  if (process.argv[3] !== undefined) {
    const mode = Number(process.argv[3]);
    const players = Number(process.argv[4] || 3);
    await scenario(`${MODES[mode]}_x${players}`, () => match(mode, players));
    return finish();
  }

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

  await scenario('arranque_solo', async () => {
    const { host, guest, joined } = await room('', { start: false });
    check('sin pulsar nada: el invitado entra', joined);
    check('sin pulsar nada: la partida arranca en los dos', await until(host, /Phase -> Playing/, 45) && await until(guest, /Phase -> Playing/, 30));
    await sleep(8000);
    await inSync('arranque solo', host, guest);
  });

  await scenario('anfitrion_oculto', async () => {
    const { host, guest, joined } = await room('', { start: false, hideHost: true });
    check('anfitrion con la pestana oculta: el invitado entra', joined);
    check('anfitrion con la pestana oculta: la partida arranca', await until(guest, /Phase -> Playing/, 60));
    await hide(host, false);
    await sleep(8000);
    await inSync('tras volver a la pestana', host, guest);
  });

  // Nombres que rompian: etiquetas, emojis, '#', muy largos y repetidos.
  const names = { etiquetas: '<b><size=90>Ana', emoji_y_numeral: 'Juan\u{1F600}#1', largo: 'Maximiliano El Destructor Supremo De Todos Los Tiempos '.repeat(12), reservado: 'BOT 2' };
  for (const [label, value] of Object.entries(names)) {
    await scenario('nombre_' + label, async () => {
      const query = '&nombre=' + encodeURIComponent(value);
      const { host, guest, joined } = await room(query, { start: false, guestQuery: query });
      check(`nombre ${label}: el invitado entra con el mismo nombre`, joined);
      check(`nombre ${label}: arranca`, await until(guest, /Phase -> Playing/, 60));
      await sleep(8000);
      await inSync(`nombre ${label}`, host, guest);
      await shot(guest, 'nombre_' + label);
      console.log(label, (guest.log.filter(x => x.includes('SNAP ')).at(-1) || '').split('roster=')[1]);
    });
  }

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

  await scenario('campana_niveles', campaignLevels);

  // En la sala de espera suena el tema del menu (160 s) y al empezar la partida, el suyo (229 s).
  await scenario('musica_sala', async () => {
    const host = await player('anfitrion');
    await click(host, 640, 387, 8000);
    await click(host, 640, 527);
    check('musica: se crea la sala', await until(host, /Phase -> WaitingForPlayers/, 45));
    await sleep(3000);
    const playing = () => host.page.evaluate(() => window.__music.filter(m => !m.paused).map(m => Math.round(m.duration)).join(','));
    check('musica: en la sala de espera suena la del menu', (await playing()) === '160', await playing());
    for (const y of [685, 670, 700]) {
      await click(host, 640, y, 500);
      if (await until(host, /Phase -> (Countdown|Playing)/, 8)) break;
    }
    check('musica: arranca la partida', await until(host, /Phase -> Playing/, 60));
    await sleep(8000);
    check('musica: en la partida suena la de la partida', (await playing()) === '229', await playing());
  });
  finish();
})();

function finish() {
  server.close();
  const failed = results.filter(r => !r.ok).length;
  const summary = results.map(r => `${r.ok ? 'OK' : 'FALLA'} ${r.name} ${r.detail}`).join('\n');
  const net = fs.readdirSync(out).filter(f => f.endsWith('.log')).map(f => '== ' + f + '\n' + fs.readFileSync(`${out}/${f}`, 'utf8').split('\n')
    .filter(x => /\[REDES\]\[(NET|LOBBY|MATCH|BOOT)\]|WebSocket|PAGEERR|Exception/.test(x)).slice(-25).join('\n')).join('\n');
  const escape = s => s.replace(/%/g, '%25').replace(/\r/g, '').replace(/\n/g, '%0A');
  console.log(`::notice title=resultado::${escape(`fallas=${failed}\n${summary}`)}`);
  console.log(`::notice title=registros::${escape(net.slice(0, 60000))}`);
  process.exit(failed ? 1 : 0);
}
