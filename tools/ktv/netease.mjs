// SPDX-License-Identifier: AGPL-3.0-only
// Search-only adapter for the official @music163/ncm-cli. Run behind an HTTPS proxy.
import { createServer } from 'node:http';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { pathToFileURL } from 'node:url';

const run = promisify(execFile);
export function songsFromCli(stdout) {
  const response = JSON.parse(stdout.trim());
  if (response.code != null && response.code !== 200) throw new Error('Search failed');
  const data = response.data ?? response.result ?? response;
  const list = data.records ?? data.songs ?? data.songList ?? data.list ?? data;
  if (!Array.isArray(list)) throw new Error('Unknown search response');
  const songs = [];
  for (const row of list.slice(0, 50)) {
    if (row?.privateCloudSong === true || row?.visible === false) continue;
    const title = row?.name ?? row?.songName ?? row?.title;
    const artists = row?.fullArtists?.length ? row.fullArtists : row?.artists ?? row?.ar ?? row?.artistName ?? row?.artist;
    const artist = Array.isArray(artists)
      ? artists.map(a => typeof a === 'string' ? a : a?.name).filter(Boolean).join('/') : artists;
    const seconds = Math.round(Number(row?.seconds ?? (row?.durationMs ?? row?.dt ?? row?.duration) / 1000));
    if (typeof title !== 'string' || !title.trim() || typeof artist !== 'string' || !artist.trim() ||
        !(seconds > 0 && seconds <= 86400)) continue;
    songs.push({title:title.trim(), artist:artist.trim(), seconds});
  }
  if (list.length && !songs.length) throw new Error('Missing song fields');
  return songs;
}

async function search(query) {
  const args = ['search','song','--keyword',query,'--limit','50','--output','json'];
  // Windows npm shims require a shell. Use the actual Node entry point there.
  const entry = process.env.NCM_CLI_JS;
  const {stdout} = await run(entry ? process.execPath : 'ncm-cli', entry ? [entry,...args] : args,
    { shell:false, windowsHide:true, timeout:18000, maxBuffer:1024*1024 });
  return songsFromCli(stdout);
}

export function bridge(token, lookup = search) {
  if (!token || token.length < 32) throw new Error('Configure NCM_SEARCH_TOKEN');
  let busy = false, next = 0;
  return createServer(async (req,res) => {
    const send = (code, body = {}) => {
      res.writeHead(code, {'Content-Type':'application/json','Cache-Control':'no-store'});
      res.end(JSON.stringify(body));
    };
    if (req.method !== 'POST' || req.url !== '/search') return send(404);
    if (req.headers.authorization !== 'Bearer ' + token) return send(403);
    let raw = '';
    try {
      req.setEncoding('utf8');
      for await (const chunk of req) {
        raw += chunk;
        if (raw.length > 1024) return send(413);
      }
      const q = JSON.parse(raw).query?.trim();
      if (!q || q.length > 100 || /^-|[\x00-\x1f\x7f]/.test(q)) return send(400);
      if (busy || Date.now() < next) return send(429);
      busy = true;
      next = Date.now() + 1000;
      try { send(200, { songs:await lookup(q) }); }
      catch { send(503); }
      finally { busy = false; }
    } catch { send(400); }
  });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href)
  bridge(process.env.NCM_SEARCH_TOKEN).listen(8789,'127.0.0.1');
