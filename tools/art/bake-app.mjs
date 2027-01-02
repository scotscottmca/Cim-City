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
//   docs/kenney-models.md and docs/kenney-models/<name>.webp      the record of each model (#103)
//
// A model with "parts" is put together from files of its one kit, in the units of its "tile", which is how many of them a tile is wide, if its width isn't given. Of each part: its "file", unless it's the
// model's own; its "size", a factor or three; quarter "turn"s clockwise; where the middle of its foot is, "at"; "round", which takes what runs from north to south round to the west;
// "between" two heights, which leaves out the rest; "staves", only the sides that face the four quarters, seen from inside too; "colour", one spot of the kit's texture for all of it.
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
const kits = [...new Set(models.map(m => m.kit))], short = k => k.replace(/^City Kit - | Kit$/g, '').toLowerCase().replaceAll(' ', '-');
const tmp = mkdtempSync(join(tmpdir(), 'cimcity-kits-'));
process.on('exit', () => rmSync(tmp, { recursive: true, force: true }));
const at = (m, file = m.file) => `3D assets/${m.kit}/Models/${m.kit === 'Nature Kit' ? 'GLTF' : 'GLB'} format/${file}.glb`;
const files = m => m.parts ? [...new Set(m.parts.map(p => p.file ?? m.file))] : [m.file];
const textured = kits.filter(k => k !== 'Nature Kit');   // the Nature Kit's models carry plain colours
execFileSync(TAR, ['-xf', PACK, '-C', tmp, ...new Set(models.flatMap(m => files(m).map(f => at(m, f)))), ...kits.map(k => `3D assets/${k}/License.txt`), ...textured.map(k => `3D assets/${k}/Models/GLB format/Textures/colormap.png`)]);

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

// One mesh of several files, or of a file that has to be turned, stretched or cut.
function built(m) {
  const KIND = { 5121: ['readUInt8', 1], 5123: ['readUInt16LE', 2], 5125: ['readUInt32LE', 4], 5126: ['readFloatLE', 4] }, WIDE = { SCALAR: 1, VEC2: 2, VEC3: 3 }, all = [];   // three corners a triangle: [place, normal, uv]
  for (const p of m.parts) {
    const b = readFileSync(join(tmp, at(m, p.file))), len = b.readUInt32LE(12), j = JSON.parse(b.subarray(20, 20 + len)), bin = b.subarray(28 + len), own = [];
    const read = n => { const a = j.accessors[n], v = j.bufferViews[a.bufferView], [get, size] = KIND[a.componentType], w = WIDE[a.type], from = (v.byteOffset ?? 0) + (a.byteOffset ?? 0), step = v.byteStride ?? w * size; return Array.from({ length: a.count }, (_, i) => Array.from({ length: w }, (_, k) => bin[get](from + i * step + k * size))); };
    const walk = (n, by, to) => {
      const q = j.nodes[n]; if (q.matrix || (q.rotation ?? [0, 0, 0, 1]).some((v, i) => v !== (i === 3 ? 1 : 0))) throw new Error(`${m.name}: a part is turned in its file`);
      to = to.map((v, k) => v + by[k] * (q.translation?.[k] ?? 0)); by = by.map((v, k) => v * (q.scale?.[k] ?? 1));
      if (q.mesh !== undefined) for (const s of j.meshes[q.mesh].primitives) { const [pos, nor, uv] = ['POSITION', 'NORMAL', 'TEXCOORD_0'].map(k => read(s.attributes[k])); for (const [i] of read(s.indices)) own.push([pos[i].map((v, k) => v * by[k] + to[k]), nor[i], uv[i]]); }
      for (const c of q.children ?? []) walk(c, by, to);
    };
    for (const n of j.scenes[j.scene ?? 0].nodes) walk(n, [1, 1, 1], [0, 0, 0]);
    const end = k => [Math.min, Math.max].map(f => own.reduce((a, c) => f(a, c[0][k]), own[0][0][k])), mid = [0, 1, 2].map(k => k === 1 ? end(k)[0] : (end(k)[0] + end(k)[1]) / 2), size = [p.size ?? 1].flat();
    let made = [];
    for (let t = 0; t < own.length; t += 3) {
      const tri = own.slice(t, t + 3), y = tri.reduce((a, c) => a + c[0][1] - mid[1], 0) / 3, [n] = [tri[0][1]];
      if (p.between && (y < p.between[0] || y > p.between[1]) || p.staves && Math.max(Math.abs(n[0]), Math.abs(n[2])) < .93) continue;
      made.push(...tri); if (p.staves) made.push(...[...tri].reverse().map(([v, d, u]) => [v, d.map(c => -c), u]));
    }
    made = made.map(([v, d, u]) => {
      const s = k => size[k] ?? size[0]; v = v.map((c, k) => (c - mid[k]) * s(k)); d = d.map((c, k) => c / s(k));
      for (let q = 0; q < (p.turn ?? 0); q++) { v = [-v[2], v[1], v[0]]; d = [-d[2], d[1], d[0]]; }
      return [v.map((c, k) => c + (p.at?.[k] ?? 0)), d, p.colour ?? u];
    });
    all.push(...p.round ? bent(made, m.tile) : made);
  }
  const o = [0, 1, 2].map(k => Buffer.from(new Float32Array(all.flatMap(c => { const l = k === 1 ? Math.hypot(...c[1]) || 1 : 1; return c[k].map(v => v / l); })).buffer)), ends = f => [0, 1, 2].map(k => Math.fround(all.reduce((a, c) => f(a, c[0][k]), all[0][0][k]))), low = ends(Math.min), high = ends(Math.max);
  if (m.tile) m.width = +(Math.max(high[0] - low[0], high[2] - low[2]) / m.tile).toFixed(4);
  let from = 0; const views = o.map(b => { const v = { buffer: 0, byteOffset: from, byteLength: b.length, target: 34962 }; from += b.length; return v; }), bin = Buffer.concat(o);
  const j = { asset: { version: '2.0' }, scene: 0, scenes: [{ nodes: [0] }], nodes: [{ name: m.name, mesh: 0 }], meshes: [{ name: m.name, primitives: [{ attributes: { POSITION: 0, NORMAL: 1, TEXCOORD_0: 2 }, material: 0 }] }], materials: [{ name: 'colormap', pbrMetallicRoughness: { metallicFactor: 0, roughnessFactor: 1 } }],
    accessors: ['VEC3', 'VEC3', 'VEC2'].map((type, n) => ({ bufferView: n, componentType: 5126, count: all.length, type, ...(!n && { min: low, max: high }) })), bufferViews: views, buffers: [{ byteLength: bin.length }] };
  let text = Buffer.from(JSON.stringify(j)); text = Buffer.concat([text, Buffer.alloc((4 - text.length % 4) % 4, 32)]);
  const head = Buffer.alloc(20), more = Buffer.alloc(8); head.write('glTF', 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(28 + text.length + bin.length, 8); head.writeUInt32LE(text.length, 12); head.write('JSON', 16); more.writeUInt32LE(bin.length, 0); more.write('BIN\0', 4);
  return Buffer.concat([head, text, more, bin]);
}
// What crosses a tile from north to south, taken round its north-west corner to the west instead. It's cut into short lengths first.
function bent(all, tile) {
  const half = tile / 2, N = 15, o = [], mix = (a, b, t) => a.map((q, n) => q.map((c, k) => c + (b[n][k] - c) * t));
  const clip = (shape, z, side) => shape.flatMap((a, k) => { const b = shape[(k + 1) % shape.length], p = (a[0][2] - z) * side, q = (b[0][2] - z) * side; return [...(p >= 0 ? [a] : []), ...(p >= 0 !== q >= 0 ? [mix(a, b, p / (p - q))] : [])]; });
  for (let t = 0; t < all.length; t += 3) for (let n = 0; n < N; n++) {
    const shape = clip(clip(all.slice(t, t + 3), (n / N - .5) * tile, 1), ((n + 1) / N - .5) * tile, -1);
    for (let k = 2; k < shape.length; k++) for (const [p, d, u] of [shape[0], shape[k - 1], shape[k]]) {
      const a = (p[2] / tile + .5) * Math.PI / 2, [c, s] = [Math.cos(a), Math.sin(a)], r = half + p[0];
      o.push([[r * c - half, p[1], r * s - half], [d[0] * c - d[2] * s, d[1], d[0] * s + d[2] * c], u]);
    }
  }
  return o;
}
for (const m of models) {
  const b = Buffer.concat(files(m).map(f => readFileSync(join(tmp, at(m, f))))), out = m.parts ? built(m) : bare(b, m);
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
description: "Every Kenney model the rewrite uses, measured and pictured."
---

# The Kenney models in the rewrite

Every Kenney model in \`app/CimCity/art\` (#103), the free set. The app is built with ANIMPIC Studio's models, which are recorded in a private repository, and these only stand in for them in a build without access to that (\`app/README.md\`).

Don't edit this page: \`tools/art/bake-app.mjs\` writes it from \`app/CimCity/art/models.json\`, and a test fails if a model in the app has no complete entry there. The use, look and fit are written by hand in that file. Everything else is measured from the kit's own file.

## Rules for every model

- **Scale:** one unit is one tile of the map, which is a road tile or one building's plot. "As drawn" is the size after the app has scaled the model evenly to its width on the plot.
- **Origin:** on the ground, in the middle of the plot. Up is Y, and south on the map is Z.
- **Front:** a class's building faces north (-Z) in the file, and everything else that has a front, such as a vehicle, a station or the hospital, faces south (Z). The app turns them to face their street.
- **Parts:** each is one still mesh, some of them put together from several of a kit's files, with no moving parts, no animation and no bones, so a whole district of one model can be drawn at once.
- **Size bands:** a class's number of instances chooses the band, and its name chooses between the two models. Each band is taller and wider than the one before.
- **2D:** the same models drawn from straight above, so the roof has to say what the building is.
- **Colours:** the share of the model's surface. City kit models take them from one texture for the whole kit, and Nature Kit models from their materials.

All of them are CC0, by Kenney (kenney.nl), from Kenney Game Assets All-in-1 3.9.0.

${models.map(m => `## ${m.name}

![${m.name}](kenney-models/${m.name}.webp)

| | |
|---|---|
| Kit and file | ${m.kit} ${m.kitVersion}, ${files(m).map(f => `\`${f}.glb\``).join(', ')} |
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
