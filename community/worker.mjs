const awards = new Set([
  'first', 'fire', 'loyal', 'dedicated', 'time', 'diamond', 'master', 'endless',
  'veteran', 'legend', 'night', 'early', 'explorer', 'anniversary', 'comeback', 'power'
]);
const installationId = /^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$/;
const desktopOrigin = 'http://tauri.localhost';

async function smallJson(request) {
  const reader = request.body?.pipeThrough(new TextDecoderStream()).getReader();
  if (!reader) throw new Error('Empty request');
  let body = '';
  for (;;) {
    const {value, done} = await reader.read();
    if (done) return JSON.parse(body);
    body += value;
    if (body.length > 512) {
      await reader.cancel();
      throw new Error('Request too large');
    }
  }
}

export default {
  async fetch(request, {DB}) {
    if (new URL(request.url).pathname !== '/v1/achievements') return new Response(null, {status: 404});
    const headers = {
      'Access-Control-Allow-Origin': desktopOrigin,
      'Access-Control-Allow-Methods': 'GET, PUT, DELETE, OPTIONS',
      'Access-Control-Allow-Headers': 'Content-Type',
      'Cache-Control': 'no-store'
    };
    const empty = status => new Response(null, {status, headers});
    if (request.method === 'OPTIONS') return empty(204);
    if (request.method === 'GET') {
      const [total, unlocked] = await DB.batch([
        DB.prepare('SELECT COUNT(*) AS participants FROM installations'),
        DB.prepare('SELECT value AS award, COUNT(*) AS earned FROM installations, json_each(awards) GROUP BY value')
      ]);
      return Response.json({
        participants: total.results[0].participants,
        earned: Object.fromEntries(unlocked.results.map(row => [row.award, row.earned]))
      }, {headers});
    }
    if (request.method !== 'PUT' && request.method !== 'DELETE') return empty(405);
    if (request.headers.has('Origin') && request.headers.get('Origin') !== desktopOrigin) return empty(403);
    let data;
    try { data = await smallJson(request); } catch { return empty(400); }
    if (typeof data?.id !== 'string' || !installationId.test(data.id)) return empty(400);
    if (request.method === 'DELETE') {
      await DB.prepare('DELETE FROM installations WHERE id = ?').bind(data.id).run();
    } else {
      if (!Array.isArray(data.awards) || data.awards.length > awards.size || !data.awards.every(id => awards.has(id))) return empty(400);
      const encoded = JSON.stringify([...new Set(data.awards)].sort());
      await DB.prepare(
        'INSERT INTO installations (id, awards) VALUES (?, ?) ON CONFLICT(id) DO UPDATE SET awards = excluded.awards WHERE awards <> excluded.awards'
      ).bind(data.id, encoded).run();
    }
    return empty(204);
  }
};
