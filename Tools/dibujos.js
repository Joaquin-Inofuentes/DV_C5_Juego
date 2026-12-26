// Expresion para la tablet: cuenta llamadas de dibujo y triangulos por frame durante 3 s.
new Promise(res => { const P = WebGLRenderingContext.prototype, e = P.drawElements, a = P.drawArrays; let n = 0, t = 0, f = 0, on = true
  P.drawElements = function (m, c) { n++; t += c / 3; return e.apply(this, arguments) }
  P.drawArrays = function (m, s, c) { n++; t += c / 3; return a.apply(this, arguments) }
  ;(function cuenta() { f++; if (on) requestAnimationFrame(cuenta) })()
  setTimeout(() => { on = false; P.drawElements = e; P.drawArrays = a; res({ frames: f, dibujosPorFrame: Math.round(n / f), trisPorFrame: Math.round(t / f) }) }, 3000) })
