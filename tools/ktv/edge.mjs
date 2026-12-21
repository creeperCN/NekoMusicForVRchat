// SPDX-License-Identifier: AGPL-3.0-only
// 本程序接入 Neko歌姬计划 API，API 技术来源：Neko歌姬计划
// https://github.com/creeperCN/NekoMusicForVRchat
// https://github.com/FantasyNetworkCN/NekoMusicDocs
export async function ktv(request, context, env = {}) {
  const url = new URL(request.url);
  const api = 'https://music.nekocore.cn';
  const headers = { 'Cache-Control': 'private, no-store', 'Referrer-Policy': 'no-referrer' };
  const reply = (status, body) => new Response(JSON.stringify(body), {
    status, headers: { ...headers, 'Content-Type': 'application/json; charset=utf-8' }
  });
  const error = (status, reason) => reply(status, { error: reason });
  const clean = (s, n) => typeof s === 'string' ? s.replace(/[\x00-\x1f\x7f]/g, ' ').trim().slice(0, n) : '';
  if (request.method !== 'GET' && request.method !== 'HEAD') return error(405, 'method');
  const cloud = url.pathname === '/live/ktv/netease';
  const search = cloud || url.pathname === '/live/ktv/search';
  const play = /^\/live\/ktv\/play\/([1-9]\d{0,8})\.mp3$/.exec(url.pathname);
  if (!search && !play) return error(404, 'route');
  const q = url.searchParams.get('q')?.trim();
  if (search && (!q || q.length > 100 || /[\x00-\x1f]/.test(q))) return error(400, 'query');
  try {
    let catalog;
    if (cloud) {
      if (!env.NCM_SEARCH_URL || !env.NCM_SEARCH_TOKEN) return error(503, 'not_configured');
      const endpoint = new URL(env.NCM_SEARCH_URL);
      if (endpoint.protocol !== 'https:' || endpoint.username || endpoint.password) return error(503, 'configuration');
      const upstream = await fetch(endpoint.href, {
        method: 'POST', redirect: 'error',
        headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + env.NCM_SEARCH_TOKEN },
        body: JSON.stringify({ query: q })
      });
      if (!upstream.ok) return error(upstream.status === 429 ? 429 : 503, 'cloud_search');
      catalog = (await upstream.json()).songs;
      if (!Array.isArray(catalog)) return error(502, 'cloud_response');
      if (!catalog.length) return reply(200, { results: [] });
    }
    const res = await fetch(api + '/api/music/' + (search ? 'search' : 'file/' + play[1] + '?quality=hq'), {
      redirect: 'manual',
      ...(search ? { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ query: q }) } : {})
    });
    if (res.status === 429) return error(429, 'rate_limit');
    if (!res.ok) return error(res.status === 403 ? 403 : 502, 'upstream');
    const data = await res.json();
    if (search) {
      if (cloud && data.results === null) { data.results = []; data.success = true; }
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
      if (!cloud) return reply(200, { results });
      // Only Neko IDs can index the world's immutable audio, art and lyrics tables.
      const key = s => s.normalize('NFKC').toLowerCase().replace(/\s+/g, '');
      const rows = [];
      for (const item of catalog.slice(0, 50)) {
        const title = clean(item?.title, 64), artist = clean(item?.artist, 48);
        const seconds = Math.round(Number(item?.seconds));
        if (!title || !artist || title !== item.title || artist !== item.artist ||
            !(seconds > 0 && seconds <= 86400)) continue;
        const candidates = results.filter(r => key(r.title) === key(title) && key(r.artist) === key(artist)
          && r.seconds > 0 && Math.abs(r.seconds - seconds) <= 2);
        rows.push(candidates.length === 1 ? candidates[0] : { id: 0, title, artist, seconds, playable: false });
      }
      return reply(200, { results: rows });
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
