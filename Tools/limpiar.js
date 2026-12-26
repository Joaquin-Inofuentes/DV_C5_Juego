// Cierra en la tablet las pestañas de las pruebas (192.168.0.207) y deja una.
;(async () => {
  const l = (await (await fetch('http://127.0.0.1:9333/json/list')).json()).filter(x => x.type === 'page' && /192\.168\.0\.207/.test(x.url))
  for (const t of l.slice(1)) await fetch('http://127.0.0.1:9333/json/close/' + t.id)
  console.log('cerradas', Math.max(0, l.length - 1))
})()
