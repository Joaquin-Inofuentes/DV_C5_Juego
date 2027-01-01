// Pantalla de carga: un ring dibujado en 2D. Puño (clic) y patada (tecla) mientras se espera.
(function () {
  var box = document.getElementById('box'), cv = box.querySelector('canvas'), g = cv.getContext('2d');
  var say = box.querySelector('p'), W = 480, H = 300, hp = 100, kos = 0, hits = 0, act = 0, kind = '', hurt = 0, fallen = 0, sparks = [], running = false, last = 0, since = 0, leave = 0;
  var pc = !document.body.classList.contains('touch');
  box.querySelector('small').textContent = pc ? 'CLIC: PUÑETAZO  ·  CUALQUIER TECLA: PATADA' : 'TOCA LOS BOTONES PARA PEGAR';
  function hit(what) {
    if (!running || act > 0.12 || fallen > 0) return;
    kind = what; act = 0.26;
    var power = what === 'kick' ? 13 : 7; hp -= power; hurt = 0.22; hits++;
    var at = what === 'kick' ? { x: 292, y: 205 } : { x: 288, y: 118 };
    for (var i = 0; i < 12; i++) sparks.push({ x: at.x, y: at.y, vx: Math.random() * 260 - 60, vy: Math.random() * 260 - 170, life: .45 });
    if (hp <= 0) { hp = 0; fallen = 1.3; kos++; }
    try { if (navigator.vibrate) navigator.vibrate(what === 'kick' ? 35 : 18); } catch (e) {}
  }
  function limb(x1, y1, x2, y2, w, color) { g.strokeStyle = '#141821'; g.lineWidth = w + 6; line(x1, y1, x2, y2); g.strokeStyle = color; g.lineWidth = w; line(x1, y1, x2, y2); }
  function line(a, b, c, d) { g.beginPath(); g.moveTo(a, b); g.lineTo(c, d); g.stroke(); }
  function ball(x, y, r, color) { g.fillStyle = color; g.strokeStyle = '#141821'; g.lineWidth = 3; g.beginPath(); g.arc(x, y, r, 0, 7); g.fill(); g.stroke(); }
  // dir: 1 mira a la derecha. p: cuanto va del golpe (0..1..0).
  function boxer(x, dir, color, trunks, punch, kick, lean, t, face) {
    var bob = Math.sin(t * 6 + x) * 3, hip = 190 + bob;
    g.save(); g.translate(x, 0); g.scale(dir, 1); g.translate(0, 250); g.rotate(-lean); g.translate(0, -250);
    limb(-8, hip, -30, 248, 17, '#e8b48c'); limb(-30, 248, -14, 250, 13, '#2b2f3a');
    var kx = 14 + kick * 96, ky = 248 - kick * 62;
    limb(8, hip, 14 + kick * 40, 224 - kick * 34, 17, '#e8b48c'); limb(14 + kick * 40, 224 - kick * 34, kx, ky, 15, '#e8b48c'); limb(kx, ky, kx + 15, ky, 14, '#2b2f3a');
    limb(0, hip - 8, 4, 128 + bob, 40, '#f2c39a'); limb(0, hip - 6, 1, hip - 26, 44, trunks);
    limb(-6, 136 + bob, -20, 164 + bob, 13, '#f2c39a'); limb(-20, 164 + bob, 12, 130 + bob, 12, '#f2c39a'); ball(14, 126 + bob, 16, color);
    var fx = 38 + punch * 72, fy = 126 + bob - punch * 8;
    limb(10, 136 + bob, 24 + punch * 40, 158 + bob - punch * 30, 14, '#f2c39a'); limb(24 + punch * 40, 158 + bob - punch * 30, fx, fy, 13, '#f2c39a'); ball(fx, fy, 19, color);
    ball(8, 98 + bob, 27, '#f2c39a'); g.fillStyle = color; g.fillRect(-20, 74 + bob, 55, 14); g.strokeStyle = '#141821'; g.strokeRect(-20, 74 + bob, 55, 14);
    g.fillStyle = '#141821'; g.strokeStyle = '#141821'; g.lineWidth = 3;
    if (face) { line(13, 92 + bob, 23, 102 + bob); line(23, 92 + bob, 13, 102 + bob); ball(20, 112 + bob, 4, '#7a1f1f'); }
    else { g.beginPath(); g.arc(19, 96 + bob, 3.5, 0, 7); g.fill(); line(14, 112 + bob, 27, 111 + bob); }
    g.restore();
  }
  function draw(now) {
    if (!running) return;
    var dt = Math.min(0.05, (now - last) / 1000 || 0.016), t = now / 1000; last = now;
    act = Math.max(0, act - dt); hurt = Math.max(0, hurt - dt);
    if (fallen > 0) { fallen -= dt; if (fallen <= 0) { fallen = 0; hp = 100; } }
    var p = act > 0 ? Math.sin((1 - act / 0.26) * Math.PI) : 0;
    g.clearRect(0, 0, W, H);
    g.fillStyle = '#28406b'; g.fillRect(20, 252, W - 40, 30); g.fillStyle = '#e8e2d0'; g.fillRect(20, 246, W - 40, 8);
    g.fillStyle = '#c0392b'; g.fillRect(18, 60, 10, 200); g.fillStyle = '#2d7dd2'; g.fillRect(W - 28, 60, 10, 200);
    ['#e74c3c', '#f1f1f1', '#3498db'].forEach(function (c, i) { g.strokeStyle = c; g.lineWidth = 4; line(28, 100 + i * 48, W - 28, 100 + i * 48); });
    boxer(190, 1, '#e6352b', '#e6352b', kind === 'punch' ? p : 0, kind === 'kick' ? p : 0, 0, t, false);
    var down = fallen > 0 ? Math.min(1, (1.3 - fallen) * 4) : 0;
    boxer(330 + hurt * 70, -1, '#2d7dd2', '#2d7dd2', fallen > 0 || hurt > 0 ? 0 : Math.max(0, Math.sin(t * 2.4)) * 0.25, 0, hurt * 0.9 + down * 1.35, t, hurt > 0 || fallen > 0);
    for (var i = sparks.length - 1; i >= 0; i--) {
      var s = sparks[i]; s.life -= dt; if (s.life <= 0) { sparks.splice(i, 1); continue; }
      s.x += s.vx * dt; s.y += s.vy * dt; s.vy += 500 * dt; ball(s.x, s.y, 2 + s.life * 8, '#ffd23b');
    }
    g.fillStyle = '#0008'; g.fillRect(140, 22, 200, 16); g.fillStyle = hp > 35 ? '#4be06a' : '#ff5a3c'; g.fillRect(142, 24, 196 * hp / 100, 12);
    g.fillStyle = '#fff'; g.font = 'bold 16px sans-serif'; g.textAlign = 'center'; g.fillText('GOLPES ' + hits + '   ·   K.O. ' + kos, 240, 56);
    if (fallen > 0) { g.font = 'bold 46px sans-serif'; g.fillStyle = '#ffd23b'; g.strokeStyle = '#141821'; g.lineWidth = 6; g.strokeText('¡K.O.!', 240, 130); g.fillText('¡K.O.!', 240, 130); }
    requestAnimationFrame(draw);
  }
  box.addEventListener('pointerdown', function (e) { e.preventDefault(); var b = e.target.closest && e.target.closest('button'); hit(b ? b.getAttribute('data-hit') : 'punch'); });
  addEventListener('keydown', function (e) { if (running && e.key !== 'Escape' && !e.repeat) hit('kick'); }, true);
  window.boxing = function (on, message) {
    if (message !== undefined) say.textContent = message;
    // Una carga relampago deja igual un momento para pegar.
    clearTimeout(leave);
    if (!on && running && performance.now() - since < 1200) { leave = setTimeout(function () { window.boxing(false); }, 1200 - (performance.now() - since)); return; }
    if (on === running) return;
    if (on) since = performance.now();
    running = on; box.classList.toggle('on', on); document.body.classList.toggle('loading', on);
    if (on) { last = performance.now(); requestAnimationFrame(draw); }
  };
})();
