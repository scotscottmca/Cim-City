// Bakes the map's art from Kenney's CC0 kits: node tools/art/bake.mjs [--only=city,sub,ind,veh,ppl,site]
//
// Node 22 or later, nothing to install; Edge (or EDGE=<path to a Chromium>) renders. The kits are downloaded once from
// OpenGameArt (kenney.nl refuses scripted downloads) into tools/art/kits, which git ignores. bake.html renders every model
// at the map's own projection and light, day and night, and packs the sprites into sheets. They are written to web/brand/art:
// <sheet>.png and art.json, { sheet: { sprite: [x, y, w, h, anchor x, anchor y, height in map units] } }. Commit those.
import { spawn, execFileSync } from 'node:child_process';
import { createServer } from 'node:http';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url)), KITS = join(HERE, 'kits'), OUT = join(HERE, '..', '..', 'web', 'brand', 'art');
const PACKS = ['kenney_city-kit-commercial_2.1', 'kenney_city-kit-suburban_2.0', 'kenney_city-kit-industrial_2.0', 'kenney_city-kit-roads_2.2', 'kenney_car-kit_3.1', 'kenney_mini-characters_2.0'];
const ONLY = (process.argv.find(a => a.startsWith('--only=')) || '').slice(7);
const nap = ms => new Promise(r => setTimeout(r, ms));

mkdirSync(KITS, { recursive: true });
for (const p of PACKS) {
  if (existsSync(join(KITS, p))) continue;
  const zip = join(KITS, p + '.zip'), res = await fetch(`https://opengameart.org/sites/default/files/${p}.zip`);
  if (!res.ok) throw new Error(`${p}: HTTP ${res.status}`);
  writeFileSync(zip, Buffer.from(await res.arrayBuffer()));
  mkdirSync(join(KITS, p));
  execFileSync('tar', ['-xf', zip, '-C', join(KITS, p)]);   // bsdtar (Windows 10+, macOS) reads zip
  if (!/CC0/.test(readFileSync(join(KITS, p, 'License.txt'), 'utf8'))) throw new Error(`${p}: not CC0`);
  console.log('kit', p);
}

const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.png': 'image/png', '.glb': 'model/gltf-binary' };
const server = createServer((q, r) => {
  const f = normalize(join(HERE, decodeURIComponent(q.url.split('?')[0])));
  if (!f.startsWith(HERE) || !existsSync(f)) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': TYPES[extname(f)] || 'application/octet-stream' }); r.end(readFileSync(f));
}).listen(0);
const port = server.address().port;

const EDGE = process.env.EDGE || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', DBG = 9340;
const edge = spawn(EDGE, [`--remote-debugging-port=${DBG}`, `--user-data-dir=${mkdtempSync(join(tmpdir(), 'cimcity-art-'))}`, '--no-first-run', '--no-default-browser-check',
  '--disable-features=CalculateNativeWinOcclusion', '--disable-backgrounding-occluded-windows', '--disable-renderer-backgrounding', '--window-size=1400,1200', 'about:blank'], { stdio: 'ignore' });
let tgt;
for (let k = 0; k < 50 && !tgt; k++) { await nap(200); try { tgt = (await (await fetch(`http://127.0.0.1:${DBG}/json`)).json()).find(t => t.type === 'page'); } catch { } }
const ws = new WebSocket(tgt.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
let id = 0; const wait = new Map();
ws.onmessage = m => { const d = JSON.parse(m.data); if (d.id && wait.has(d.id)) { wait.get(d.id)(d); wait.delete(d.id); } };
const cdp = (method, params = {}) => new Promise((res, rej) => { const i = ++id; wait.set(i, d => d.error ? rej(new Error(d.error.message)) : res(d.result)); ws.send(JSON.stringify({ id: i, method, params })); });
const js = async e => { const r = await cdp('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text); return r.result.value; };

await cdp('Page.navigate', { url: `http://127.0.0.1:${port}/bake.html${ONLY ? '?only=' + ONLY : ''}` });
const t0 = Date.now();
while (await js('document.title').catch(() => '') !== 'baked') { if (Date.now() - t0 > 20 * 60e3) throw new Error('bake timed out'); await nap(1000); }
mkdirSync(OUT, { recursive: true });
const manifest = existsSync(join(OUT, 'art.json')) ? JSON.parse(readFileSync(join(OUT, 'art.json'), 'utf8')) : {};
for (const sheet of await js('Object.keys(window.BAKE)')) {
  const { png, sprites } = await js(`window.BAKE[${JSON.stringify(sheet)}]`);
  const buf = Buffer.from(png.split(',')[1], 'base64'); writeFileSync(join(OUT, sheet + '.png'), buf);
  manifest[sheet] = sprites; console.log(sheet, Object.keys(sprites).length, 'sprites', Math.round(buf.length / 1024), 'KB');
}
writeFileSync(join(OUT, 'art.json'), JSON.stringify(manifest));
console.log('baked in', Math.round((Date.now() - t0) / 1000), 's');
edge.kill(); server.close(); process.exit(0);
