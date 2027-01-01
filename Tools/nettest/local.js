// La prueba en linea que antes hacia GitHub Actions, en esta maquina (no gasta cupo ni ancho de banda de LFS).
//   node Tools/nettest/local.js            las 14 pruebas, de a una (mas de 1 hora)
//   node Tools/nettest/local.js qr           entrar con el link del QR y cambiar de modo en plena partida
//   node Tools/nettest/local.js base       solo salida, revancha, nombres y musica
//   node Tools/nettest/local.js 3          un modo (0..8) con tres jugadores
//   node Tools/nettest/local.js 1 5        un modo con esa cantidad de jugadores
// GPU=1 delante del comando dibuja con la placa de video (mas rapido; sin eso la campana puede caerse por tiempo).
// Capturas, registros y resumen quedan en nettest-out/.
const { spawnSync } = require('child_process'), fs = require('fs'), os = require('os'), path = require('path');
const raiz = path.resolve(__dirname, '..', '..'), zip = path.join(raiz, 'Entrega', 'ArenaDuel_web.zip');
const salir = m => { console.error(m); process.exit(1); };
const correr = (orden, args, opc) => spawnSync(orden, args, { stdio: 'inherit', cwd: raiz, ...opc }).status;

if (!fs.existsSync(zip) || fs.statSync(zip).size < 1000000) salir('Falta el build web. Bajalo con: git lfs pull --include=Entrega/ArenaDuel_web.zip');

// Playwright se instala una sola vez, al lado de la prueba.
try { require.resolve('playwright'); } catch {
  if (correr('npm install --no-save --no-package-lock playwright@1 && npx playwright install chromium', [], { shell: true, cwd: __dirname }) !== 0)
    salir('No se pudo instalar Playwright.');
}

const web = fs.mkdtempSync(path.join(os.tmpdir(), 'arena-web-'));
const descomprimido = process.platform === 'win32'
  ? correr(path.join(process.env.SystemRoot || 'C:\\Windows', 'System32', 'tar.exe'), ['-xf', zip, '-C', web])
  : correr('unzip', ['-q', zip, '-d', web]);
if (descomprimido !== 0) salir('No se pudo descomprimir ' + zip);

const pedido = process.argv.slice(2);
const pruebas = pedido[0] === 'base' ? [[]]
  : pedido.length ? [pedido]
  : [[], ...[0, 1, 2, 3, 4, 5, 6, 7, 8].map(m => [m]), [1, 1], [4, 1], [1, 5], [4, 5]];

const resumen = [];
fs.mkdirSync(path.join(raiz, 'nettest-out'), { recursive: true });
for (const args of pruebas) {
  const nombre = args.length ? `modo ${args[0]}${args[1] ? ' x' + args[1] : ''}` : 'base';
  console.log('\n=== ' + nombre);
  const inicio = Date.now();
  const estado = correr(process.execPath, [path.join(__dirname, 'online.js'), web, ...args.map(String)]);
  resumen.push(`${estado === 0 ? 'OK   ' : 'FALLA'} ${nombre} (${Math.round((Date.now() - inicio) / 1000)} s)`);
  fs.writeFileSync(path.join(raiz, 'nettest-out', 'resumen.txt'), resumen.join('\n') + '\n');
}
fs.rmSync(web, { recursive: true, force: true });
console.log('\n' + resumen.join('\n'));
process.exit(resumen.some(l => l.startsWith('FALLA')) ? 1 : 0);
