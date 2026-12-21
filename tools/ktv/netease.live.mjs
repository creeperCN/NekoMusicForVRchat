// SPDX-License-Identifier: AGPL-3.0-only
// Explicit opt-in smoke test using the current CLI login and real metadata APIs.
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { once } from 'node:events';
import { bridge } from './netease.mjs';
import { ktv } from './edge.mjs';

const query = process.argv[2] || '拜新年';
const env = { NCM_SEARCH_URL: 'https://local.invalid/search', NCM_SEARCH_TOKEN: randomUUID() };
const server = bridge(env.NCM_SEARCH_TOKEN).listen(0, '127.0.0.1');
await once(server, 'listening');
const original = globalThis.fetch;
try {
  // Only replace the transport to the local CLI bridge. Both catalogs are live.
  const local = 'http://127.0.0.1:' + server.address().port + '/search';
  globalThis.fetch = (url, options) => original(url === env.NCM_SEARCH_URL ? local : url,
    { ...options, signal: AbortSignal.timeout(21000) });
  const result = await ktv(new Request('https://test.invalid/live/ktv/netease?q=' +
    encodeURIComponent(query)), {}, env);
  assert.equal(result.status, 200, 'Check CLI configuration, login and search permissions');
  const { results } = await result.json();
  const match = results.find(row => row.playable && row.id > 0 && row.id <= 80000);
  console.log('Search rows:', results.length);
  assert.ok(match, 'No unique playable match for this query');
  console.log('Matched:', match.title, match.artist, match.seconds, match.id);
  const redirect = await ktv(new Request('https://test.invalid/live/ktv/play/' + match.id + '.mp3'));
  assert.equal(redirect.status, 302);
  const audio = await fetch(redirect.headers.get('location'), { headers: { Range: 'bytes=0-63' } });
  try {
    assert.equal(audio.status, 206);
    assert.match(audio.headers.get('content-type') ?? '', /^audio\/mpeg/i);
    assert.match(audio.headers.get('content-range') ?? '', /^bytes 0-63\//);
    assert.equal((await audio.arrayBuffer()).byteLength, 64);
    console.log('Verified MP3 range response');
  } finally { if (!audio.bodyUsed) await audio.body?.cancel(); }
} finally {
  globalThis.fetch = original;
  server.close();
}
