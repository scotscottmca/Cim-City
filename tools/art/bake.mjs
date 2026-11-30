// Bakes the map's art from Kenney's CC0 kits: node tools/art/bake.mjs [--only=city,sub,ind,veh,ppl,nat,rail,port,site]
//
// Node 22 or later, nothing to install; Edge (or EDGE=<path to a Chromium>) renders. The kits come from the owner's own zips
// from kenney.nl, never a download: KENNEY_PACK=<path to Kenney Game Assets All-in-1 3.8.0.zip>, and KENNEY_MINI=<path to
// kenney_mini-characters.zip> (2.0, newer than the pack's). Set them the first time, and whenever a kit is added. Each kit's
// models and licence are unpacked once into tools/art/kits, which git ignores.
// bake.html renders every model at the map's own projection and light, day and night, and packs the sprites into sheets. They
// are written to web/brand/art: <sheet>.png and art.json, { sheet: { sprite: [x, y, w, h, anchor x, anchor y, height in map
// units] } }. Commit those: the site and the app ship the sheets, so neither a build nor the exe ever needs the zip.
import { spawn, execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { createServer } from 'node:http';
import { createReadStream, existsSync, mkdirSync, mkdtempSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url)), KITS = join(HERE, 'kits'), OUT = join(HERE, '..', '..', 'web', 'brand', 'art');
// The owner's zips: the variable that holds each one's path, and its SHA-256. Another file, or another version, stops the
// bake before it is unpacked.
const ZIPS = {
  pack: ['KENNEY_PACK', 'Kenney Game Assets All-in-1 3.8.0.zip', 'aec764a38d445362d0423226fcfe3e2373954e69a709891077e14f35be3f9997'],
  // Mini Characters 2.0 by itself: the pack has 1.0, without character-worker. Drop this once the pack carries 2.0.
  mini: ['KENNEY_MINI', 'kenney_mini-characters.zip (2.0)', 'add348e98ab9e23d9973c4740ef2c5cceb229c742106aca2d56b30a8f1241bb7'],
};
// The kits the map draws from. Folder in tools/art/kits (bake.html's name for the kit): [zip, the kit's folder in it, the
// folder of .glb models under its Models]. A kit to add goes here, then in bake.html.
const PACKS = {
  com: ['pack', '3D assets/City Kit - Commercial/', 'GLB format'], sub: ['pack', '3D assets/City Kit - Suburban/', 'GLB format'],
  ind: ['pack', '3D assets/City Kit - Industrial/', 'GLB format'], road: ['pack', '3D assets/City Kit - Roads/', 'GLB format'],
  car: ['pack', '3D assets/Car Kit/', 'GLB format'], ppl: ['mini', '', 'GLB format'],
  nat: ['pack', '3D assets/Nature Kit/', 'GLTF format'],   // trees, grass and water (#59, #60, #58); its .glb files are in "GLTF format"
  trn: ['pack', '3D assets/Train Kit/', 'GLB format'],   // the train (#70); the kit has no station, so that is a scene of other kits' pieces
  // boats and cargo (#71); the Watercraft Pack has no dock, so the piers are the Pirate Kit's platforms
  wat: ['pack', '3D assets/Watercraft Pack/', 'GLB format'], pir: ['pack', '3D assets/Pirate Kit/', 'GLB format'],
};
const ONLY = (process.argv.find(a => a.startsWith('--only=')) || '').slice(7);
const nap = ms => new Promise(r => setTimeout(r, ms));

mkdirSync(KITS, { recursive: true });
const need = Object.keys(PACKS).filter(k => !existsSync(join(KITS, k)));
// Windows' own bsdtar reads zip, as macOS's tar does; a bare "tar" from Git Bash is GNU tar, which doesn't.
const TAR = process.platform === 'win32' ? join(process.env.SystemRoot || 'C:/Windows', 'System32', 'tar.exe') : 'tar';
for (const z of new Set(need.map(k => PACKS[k][0]))) {
  const [env, name, sha] = ZIPS[z], zip = process.env[env], kits = need.filter(k => PACKS[k][0] === z);
  if (!zip || !existsSync(zip)) throw new Error(`Not unpacked yet: ${kits.join(', ')}. Set ${env} to the path of ${name}.`);
  const hash = createHash('sha256'); for await (const part of createReadStream(zip)) hash.update(part);
  const got = hash.digest('hex'); if (got !== sha) throw new Error(`${zip}: SHA-256 ${got}, expected ${sha} (${name})`);
  for (const k of kits) {
    const [, dir, models] = PACKS[k], up = dir.split('/').length - 1, to = join(KITS, k), part = to + '.part';   // unpacked beside, then renamed: a stopped run leaves no half kit
    rmSync(part, { recursive: true, force: true }); mkdirSync(part);
    execFileSync(TAR, ['-xf', zip, '-C', part, `--strip-components=${up + 2}`, `${dir}Models/${models}`]);   // the models and their Textures only
    execFileSync(TAR, ['-xf', zip, '-C', part, `--strip-components=${up}`, `${dir}License.txt`]);
    if (!/CC0/.test(readFileSync(join(part, 'License.txt'), 'utf8'))) throw new Error(`${k}: not CC0`);
    renameSync(part, to); console.log('kit', k, 'from', name);
  }
}

const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.png': 'image/png', '.glb': 'model/gltf-binary' };
const server = createServer((q, r) => {
  const f = normalize(join(HERE, decodeURIComponent(q.url.split('?')[0])));
  if (!f.startsWith(HERE) || !existsSync(f)) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': TYPES[extname(f)] || 'application/octet-stream' }); r.end(readFileSync(f));
}).listen(0, '127.0.0.1');   // this machine only: the page and the kits are for the local Edge, not the network
if (!server.listening) await new Promise(r => server.once('listening', r));   // the port is known once it listens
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
