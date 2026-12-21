// SPDX-License-Identifier: AGPL-3.0-only
// 本程序接入 Neko歌姬计划 API，API 技术来源：Neko歌姬计划
// https://github.com/creeperCN/NekoMusicForVRchat
// https://github.com/FantasyNetworkCN/NekoMusicDocs
export async function ktv(request) {
  const url = new URL(request.url);
  const api = 'https://music.nekocore.cn';
  const headers = { 'Cache-Control': 'private, no-store', 'Referrer-Policy': 'no-referrer' };
  const reply = (status, body) => new Response(JSON.stringify(body), {
    status, headers: { ...headers, 'Content-Type': 'application/json; charset=utf-8' }
  });
  const error = (status, reason) => reply(status, { error: reason });
  const clean = (s, n) => typeof s === 'string' ? s.replace(/[\x00-\x1f\x7f]/g, ' ').trim().slice(0, n) : '';
  if (request.method !== 'GET' && request.method !== 'HEAD') return error(405, 'method');
  const search = url.pathname === '/live/ktv/search';
  const play = /^\/live\/ktv\/play\/([1-9]\d{0,8})\.mp3$/.exec(url.pathname);
  if (!search && !play) return error(404, 'route');
  const q = url.searchParams.get('q')?.trim();
  if (search && (!q || q.length > 100 || /[\x00-\x1f]/.test(q))) return error(400, 'query');
  try {
    const res = await fetch(api + '/api/music/' + (search ? 'search' : 'file/' + play[1] + '?quality=hq'), {
      redirect: 'manual',
      ...(search ? { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ query: q }) } : {})
    });
    if (res.status === 429) return error(429, 'rate_limit');
    if (!res.ok) return error(res.status === 403 ? 403 : 502, 'upstream');
    const data = await res.json();
    if (search) {
      if (data.results === null) return reply(200, { results: [] });
      if (!data.success || !Array.isArray(data.results)) return error(502, 'search');
      const results = [], seen = new Set();
      for (const row of data.results) {
        const id = Number(row?.id), title = clean(row?.title, 64);
        if (!Number.isSafeInteger(id) || id <= 0 || !title || seen.has(id)) continue;
        seen.add(id);
        const seconds = Math.round(Number(row.duration));
        results.push({ id, title, artist: clean(row.artist, 48), seconds: seconds > 0 && seconds <= 86400 ? seconds : 0,
          playable: row.playable === true && seconds > 0 && seconds <= 86400 });
        if (results.length === 50) break;
      }
      return reply(200, { results });
    }
    if (!data.success || data.data?.playable === false) return error(403, 'unavailable');
    const path = data.data?.url;
    if (typeof path !== 'string' || !/^\/media\/music\/[a-zA-Z0-9_/-]+\.mp3$/.test(path) ||
        !(path.startsWith('/media/music/' + play[1] + '/') || path.startsWith('/media/music/' + play[1] + '_')))
      return error(422, 'unsupported_media');
    return new Response(null, { status: 302, headers: { ...headers, Location: api + path } });
  } catch { return error(502, 'upstream'); }
}

export default { fetch: ktv };
