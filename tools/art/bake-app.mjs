// The rewrite's art, from Kenney's CC0 kits: KENNEY_PACK=<Kenney Game Assets All-in-1 3.9.0.zip> node tools/art/bake-app.mjs
//
// Nothing to install; Edge (or EDGE=<path to a Chromium>) renders, and three.js comes from a CDN. The pack is the owner's own
// copy, never downloaded here. app/CimCity/art/models.json says which models the app uses and what for, written by hand. This
// fills in the rest and writes:
//   app/CimCity/art/<name>.glb       the kit's model with its parts joined, and without its texture, which every model of a kit shares
//   app/CimCity/art/<kit>.png        that texture
//   app/CimCity/art/top.png          every model from straight above, facing north, east, south and west, for the 2D city
//   app/CimCity/art/shadows.png      their shadows, on their own because they fall under the buildings next door
//   app/CimCity/art/models.json      each model's measurements, colours and place in those two sheets
//   docs/kenney-models.md and docs/kenney-models/<name>.webp      the record to design our own models from (#103, #104)
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { createReadStream, existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { basename, dirname, extname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { launch } from '../edge.mjs';

const HERE = dirname(fileURLToPath(import.meta.url)), ROOT = join(HERE, '..', '..'), ART = join(ROOT, 'app', 'CimCity', 'art'), DOCS = join(ROOT, 'docs'), PICS = join(DOCS, 'kenney-models');
const PACK = process.env.KENNEY_PACK, SHA = 'e5687854b0637fe86d3123047641785fa5527466e4bf07af0ddf6b13cecbcfec';
const TAR = process.platform === 'win32' ? join(process.env.SystemRoot || 'C:/Windows', 'System32', 'tar.exe') : 'tar';
const sha256 = b => createHash('sha256').update(b).digest('hex');
if (!PACK || !existsSync(PACK)) throw new Error('Set KENNEY_PACK to the path of Kenney Game Assets All-in-1 3.9.0.zip');
{ const h = createHash('sha256'); for await (const part of createReadStream(PACK)) h.update(part); const got = h.digest('hex'); if (got !== SHA) throw new Error(`${PACK}: SHA-256 ${got}, expected ${SHA} (3.9.0)`); }

const models = JSON.parse(readFileSync(join(ART, 'models.json'), 'utf8'));
const kits = [...new Set(models.map(m => m.kit))], short = k => k.replace(/^City Kit - | Kit$/g, '').toLowerCase();
const tmp = mkdtempSync(join(tmpdir(), 'cimcity-kits-'));
process.on('exit', () => rmSync(tmp, { recursive: true, force: true }));
const at = m => `3D assets/${m.kit}/Models/${m.kit === 'Nature Kit' ? 'GLTF' : 'GLB'} format/${m.file}.glb`;
const textured = kits.filter(k => k !== 'Nature Kit');   // the Nature Kit's models carry plain colours
execFileSync(TAR, ['-xf', PACK, '-C', tmp, ...new Set(models.map(at)), ...kits.map(k => `3D assets/${k}/License.txt`), ...textured.map(k => `3D assets/${k}/Models/GLB format/Textures/colormap.png`)]);

const version = {};
for (const k of kits) {
  const text = readFileSync(join(tmp, '3D assets', k, 'License.txt'), 'utf8');
  if (!/CC0/.test(text)) throw new Error(`${k}: not CC0`);
  version[k] = text.match(/\((\d[\d.]*)\)/)[1];
}
for (const f of readdirSync(ART)) if (/\.(glb|png)$/.test(f)) rmSync(join(ART, f));
mkdirSync(PICS, { recursive: true }); for (const f of readdirSync(PICS)) rmSync(join(PICS, f));
for (const k of textured) writeFileSync(join(ART, short(k) + '.png'), readFileSync(join(tmp, '3D assets', k, 'Models/GLB format/Textures/colormap.png')));

// A .glb without its pictures: the app gives each model its kit's texture, so the picture isn't in there 20 times over.
// Its parts are joined into one mesh, each where its node puts it. They may only be moved, not turned or scaled.
function bare(b, m) {
  const len = b.readUInt32LE(12), j = JSON.parse(b.subarray(20, 20 + len)), bin = Buffer.from(b.subarray(20 + len));
  const still = n => !n.matrix && (n.rotation ?? [0, 0, 0, 1]).every((v, i) => v === (i === 3 ? 1 : 0)) && (n.scale ?? [1, 1, 1]).every(v => v === 1);
  if (!j.nodes.every(still) || j.animations?.length || j.skins?.length) throw new Error(`${m.name}: a part is turned, scaled or animated, which the app doesn't expect`);
  if (j.meshes.length > 1) {
    const parts = j.nodes.filter(n => n.mesh !== undefined), moved = new Set();
    if (j.nodes.some(n => n.children?.some(c => n.translation?.some(v => v) && j.nodes[c].mesh !== undefined))) throw new Error(`${m.name}: a part inside a moved part`);
    for (const n of parts) for (const p of j.meshes[n.mesh].primitives) {
      const a = j.accessors[p.attributes.POSITION], view = j.bufferViews[a.bufferView], by = n.translation ?? [0, 0, 0];
      if (moved.has(a) || a.componentType !== 5126) throw new Error(`${m.name}: two parts share their points`);
      moved.add(a);
      for (let v = 0; v < a.count; v++) for (let k = 0; k < 3; k++) {
        const o = 8 + (view.byteOffset ?? 0) + (a.byteOffset ?? 0) + v * (view.byteStride ?? 12) + k * 4;   // 8: the chunk's own head
        bin.writeFloatLE(bin.readFloatLE(o) + by[k], o);
      }
      a.min = a.min.map((v, k) => Math.fround(v + by[k])); a.max = a.max.map((v, k) => Math.fround(v + by[k]));
    }
    j.meshes = [{ name: m.name, primitives: parts.flatMap(n => j.meshes[n.mesh].primitives) }];
    j.nodes = [{ name: m.name, mesh: 0 }]; j.scenes = [{ nodes: [0] }]; j.scene = 0;
  }
  if (j.images?.some(i => !i.uri)) throw new Error(`${m.name}: the picture is inside the file`);
  for (const k of ['images', 'textures', 'samplers']) delete j[k];
  for (const mat of j.materials) { delete mat.pbrMetallicRoughness?.baseColorTexture; delete mat.extensions; }
  delete j.extensionsUsed; delete j.extensionsRequired;
  let text = Buffer.from(JSON.stringify(j)); text = Buffer.concat([text, Buffer.alloc((4 - text.length % 4) % 4, 32)]);
  const head = Buffer.alloc(20); head.write('glTF', 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(20 + text.length + bin.length, 8); head.writeUInt32LE(text.length, 12); head.write('JSON', 16);
  return Buffer.concat([head, text, bin]);
}
for (const m of models) {
  const b = readFileSync(join(tmp, at(m))), out = bare(b, m);
  Object.assign(m, { kitVersion: version[m.kit], texture: m.kit === 'Nature Kit' ? null : short(m.kit) + '.png', fileSha256: sha256(b), glbSha256: sha256(out) });
  writeFileSync(join(ART, m.name + '.glb'), out);
}

const TYPES = { '.html': 'text/html', '.glb': 'model/gltf-binary', '.png': 'image/png' };
const server = createServer((q, r) => {
  const name = basename(decodeURIComponent(q.url)), file = name === 'bake-app.html' ? join(HERE, name) : join(ART, name);
  if (!existsSync(file) || !TYPES[extname(file)]) { r.writeHead(404).end(); return; }
  r.writeHead(200, { 'content-type': TYPES[extname(file)] }).end(readFileSync(file));
});
await new Promise(ok => server.listen(0, '127.0.0.1', ok));
const stop = setTimeout(() => { console.error('too slow: no answer in 2 minutes'); process.exit(1); }, 120000);
const { cdp, js, close } = await launch({ size: [1200, 900], tag: 'app-art', headless: true, args: ['--enable-unsafe-swiftshader'] });
try {
  await cdp('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/bake-app.html` });
  for (let n = 0; !await js('!!window.BAKE').catch(() => false); n++) { if (n > 100) throw new Error('the page did not load three.js'); await new Promise(r => setTimeout(r, 200)); }
  const got = await js(`BAKE(${JSON.stringify(models)})`), png = u => Buffer.from(u.split(',')[1], 'base64');
  writeFileSync(join(ART, 'top.png'), png(got.top)); writeFileSync(join(ART, 'shadows.png'), png(got.shadows));
  for (const m of models) { Object.assign(m, got.models[m.name].facts); writeFileSync(join(PICS, m.name + '.webp'), png(got.models[m.name].picture)); }
} finally { clearTimeout(stop); close(); server.close(); }

writeFileSync(join(ART, 'models.json'), '[\n' + models.map(m => ' ' + JSON.stringify(m)).join(',\n') + '\n]\n');

const n = v => +v.toFixed(2), kb = f => Math.round(readFileSync(join(ART, f)).length / 1024);
writeFileSync(join(DOCS, 'kenney-models.md'), `---
description: "Every Kenney model the rewrite uses, measured and pictured, to design CIM City's own from."
---

# The Kenney models in the rewrite

Every Kenney model in \`app/CimCity/art\` (#103), the free set. The app is normally built with ANIMPIC Studio's models, which are recorded in a private repository, and with these when it has no access to them (\`app/README.md\`). Version 1 replaces each one with CIM City's own, modelled in Blender (#104), and this is what the replacement has to match.

Don't edit this page: \`tools/art/bake-app.mjs\` writes it from \`app/CimCity/art/models.json\`, and a test fails if a model in the app has no complete entry there. The use, look and fit are written by hand in that file. Everything else is measured from the kit's own file.

## Rules for every model

- **Scale:** one unit is one tile of the map, which is a road tile or one building's plot. "As drawn" is the size after the app has scaled the model evenly to its width on the plot.
- **Origin:** on the ground, in the middle of the plot. Up is Y, and south on the map is Z.
- **Front:** buildings face north (-Z) in the file. The app turns them to face their street.
- **Parts:** each is one still mesh, with no moving parts, no animation and no bones, so a whole district of one model can be drawn at once.
- **Size bands:** a class's number of instances chooses the band, and its name chooses between the two models. Each band is taller and wider than the one before, which a replacement has to keep.
- **2D:** the same models drawn from straight above, so the roof has to say what the building is.
- **Colours:** the share of the model's surface. City kit models take them from one texture for the whole kit, and Nature Kit models from their materials.

All of them are CC0, by Kenney (kenney.nl), from Kenney Game Assets All-in-1 3.9.0.

${models.map(m => `## ${m.name}

![${m.name}](kenney-models/${m.name}.webp)

| | |
|---|---|
| Kit and file | ${m.kit} ${m.kitVersion}, \`${m.file}.glb\` |
| Used for | ${m.use} |
| Look | ${m.look} |
| Fit | ${m.fit} |
| Size in the file (X, Y, Z) | ${m.size.map(n).join(' × ')} |
| As drawn (X, Y, Z) | ${m.size.map(v => n(v * m.scale)).join(' × ')} tiles, scaled by ${n(m.scale)} |
| Triangles | ${m.triangles.toLocaleString('en-US')} |
| Materials | ${m.materials.join(', ')}${m.texture ? `, texture \`${m.texture}\`` : ''} |
| Colours in the file | ${m.colours.map(c => `\`${c.hex}\` ${c.share}%`).join(', ')} |${m.paint ? `\n| Repainted by the app | ${Object.entries(m.paint).map(([k, v]) => `${k} \`${v}\``).join(', ')} |` : ''}
| Moving parts | ${m.moving} |
`).join('\n')}`);
console.log(`${models.length} models, top.png ${kb('top.png')} kB, shadows.png ${kb('shadows.png')} kB`);
process.exit(0);
