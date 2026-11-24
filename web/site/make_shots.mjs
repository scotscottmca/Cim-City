// Renders the landing page images (web/site/img/*.webp) and the share preview (web/brand/og-image.png) from the learn app,
// with the map's art: node web/site/make_shots.mjs
//
// Node 22 or later, nothing to install; Edge (or EDGE=<path to a Chromium>) renders. It serves web/ itself, over http, because
// the map's art does not load from a file. The page is the unbuilt one, which looks the same as the built one.
import { spawn } from 'node:child_process';
import { createServer } from 'node:http';
import { existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const WEB = join(dirname(fileURLToPath(import.meta.url)), '..'), IMG = join(WEB, 'site', 'img');
const nap = ms => new Promise(r => setTimeout(r, ms));
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.json': 'application/json', '.svg': 'image/svg+xml', '.woff2': 'font/woff2' };
const server = createServer((q, r) => {
  let p = decodeURIComponent(q.url.split('?')[0]); if (p.endsWith('/')) p += 'index.html';
  const f = normalize(join(WEB, p));
  if (!f.startsWith(WEB) || !existsSync(f)) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': TYPES[extname(f)] || 'application/octet-stream' }); r.end(readFileSync(f));
}).listen(0);
const APP = `http://127.0.0.1:${server.address().port}/index.html`;

const EDGE = process.env.EDGE || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', DBG = 9341;
const edge = spawn(EDGE, [`--remote-debugging-port=${DBG}`, `--user-data-dir=${mkdtempSync(join(tmpdir(), 'cimcity-shots-'))}`, '--no-first-run', '--no-default-browser-check',
  '--disable-features=CalculateNativeWinOcclusion', '--disable-backgrounding-occluded-windows', '--disable-renderer-backgrounding', '--window-size=1700,1300', 'about:blank'], { stdio: 'ignore' });
let tgt;
for (let k = 0; k < 50 && !tgt; k++) { await nap(200); try { tgt = (await (await fetch(`http://127.0.0.1:${DBG}/json`)).json()).find(t => t.type === 'page'); } catch { } }
const ws = new WebSocket(tgt.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
let id = 0; const wait = new Map();
ws.onmessage = m => { const d = JSON.parse(m.data); if (d.id && wait.has(d.id)) { wait.get(d.id)(d); wait.delete(d.id); } };
const cdp = (method, params = {}) => new Promise((res, rej) => { const i = ++id; wait.set(i, d => d.error ? rej(new Error(method + ': ' + d.error.message)) : res(d.result)); ws.send(JSON.stringify({ id: i, method, params })); });
const js = async e => { const r = await cdp('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text); return r.result.value; };
await cdp('Page.enable'); await cdp('Page.bringToFront');

// A fresh page at a size, with the art in (every sheet it will draw has loaded) and the map repainted.
async function open(w, h, hash = '', scale = 1) {
  await cdp('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: scale, mobile: w < 700 });
  await cdp('Page.navigate', { url: 'about:blank' }); await nap(200);
  await cdp('Page.navigate', { url: APP + hash });
  for (let k = 0; k < 100 && !(await js('typeof M !== "undefined" && !!M && M.painted > 0').catch(() => false)); k++) await nap(200);
  await js(`localStorage.setItem('cimcity-animations', 'off')`); await nap(600);
}
const settle = async () => { for (let k = 0; k < 40; k++) { await nap(250); if (await js(`!!ART && [...SHEETS.values()].every(i => i.ready)`)) break; } await js('paint(); 0'); await nap(400); };
const HIDE = `document.querySelectorAll('#top,#side,#legend,#banner,#toast,#zoom,#stage').forEach(n => n.style.display = 'none'); document.querySelector('#signs').style.visibility = 'visible'`;
// Frame district dist (or the whole city when dist < 0) by hand: the app's own framing measures the HUD that is hidden.
const FRAME = (shift, pad, lift, dist, up) => `(() => { const d = M.districts[${dist}], box = ${dist} < 0 ? [[0, 0], [M.wi, 0], [M.wi, M.wj], [0, M.wj]] : [[d.i0, d.j0], [d.i1, d.j0], [d.i1, d.j1], [d.i0, d.j1]];
  const [x0, y0, x1, y1] = bboxOfTiles(box, ${lift}), w = (x1 - x0) * ${pad}, h = w * innerHeight / innerWidth;
  vb = { x: (x0 + x1) / 2 - w * ${shift}, y: (y0 + y1) / 2 - h * ${up}, w, h }; setVB(); })()`;
const shot = async (file, type = 'webp') => { const { data } = await cdp('Page.captureScreenshot', { format: type, ...(type === 'webp' ? { quality: 82 } : {}) }); const b = Buffer.from(data, 'base64'); writeFileSync(file, b); console.log(file.slice(WEB.length + 1), Math.round(b.length / 1024), 'KB'); return data; };

await open(1600, 1100); await js(HIDE); await js(FRAME(.42, 1.2, 130, 0, .5)); await settle(); await shot(join(IMG, 'hero-night.webp'));
await js(`document.body.classList.add('traffic')`); await js(FRAME(.5, 1.05, 130, 0, .5)); await settle(); await shot(join(IMG, 'traffic-night.webp'));
await open(1200, 800); await js(HIDE); await js(`showRoute(M.blds.find(b => b.c.n === 'Win32_Processor'))`); await nap(300); await js(HIDE);
await js(FRAME(.5, .75, 60, 0, .62)); await settle(); await shot(join(IMG, 'cim-route.webp'));
await open(1200, 800, '#configmgr'); await js(HIDE); await js(FRAME(.5, .62, 120, -1, .55)); await settle(); await shot(join(IMG, 'configmgr-night.webp'));
await open(1200, 800); await js(`openInterior(M.blds.find(b => b.c.n === 'Win32_Process'), 0)`); await nap(400); await shot(join(IMG, 'interior.webp'));
await open(390, 700, '', 2); await js(`openInterior(M.blds.find(b => b.c.n === 'Win32_Process'), 0)`); await nap(400); await shot(join(IMG, 'interior-phone.webp'));

// The share preview: Downtown on the right two thirds, the card on the left.
await open(1200, 630); await js(HIDE);
await js(`(() => { const d = M.districts[0], [x0, y0, x1, y1] = bboxOfTiles([[d.i0, d.j0], [d.i1, d.j0], [d.i1, d.j1], [d.i0, d.j1]], 130);
  const w = (x1 - x0) * 1.45, h = w * innerHeight / innerWidth; vb = { x: (x0 + x1) / 2 - w * .62, y: (y0 + y1) / 2 - h / 2 - h * .02, w, h }; setVB(); })()`);
await settle();
const city = (await cdp('Page.captureScreenshot', { format: 'png' })).data, logo = readFileSync(join(WEB, 'brand', 'cimcity-logo.svg'), 'utf8');
await cdp('Page.navigate', { url: APP.replace('index.html', '404.html') }); await nap(600);   // a page of the same server, so the card's fonts load (same origin)
const { frameTree } = await cdp('Page.getFrameTree');
await cdp('Page.setDocumentContent', { frameId: frameTree.frame.id, html: `<html><head><style>
@font-face{font-family:'IBM Plex Sans';font-weight:500;src:url(/brand/fonts/ibm-plex-sans-500.woff2) format('woff2')}
@font-face{font-family:'IBM Plex Mono';font-weight:500;src:url(/brand/fonts/ibm-plex-mono-500.woff2) format('woff2')}</style></head>
<body style="margin:0">
<div style="position:relative;width:1200px;height:630px;background:url(data:image/png;base64,${city}) center/cover">
  <div style="position:absolute;left:56px;top:56px;bottom:56px;width:470px;box-sizing:border-box;padding:44px 40px;border-radius:24px;background:#FFFDF8;box-shadow:0 10px 30px rgba(20,30,40,.3);display:flex;flex-direction:column;gap:22px;color:#1E2A3A;font-family:'IBM Plex Sans',sans-serif">
    <div style="width:380px">${logo.replace('<svg ', '<svg style="width:100%;height:auto;display:block" ')}</div>
    <div style="font-size:31px;line-height:1.25;font-weight:500">Explore Windows CIM and WMI as a city, not a phone book.</div>
    <div style="font-size:21px;line-height:1.45;color:#475163">Namespaces are districts, classes are buildings, instances live inside. ConfigMgr too.</div>
    <div style="margin-top:auto;font:500 22px 'IBM Plex Mono',monospace;color:#C9705A">cimcity.app</div>
  </div>
</div></body></html>` });
const fonts = await js(`Promise.all(["500 20px 'IBM Plex Sans'", "500 20px 'IBM Plex Mono'"].map(f => document.fonts.load(f))).then(r => r.every(l => l.length))`);
if (!fonts) throw new Error("the card's fonts did not load");
await nap(500); await shot(join(WEB, 'brand', 'og-image.png'), 'png');
edge.kill(); server.close(); process.exit(0);
