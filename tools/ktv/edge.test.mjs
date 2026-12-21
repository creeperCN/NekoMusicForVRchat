import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';
import { bridge, songsFromCli } from './netease.mjs';
import { ktv } from './edge.mjs';
import staging from './esa/index.mjs';

const probe = path => staging.fetch(new Request('https://example.org/' + path));
assert.equal((await (await probe('health')).json()).configured, false);
assert.equal((await probe('live/ktv/netease?q=test')).status, 503);
assert.equal((await probe('live/ktv/netease')).status, 400);
for (const path of ['live/ktv/search?q=test','live/ktv/play/1.mp3','live/123.m3u8']) {
  assert.equal((await probe(path)).status, 404);
}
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

const token = 'x'.repeat(32);
const env = { NCM_SEARCH_URL:'https://search.example/search', NCM_SEARCH_TOKEN:token };
const cloud = config => server(new Request('https://example.org/live/ktv/netease?q=rain'), {}, config);
const input = {name:'Rain', artists:[{name:'A'}], dt:201000, originalId:9999999999};
const record = {name:'测试',duration:201321,artists:[],fullArtists:[{name:'甲'},{name:'乙'}]};
assert.deepEqual(songsFromCli(JSON.stringify({code:200,data:{recordCount:3,records:[
  record,{...record, privateCloudSong:true},{...record, visible:false}
]}})), [{title:'测试',artist:'甲/乙',seconds:201}]);
assert.deepEqual(songsFromCli('{"code":200,"data":{"recordCount":0,"records":[]}}'),[]);
assert.throws(() => songsFromCli('{"code":401,"data":{"records":[]}}'));
assert.throws(() => songsFromCli('not logged in'));
assert.throws(() => songsFromCli('{"data":{"songs":[{}]}}'));
const service = bridge(token, async q => {
  assert.equal(q,'rain');
  return songsFromCli(JSON.stringify({data:{songs:[input,{...input,dt:210000},
    {...input,artists:[{name:'B'}]}, {...input,name:'Live'}, {...input,name:'Twin'}]}}));
});
await new Promise(resolve => service.listen(0,'127.0.0.1',resolve));
const local = 'http://127.0.0.1:' + service.address().port + '/search';
try {
  assert.equal((await cloud()).status,503);
  assert.equal((await cloud({...env,NCM_SEARCH_URL:'http://example.org/'})).status,503);
  assert.equal((await original(local,{method:'POST'})).status,403);
  globalThis.fetch = async (url,options) => {
    if (url === env.NCM_SEARCH_URL) return original(local,options);
    assert.equal(url,'https://music.nekocore.cn/api/music/search');
    assert.equal(options.headers.Authorization,undefined);
    assert.deepEqual(JSON.parse(options.body),{query:'rain'});
    const row = {id:42,title:'rain',artist:'A',duration:200,playable:true};
    return Response.json({success:true,results:[row,{...row,id:5,title:'Live',playable:false},
      {...row,id:6,title:'Twin'},{...row,id:7,title:'Twin'}]});
  };
  const response = await cloud(env);
  assert.equal(response.status,200);
  const {results} = await response.json();
  assert.deepEqual(results.map(r=>[r.id,r.playable]),[[42,true],[0,false],[0,false],[5,false],[0,false]]);
  assert.equal(results[0].seconds,200);
  assert.equal(JSON.stringify(results).includes('originalId'),false);
  assert.equal((await cloud(env)).status,429);
  console.log('Cloud adapter, auth, timing, ambiguity, unavailable tracks and source isolation passed');
} finally { globalThis.fetch=original; service.close(); }
