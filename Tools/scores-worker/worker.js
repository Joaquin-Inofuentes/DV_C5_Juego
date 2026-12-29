// Ranking publico de Arena Duel. Guarda solo lo que se ve en la tabla: color, modo, bajas, racha, victoria y fecha.
const CORS = { 'Access-Control-Allow-Origin': '*', 'Access-Control-Allow-Methods': 'GET,POST,OPTIONS', 'Access-Control-Allow-Headers': 'Content-Type' };
const json = (data, status = 200) => new Response(JSON.stringify(data), { status, headers: { ...CORS, 'Content-Type': 'application/json' } });
const int = (v, max) => Number.isInteger(v) && v >= 0 && v <= max;

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (request.method === 'OPTIONS') return new Response(null, { headers: CORS });

    if (request.method === 'GET' && url.pathname === '/top') {
      const mode = Number(url.searchParams.get('mode') ?? -1);
      const where = int(mode, 8) ? 'WHERE mode = ?1' : 'WHERE ?1 = ?1';
      const { results } = await env.DB.prepare(
        `SELECT name, mode, kills, streak, won, seconds, at FROM scores ${where} ORDER BY kills DESC, streak DESC, at DESC LIMIT 20`
      ).bind(mode).all();
      return json({ top: results });
    }

    if (request.method === 'POST' && url.pathname === '/score') {
      const body = await request.text();
      if (body.length > 300) return json({ error: 'too big' }, 413);
      let s;
      try { s = JSON.parse(body); } catch { return json({ error: 'bad json' }, 400); }
      const name = typeof s.name === 'string' ? s.name.replace(/[^A-Za-z0-9 _-]/g, '').trim().slice(0, 16) : '';
      if (!name || !int(s.mode, 8) || !int(s.kills, 2000) || !int(s.streak, 2000) || !int(s.won, 1) || !int(s.seconds, 7200) || s.streak > s.kills)
        return json({ error: 'bad score' }, 400);
      await env.DB.prepare('INSERT INTO scores (name, mode, kills, streak, won, seconds, at) VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7)')
        .bind(name, s.mode, s.kills, s.streak, s.won, s.seconds, Math.floor(Date.now() / 1000)).run();
      // La tabla no crece sin fin: se conservan las 5000 mejores.
      await env.DB.prepare('DELETE FROM scores WHERE id IN (SELECT id FROM scores ORDER BY kills DESC, streak DESC, at DESC LIMIT -1 OFFSET 5000)').run();
      return json({ ok: true });
    }

    return json({ error: 'not found' }, 404);
  }
};
