// Renders the ideas: node tools/art/ideas/render.mjs
// Serves tools/art (so ideas.html finds the kits unpacked in tools/art/kits), opens the page in a headless Edge, draws the rail
// sheet and the other sheet, and saves them one above the other as ideas.png beside this file: the one file to send.
// To look at part of it while working: render.mjs <rail|other|ref> [--only=name,name] [--cols=n] --out=file.png
import { createServer } from 'node:http';
import { existsSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';
import { launch, nap } from '../../edge.mjs';

const HERE = dirname(fileURLToPath(import.meta.url)), ART = dirname(HERE);
const args = process.argv.slice(2), opt = n => (args.find(a => a.startsWith(`--${n}=`)) || '').split('=')[1] || '';
const sheets = args.filter(a => !a.startsWith('--')), whole = !sheets.length; if (whole) sheets.push('rail', 'other');
if (!whole && !opt('out')) { console.error('a part needs --out=file.png: ideas.png is always the whole of it'); process.exit(1); }
const TYPES = { '.html': 'text/html', '.png': 'image/png', '.glb': 'model/gltf-binary', '.js': 'text/javascript' };
const server = createServer((q, r) => {
  const u = decodeURIComponent(q.url.split('?')[0]), f = normalize(join(ART, u));
  if (!f.startsWith(ART) || !existsSync(f) || !statSync(f).isFile()) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'content-type': TYPES[extname(f)] || 'application/octet-stream' }); r.end(readFileSync(f));
}).listen(0, '127.0.0.1');
await new Promise(r => server.once('listening', r));
setTimeout(() => { console.error('timed out'); process.exit(1); }, 100000);   // never hang: exiting closes the browser too

const { cdp, js, close } = await launch({ tag: 'ideas', headless: true, size: [1900, 1200] });
let bad = 0; const done = [];
try {
  for (const s of sheets) {
    const only = opt('only'), cols = opt('cols');
    await cdp('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/ideas/ideas.html?sheet=${s}${only ? '&only=' + only : ''}${cols ? '&cols=' + cols : ''}` });
    await nap(300);
    for (let k = 0; k < 340 && await js('document.title').catch(() => '') !== 'done'; k++) await nap(250);
    const errors = await js('window.ERRORS || ["the page did not finish"]');
    for (const e of errors) { console.error(e); bad++; }
    const png = await js('window.PNG ? window.PNG() : ""');
    if (png && whole) done.push(png);
    else if (png) { writeFileSync(opt('out'), Buffer.from(png.split(',')[1], 'base64')); console.log(opt('out')); }
  }
  if (whole && !bad) {   // one above the other, on the sheets' own paper
    const png = await js(`(async () => { const ims = await Promise.all(${JSON.stringify(done)}.map(u => new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = no; i.src = u; })));
      const c = document.createElement('canvas'); c.width = Math.max(...ims.map(i => i.width)); c.height = ims.reduce((h, i) => h + i.height, 0) + 16 * (ims.length - 1);
      const x = c.getContext('2d'); x.fillStyle = '#f7f5ee'; x.fillRect(0, 0, c.width, c.height); let y = 0; for (const i of ims) { x.drawImage(i, 0, y); y += i.height + 16; } return c.toDataURL('image/png'); })()`);
    const out = join(HERE, 'ideas.png'); writeFileSync(out, Buffer.from(png.split(',')[1], 'base64')); console.log(out);
  }
} catch (e) { console.error(e); bad++; }
close(); process.exit(bad ? 1 : 0);
