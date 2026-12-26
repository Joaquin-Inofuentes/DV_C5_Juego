// Servidor LAN del build WebGL: node Tools/serve.js [carpeta] [puerto]
const http = require('http'), fs = require('fs'), path = require('path'), zlib = require('zlib'), os = require('os')
const root = path.resolve(process.argv[2] || 'Builds/WebGL'), port = +(process.argv[3] || 8080)
const types = { '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.wasm': 'application/wasm', '.json': 'application/json', '.data': 'application/octet-stream', '.css': 'text/css', '.png': 'image/png', '.ico': 'image/x-icon' }
const cache = new Map()
http.createServer((req, res) => {
  const rel = decodeURIComponent(req.url.split('?')[0])
  const file = path.join(root, rel.endsWith('/') ? rel + 'index.html' : rel)
  if (!file.startsWith(root + path.sep)) { res.writeHead(403); return res.end() }
  fs.stat(file, (err, st) => {
    if (err || !st.isFile()) { res.writeHead(404); return res.end() }
    const etag = `"${st.size}-${st.mtimeMs}"`
    const head = { 'Content-Type': types[path.extname(file)] || 'application/octet-stream', ETag: etag, 'Cache-Control': 'no-cache', Vary: 'Accept-Encoding' }
    if (req.headers['if-none-match'] === etag) { res.writeHead(304, head); return res.end() }
    let c = cache.get(file)
    if (!c || c.etag !== etag) { const raw = fs.readFileSync(file); c = { etag, raw, gz: zlib.gzipSync(raw, { level: 6 }) }; cache.set(file, c) }
    const gz = /\bgzip\b/.test(req.headers['accept-encoding'] || '')
    const body = gz ? c.gz : c.raw
    if (gz) head['Content-Encoding'] = 'gzip'
    head['Content-Length'] = body.length
    res.writeHead(200, head); res.end(body)
  })
}).listen(port, '0.0.0.0', () => {
  const ips = Object.values(os.networkInterfaces()).flat().filter(i => i.family === 'IPv4' && i.address.startsWith('192.168.')).map(i => i.address)
  console.log(`sirviendo ${root}\n  PC: http://127.0.0.1:${port}/\n  LAN: ${ips.map(a => `http://${a}:${port}/`).join('  ')}`)
})
