import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';
import { ktv } from './edge.mjs';
const combined = new URL('../live-relay/esa/index.js', import.meta.url);
const server = existsSync(combined) ? (await import(combined)).default.fetch : ktv;
if (existsSync(combined)) {
  const expected = readFileSync(new URL('./edge.mjs', import.meta.url), 'utf8').split('export default')[0].replace('export async function','async function');
  assert.ok(readFileSync(combined,'utf8').replaceAll('\r','').includes(expected.replaceAll('\r','')));
}
const call = path => server(new Request('https://example.org/live/ktv/' + path));
const original = globalThis.fetch;
try {
  let last, body;
  globalThis.fetch = async (url, options) => {
    last = {url, options};
    return Response.json(body);
  };
  assert.equal((await call('search?q=')).status, 400);
  assert.equal((await call('play/0.mp3')).status, 404);
  assert.equal(last, undefined);
  const song = { id:59637, title:'试播', artist:'甲', playable:true, duration:201 };
  body = {success:true, results:[song,song,{...song,id:2,playable:false}]};
  const result = await (await call('search?q=' + encodeURIComponent('下雨 & 她'))).json();
  assert.equal(last.options.method,'POST');
  assert.deepEqual(JSON.parse(last.options.body), { query:'下雨 & 她' });
  assert.equal(result.results.length,2);
  assert.equal(result.results[1].playable,false);
  body = {success:false, results:null};
  assert.deepEqual(await (await call('search?q=none')).json(),{results:[]});
  for (const url of ['https://other.example/59637.mp3','/media/music/2/hq.mp3','/media/music/59637/../x.mp3','/media/music/59637/file.exe']) {
    body = {success:true, data:{url}};
    assert.equal((await call('play/59637.mp3')).status,422);
  }
  body = {success:true,data:{url:'/media/music/59637/59637.mp3'}};
  const audio = await call('play/59637.mp3');
  assert.equal(audio.status,302);
  assert.equal(audio.headers.get('location'),'https://music.nekocore.cn/media/music/59637/59637.mp3');
  assert.equal(last.url,'https://music.nekocore.cn/api/music/file/59637?quality=hq');
  assert.equal(audio.body,null);
  globalThis.fetch = async () => new Response(null,{status:429});
  assert.equal((await call('search?q=test')).status,429);
  console.log('Search, filtering, MP3 redirect, invalid responses and throttling passed');
} finally { globalThis.fetch = original; }
