// Renders the idea sheets: node tools/art/ideas/render.mjs [rail|other ...] [--only=name,name] [--out=file.png]
// Serves tools/art (so ideas.html finds the kits unpacked in tools/art/kits), opens the page in a headless Edge and saves
// the sheet it draws as rail.png and other.png beside this file.
import { createServer } from 'node:http';
import { existsSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';
import { launch, nap } from '../../edge.mjs';

const HERE = dirname(fileURLToPath(import.meta.url)), ART = dirname(HERE);
const args = process.argv.slice(2), opt = n => (args.find(a => a.startsWith(`--${n}=`)) || '').split('=')[1] || '';
const sheets = args.filter(a => !a.startsWith('--')); if (!sheets.length) sheets.push('rail', 'other');
const TYPES = { '.html': 'text/html', '.png': 'image/png', '.glb': 'model/gltf-binary', '.js': 'text/javascript' };
const server = createServer((q, r) => {
  const u = decodeURIComponent(q.url.split('?')[0]), f = normalize(join(ART, u));
  if (!f.startsWith(ART) || !existsSync(f) || !statSync(f).isFile()) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': TYPES[extname(f)] || 'application/octet-stream' }); r.end(readFileSync(f));
}).listen(0, '127.0.0.1');
await new Promise(r => server.once('listening', r));
setTimeout(() => { console.error('timed out'); process.exit(1); }, 100000);   // never hang: exiting closes the browser too

const { cdp, js, close } = await launch({ tag: 'ideas', headless: true, size: [1900, 1200] });
let bad = 0;
try {
  for (const s of sheets) {
    const only = opt('only'), cols = opt('cols');
    await cdp('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/ideas/ideas.html?sheet=${s}${only ? '&only=' + only : ''}${cols ? '&cols=' + cols : ''}` });
    await nap(300);
    for (let k = 0; k < 340 && await js('document.title').catch(() => '') !== 'done'; k++) await nap(250);
    const errors = await js('window.ERRORS || ["the page did not finish"]');
    for (const e of errors) { console.error(e); bad++; }
    const png = await js('window.PNG ? window.PNG() : ""');
    if (png) { const out = opt('out') || join(HERE, s + '.png'); writeFileSync(out, Buffer.from(png.split(',')[1], 'base64')); console.log(out); }
  }
} catch (e) { console.error(e); bad++; }
close(); process.exit(bad ? 1 : 0);
