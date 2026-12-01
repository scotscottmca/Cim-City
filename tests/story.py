# change on the map as a story, on the sample city with made-up events (no host): a class is created and a crew builds
# it in a spare lot, residents move in, a full estate shrinks its new lots, a deleted class is boarded up then demolished, one
# van for a burst, floors rise under a crane. Nothing that was in the layout ever moves. Screenshots go to tests/out/story-*.png.
import sys, pathlib, http.server, threading, functools
from playwright.sync_api import sync_playwright
from live import watch

root = pathlib.Path(__file__).parent.parent / 'web' / 'dist'
out = pathlib.Path(__file__).parent / 'out'; out.mkdir(exist_ok=True)
class Quiet(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *a): pass
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 0), functools.partial(Quiet, directory=str(root)))
threading.Thread(target=srv.serve_forever, daemon=True).start()
BASE = f'http://127.0.0.1:{srv.server_address[1]}'
fails, passed = [], [0]
def check(name, cond):
    if cond: passed[0] += 1; print('PASS', name)
    else: fails.append(name); print('FAIL', name)

LOAD = "typeof M !== 'undefined' && M && M.painted > 0"
# Where every building that is in the layout stands, as text.
SNAP = "M.blds.filter(b => !b.lot).map(b => [b.c.n, b.i0, b.i1, b.j0, b.j1].join(',')).join(';')"
FOCUS = "(() => { const y = M.yard, [x, yy] = P(y.i + y.w / 2, y.j + y.d / 2); vb.w = 900; vb.h = vb.w * innerHeight / innerWidth; vb.x = x - vb.w / 2; vb.y = yy - vb.h / 2; setVB(); })()"
# the region's one yard stands apart: YARD_GAP clear of every town (the newest too).
APART = "M.towns.every(t => M.yard.i0 >= t.i1 + YARD_GAP || M.yard.i1 <= t.i0 - YARD_GAP || M.yard.j0 >= t.j1 + YARD_GAP || M.yard.j1 <= t.j0 - YARD_GAP)"

def ev(pg, js, err=None):   # an evaluate that throws fails its check instead of ending the run
    try: return pg.evaluate(js)
    except Exception as e: print('ERROR', str(e).splitlines()[0][:200]); return err

def page(br, **kw):
    ctx = br.new_context(viewport={'width': 1280, 'height': 800}, **kw)
    pg = ctx.new_page(); pg.on('pageerror', lambda e: fails.append('pageerror: ' + str(e)))
    pg.goto(BASE + '/learn/cim/'); pg.wait_for_function(LOAD, timeout=15000); pg.wait_for_timeout(300)
    return pg

with sync_playwright() as p:
    br = p.chromium.launch(); watch(br, fails)
    pg = page(br)
    ns = pg.evaluate('D.namespaces[0].name')
    # --- the layout reserves spare lots and a yard ---
    lots = pg.evaluate("M.districts.map(d => [d.spare, d.used])")
    check('layout: every estate has at least 15% spare lots, and at least 3', all(s >= max(3, -(-u * 15 // 100)) for s, u in lots))
    FD = """(() => { const c = (n, ext = '') => ({ n, chain: [{ n }], external: ext, kids: [], p: [] });
      const cls = [...Array.from({ length: 234 }, (_, k) => c('MSFT_NetThing' + k)), ...Array.from({ length: 60 }, (_, k) => c('CIM_Policy' + k)),
        ...Array.from({ length: 19 }, (_, k) => c('MSFT_Printer' + k)), ...['CIM_InstCreation', 'CIM_InstDeletion'].map(n => c(n, '__InstanceOperationEvent'))];
      return estatesOf({ name: 'root\\\\StandardCimv2' }, cls).map(e => [e.name, e.cls.length, !!e.radio, !!e.whole]); })()"""
    q = pg.evaluate(FD)
    check('quarters: a 315-class town splits; every quarter has 20+ classes; no name twice (%s)' % q, len(q) >= 2 and all(n >= 20 for _, n, _, _ in q) and len({x[0] for x in q}) == len(q) and sum(x[1] for x in q) == 315)
    check('quarters: a 59-class town stays whole, under its own name', pg.evaluate("(() => { const e = estatesOf({ name: 'root\\\\Small' }, Array.from({ length: 59 }, (_, k) => ({ n: 'MSFT_A' + k, chain: [], external: '' }))); return e.length === 1 && e[0].whole; })()"))
    check('quarters: a 60-class town of one family stays whole, under its own name', pg.evaluate("(() => { const e = estatesOf({ name: 'root\\\\Small' }, Array.from({ length: 60 }, (_, k) => ({ n: 'MSFT_A' + k, chain: [], external: '' }))); return e.length === 1 && e[0].whole && e[0].name === townName('root\\\\Small'); })()"))
    # A segment's houses on each side are one class street (a cross segment's corner lots aside); every segment lies in its
    # estate (an avenue segment on the avenue below it); one square at each head; no building on a road cell.
    ROWS = """(() => { const bad = [];
      for (const r of M.rows.filter(r => r.axis === 'h')) { const bs = M.blds.filter(b => b.d === r.d && b.sg === r.sg && !b.lot);
        for (const up of [true, false]) if (new Set(bs.filter(b => (b.front[1] < b.j0) === up).map(b => b.s)).size > 1) bad.push('two streets ' + r.j0); }
      for (const r of M.rows) if (r.i0 < r.d.i0 || r.i1 > r.d.i1 || r.i1 <= r.i0 || (r.ave ? r.j0 !== r.d.j1 : r.j0 < r.d.j0 + 4 || r.j1 > r.d.j1)) bad.push('extent ' + r.d.name + ' ' + r.sg);
      for (const d of M.districts) { const sq = M.squares.filter(s => s.d === d); if (sq.length !== 1 || sq[0].j0 !== d.j0) bad.push('square ' + d.name); }
      for (const b of M.blds) if (!b.gone && M.net.cells.has(ckey(Math.floor((b.i0 + b.i1) / 4) * 2, Math.floor((b.j0 + b.j1) / 4) * 2))) bad.push('lot on a road ' + b.c.n);
      return bad; })()"""
    rows = ev(pg, ROWS, ['error'])
    check('quarters: one class street a side of a segment, segments in their estate, a square at each head, no building on a road (%s)' % rows[:3], rows == [])
    check('quarters: every street from the west avenue has a zebra where it meets it', ev(pg, "M.rows.filter(r => r.axis === 'h' && !r.ave && r.i0 === r.d.i0).every(r => M.cross.some(c => c.mouth && c.row === r))"))
    check('quarters: two classes with the same name (a bad import) get a lot each', pg.evaluate("""(() => { const c = n => ({ n, chain: [{ n: 'R' }, { n }], external: '', kids: [], p: [] }), a = c('X_A'), b = c('X_A');
      const p = makeParcel({ name: 'root\\\\T' }, [a, b, c('X_B'), c('X_C')], 'T', 'city', true); return String(p.lots.get(a).at) !== String(p.lots.get(b).at); })()"""))
    check('quarters: a town of one family too big for one quarter is cut into quarters', pg.evaluate("""estatesOf({ name: 'root\\\\N' }, Array.from({ length: 500 }, (_, k) => ({ n: 'MSFT_NetAdapterX' + k, chain: [{ n: 'MSFT_NetAdapterX' + k }], external: '', kids: [], p: [] }))).length >= 3"""))
    # Kenney roads: one 2-tile road width on a 2-tile lattice. Estates' edges are even; a town's plate is one sidewalk tile
    # outside its ring road, so its edges are odd. A band is 2 deep of lots over a 2-wide street; the bottom row's street is
    # the avenue below its estate.
    ROADS = """[M.districts.every(d => [d.i0, d.j0, d.i1, d.j1].every(v => v % 2 === 0)) && M.towns.every(t => [t.i0, t.j0, t.i1, t.j1].every(v => Math.abs(v % 2) === 1)),
      M.rows.filter(r => r.axis === 'h' && !r.ave).every(r => (r.j0 - r.d.j0 - 4) % 6 === 0),
      M.districts.every(d => !M.rows.some(r => r.d === d && !r.ave && r.j0 + 2 > d.j1) && M.blds.filter(b => b.d === d && d.segs[b.sg].ave).every(b => Math.abs(b.front[1] - (d.j1 + 1)) < .01)),
      M.towns.every(t => { const by = new Map(); for (const d of t.estates) by.set(d.j0, [...(by.get(d.j0) || []), d.j1]); return [...by.values()].every(l => new Set(l).size === 1); }),
      M.towns.filter(t => t.campus).every(t => { const mi = Math.round((t.i0 + t.i1) / 2), mj = Math.round((t.j0 + t.j1) / 2); return M.roads.filter(r => r.a === t || r.b === t).every(r => [r.pts[0], r.pts[r.pts.length - 1]].filter(p => p[0] >= t.i0 && p[0] <= t.i1 && p[1] >= t.j0 && p[1] <= t.j1).every(p => Math.abs(p[0] - mi) <= 2 || Math.abs(p[1] - mj) <= 2)); })]"""
    roads = ev(pg, ROADS, [False] * 5)
    check('roads: every estate edge on the 2-tile lattice, every town plate one rim tile outside it', roads[0])
    check('roads: streets every 6 tiles (a pair of lot rows between)', roads[1])
    check('roads: the bottom row faces the avenue below, with no street of its own', roads[2])
    check('roads: estates in a shelf share its depth', roads[3])
    check('roads: every road into the campus comes in at the middle of a side (none on this city)', roads[4])
    # Every road cell (a 2 x 2 block on the lattice) is one of Kenney's pieces, and no two roads lie side by side (no 2 x 2 block
    # of road cells), on this city and on 20 generated regions (towns of one estate, shelves of mixed depths, odd sizes).
    STRESS = """(seed => { let s = seed; const r = () => (s = (s * 1103515245 + 12345) >>> 0) / 4294967296, ns = [];
      for (let t = 0; t < 14; t++) { const n = 1 + Math.floor(r() ** 3 * 900), cls = [];
        for (let k = 0; k < n; k++) cls.push({ n: ['Win32_', 'CIM_', 'MSFT_', 'Vnd' + t + '_'][k % 4] + ['Disk', 'Net', 'Proc', 'Svc', 'Usr'][k % 5] + 'Thing' + k, p: [], m: [], c: Math.floor(r() * 50) });
        ns.push({ name: t ? 'root\\\\ns' + t : 'root\\\\cimv2', classes: cls }); }
      const data = normalize({ format: 'cimcity/1', namespaces: ns }), d0 = D; D = data; try { return buildModel(data); } finally { D = d0; } })"""
    # ... and every road cell can be reached from every other (one network: a vehicle always has a way on the roads).
    NET = "(m => !!m.net && m.net.bad.length === 0 && m.net.parts === 1 && [...m.net.cells.values()].every(c => ['straight', 'bend', 'T', 'cross', 'end'].includes(c.piece)))"
    check('roads: every road cell is a Kenney piece, none side by side', pg.evaluate(NET + "(M)"))
    check('roads: the same on 20 generated regions', pg.evaluate(f"[...Array(20).keys()].every(k => {NET}({STRESS}(k + 1)))"))
    # Drawn as City Kit Roads pieces: no yellow avenue dashes, white centre dashes on straights only, a street with no
    # buildings yet is no road (park, no junction into it), and a hot row is drawn hot in traffic.
    check('roads: drawn from the pieces, dashes on straights (and wide bends) only', pg.evaluate("!('avenue' in TM) && !!M.roadPaint && M.roadPaint.every(o => !o.dash || o.c.piece === 'straight' || o.c.wide) && M.roadPaint.some(o => o.dash)"))
    check('roads: a street with no buildings yet, and a park face, are painted park', ev(pg, "M.rows.filter(roadless).every(r => M.lc.some(o => o.strip && o.row === r)) && M.districts.every(d => d.faces.every(f => f.kind !== 'park' || f.lots.every(l => M.lc.some(o => o.park && o.at[0] === d.i0 + l.at[0] && o.at[1] === d.j0 + l.at[1]))))"))
    NOROAD = "M.rows.filter(roadless).every(r => ![...M.net.cells.values()].some(c => c.row === r))"
    check('roads: a street with no buildings yet is no road', ev(pg, NOROAD))
    # #48 (spec 7): wide bends. Every town's 4 ring-road corners and every pocket collector corner are a radius-3 arc over three
    # cells (wide: the arc's centre), no building stands on the annulus (2 to 4 from the centre, in its quarter), and a drive round
    # a ring corner keeps to it: its points in the corner's cells are on the annulus, 3 of them on the arc.
    WIDE = """(m => { const o = { ring: [], col: [], over: [], n: 0, other: 0 }, cs = m.net.cells, at = (i, j) => cs.get(ckey(i, j)), C = [];
      for (const t of m.towns) for (const [i, j] of [[t.i0 + 1, t.j0 + 1], [t.i1 - 3, t.j0 + 1], [t.i0 + 1, t.j1 - 3], [t.i1 - 3, t.j1 - 3]]) { C.push(i + ',' + j); if (!(at(i, j) && at(i, j).wide)) o.ring.push(t.name + ' ' + i + ',' + j); }
      for (const d of m.districts) for (const s of d.segs.filter(s => s.kind === 'collector' && s.axis === 'v')) { const i = d.i0 + s.i0, j = d.j0 + s.j0; C.push(i + ',' + j); if (!(at(i, j) && at(i, j).wide)) o.col.push(d.name + ' ' + i + ',' + j); }
      for (const c of cs.values()) if (c.wide && c.piece === 'bend') { o.n++; if (!C.includes(c.i + ',' + c.j)) o.other++;
        const { cx, cy } = c.wide, sx = Math.sign(c.i + 1 - cx), sy = Math.sign(c.j + 1 - cy), on = ([x, y]) => (x - cx) * sx >= 0 && (y - cy) * sy >= 0 && Math.hypot(x - cx, y - cy) >= 2 && Math.hypot(x - cx, y - cy) <= 4;
        for (const b of m.blds) if (!b.gone && [[b.i0, b.j0], [b.i1, b.j0], [b.i1, b.j1], [b.i0, b.j1]].some(on)) o.over.push(b.c.n);
        for (const t of m.trees) if (!t.park && on([t.i, t.j])) o.over.push((t.lamp ? 'lamp ' : 'tree ') + t.i + ',' + t.j);
        const di = c.i < cx ? cx - 2 : cx, dj = c.j < cy ? cy - 2 : cy;   // a street with no buildings yet (park) is not D
        if (m.rows.some(r => roadless(r) && (([a, b, e, f]) => di >= a && di < e && dj >= b && dj < f)(cellsOf(r)))) o.over.push('strip ' + di + ',' + dj); }
      for (const b of m.bridges || []) if (at(b.i, b.j) && at(b.i, b.j).wide) o.over.push('bridge ' + b.i + ',' + b.j);
      return o; })"""
    wide = ev(pg, WIDE + '(M)', {})
    print('  wide bends:', wide)
    check('bends: every ring-road corner is a wide bend, no building, tree, lamp or park strip on its annulus (%s)' % wide, wide.get('n', 0) > 0 and wide.get('ring') == [] and wide.get('over') == [])
    check('bends: the park inside a wide bend is a quarter disc, off its road', ev(pg, "[...M.net.cells.values()].filter(c => c.wide && c.piece === 'bend').every(c => { const { cx, cy } = c.wide, at = [c.i < cx ? cx - 2 : cx, c.j < cy ? cy - 2 : cy]; return M.lc.filter(o => o.park && o.at[0] === at[0] && o.at[1] === at[1]).every(o => o.cv.length === 10); }) && M.lc.some(o => o.park && o.cv.length === 10)"))
    DRIVE = """(() => { const bad = [];
      for (const t of M.towns) for (const [i, j] of [[t.i0 + 1, t.j0 + 1], [t.i1 - 3, t.j0 + 1], [t.i0 + 1, t.j1 - 3], [t.i1 - 3, t.j1 - 3]]) { const c = M.net.cells.get(ckey(i, j));
        if (!c || !c.wide) { bad.push('not wide ' + i + ',' + j); continue; }
        const [a, b] = ARMS[c.rot], [e, f] = ARMS[(c.rot + 1) % 4], { cx, cy } = c.wide, mine = [ckey(i, j), ckey(i + a, j + b), ckey(i + e, j + f)], r = q => Math.hypot(q[0] - cx, q[1] - cy);
        const p = drive([i + 2 * a + 1, j + 2 * b + 1], [i + 2 * e + 1, j + 2 * f + 1]), inC = p.filter(q => mine.includes(ckey(Math.floor(q[0] / 2) * 2, Math.floor(q[1] / 2) * 2)));
        if (!inC.every(q => r(q) >= 2 - 1e-9 && r(q) <= 4 + 1e-9) || inC.filter(q => Math.abs(r(q) - 3) < 1e-9).length !== 3) bad.push(t.name + ' ' + i + ',' + j + ' ' + JSON.stringify(p)); }
      return bad; })()"""
    check('bends: no bridge on a wide bend, on 20 generated regions', ev(pg, f"[...Array(20).keys()].every(k => (m => m.bridges.every(b => !(m.net.cells.get(ckey(b.i, b.j)) || {{}}).wide))({STRESS}(k + 1)))"))
    DRY = "(m => { const rail = m.railC, rv = new Set(m.river ? m.river.cells : []); return [...m.net.cells.values()].filter(c => c.wide && c.piece === 'bend').every(c => { const { cx, cy } = c.wide, i = c.i < cx ? cx - 2 : cx, j = c.j < cy ? cy - 2 : cy, k = ckey(i, j); return !rv.has(k) && !rail.has(k) && !m.hills.some(h => Math.hypot(h.i - i - 1, h.j - j - 1) < h.r * 1.32 + 1.42); }); })"
    check('bends: no wide bend round the river, the rail or a hill, on 20 generated regions', ev(pg, f"[...Array(20).keys()].every(k => {DRY}({STRESS}(k + 1)))"))
    # traffic: a hot row on a wide bend's arm draws the arc hot; a drive starting in a wide corner starts on its arc
    check('bends: a hot arm of a wide bend draws its arc hot', ev(pg, "(() => { const c = [...M.net.cells.values()].find(c => c.wide && c.piece === 'bend'), A = c.wide.arms[0], was = A.row; A.row = { hot: true }; try { return roadHot(M.roadPaint.find(o => o.c === c)) === true; } finally { A.row = was; } })()"))
    check('bends: a drive from a wide corner\'s cell starts on its arc', ev(pg, "(() => { const c = [...M.net.cells.values()].find(c => c.wide && c.piece === 'bend'), A = c.wide.arms[0], p = drive([c.i + 1, c.j + 1], [A.i + 2 * (A.i - c.i) + 1, A.j + 2 * (A.j - c.j) + 1]); return p.length > 2 && p.slice(1, -1).every(q => { const r = Math.hypot(q[0] - c.wide.cx, q[1] - c.wide.cy); return r >= 2 - 1e-9 && r <= 4 + 1e-9; }); })()"))
    check("bends: a route's gate (the ring's corner) is on its arc", ev(pg, "M.towns.every(t => { const g = gateOf(t), c = M.net.cells.get(ckey(Math.floor(g[0] / 2) * 2, Math.floor(g[1] / 2) * 2)); return c && c.wide && Math.abs(Math.hypot(g[0] - c.wide.cx, g[1] - c.wide.cy) - 3) < 1e-9; })"))
    dr = ev(pg, DRIVE, ['error'])
    check('bends: a drive round a ring corner keeps to the annulus, on the arc (%s)' % dr[:2], dr == [])
    # Everything that drives keeps to the roads: every point of the cab's ride, a crew's trip, a van's and the directions' route
    # is on a road cell (or a depot's pad), and vehicles keep to the right-hand lane of a 2-wide road.
    check('roads: every trip and route point is on a road, and the lane is half a tile', pg.evaluate("""(() => { const t = ([x, y]) => [(x / W + y / H) / 2, (y / H - x / W) / 2];
      const on = ([i, j]) => M.net.cells.has(ckey(Math.floor((i + 1e-6) / 2) * 2, Math.floor((j + 1e-6) / 2) * 2)) || M.net.cells.has(ckey(Math.floor((i - 1e-6) / 2) * 2, Math.floor((j - 1e-6) / 2) * 2)) || [...M.yards, M.rank].some(y => i >= y.i0 - 1 && i <= y.i1 + 1 && j >= y.j0 - 1 && j <= y.j1 + 1);
      const bs = M.blds.filter(b => !b.gone && b.c.chain.length > 1);
      const along = pts => pts.flatMap((p, k) => { if (!k) return [p]; const q = pts[k - 1], n = Math.max(1, Math.ceil(Math.hypot(p[0] - q[0], p[1] - q[1]))); return Array.from({ length: n }, (_, s) => [q[0] + (p[0] - q[0]) * (s + 1) / n, q[1] + (p[1] - q[1]) * (s + 1) / n]); });
      return LANE === .5 && bs.every(b => along(cabPlan(b).pts.map(t)).every(on) && along(crewPath(b).map(t)).every(on) && along(routePoints(routeStops(b))).every(on) && along(vanPath(b).slice(1).map(t)).every(on)); })()"""))
    check('route: every step of a route is a point on its line', pg.evaluate("(() => { const on = (q, a, c) => Math.abs((c[0] - a[0]) * (q[1] - a[1]) - (c[1] - a[1]) * (q[0] - a[0])) < 1e-6 && q[0] >= Math.min(a[0], c[0]) - 1e-6 && q[0] <= Math.max(a[0], c[0]) + 1e-6 && q[1] >= Math.min(a[1], c[1]) - 1e-6 && q[1] <= Math.max(a[1], c[1]) + 1e-6; return M.blds.filter(b => !b.gone && routeStops(b).length >= 1).every(b => { const st = routeStops(b), pts = routePoints(st); return routeSteps(b, st, pts).every(s => pts.some((p, k) => on(s.at, p, pts[k + 1] || p))); }); })()"))
    # Were a road ever cut, a drive still keeps to the roads (ends at the nearest road it can reach) and says so; it never draws a
    # line across the map. The cut here is made by hand, for the test.
    check('roads: with a road cut, a drive still keeps to the roads and reports it', ev(pg, """(() => {
      const b = M.blds.find(b => !b.d.segs[b.sg].ave), k = ckey(Math.floor(b.front[0] / 2) * 2, Math.floor(b.front[1] / 2) * 2), cut = M.net.cells.get(k), said = [], ce = console.error;
      console.error = (...a) => said.push(a.join(' ')); M.net.cells.delete(k);
      try { const p = drive(M.yard.road.pts[M.yard.road.pts.length - 1], b.front);
        const on = ([i, j]) => M.net.cells.has(ckey(Math.floor((i + 1e-6) / 2) * 2, Math.floor((j + 1e-6) / 2) * 2)) || M.net.cells.has(ckey(Math.floor((i - 1e-6) / 2) * 2, Math.floor((j - 1e-6) / 2) * 2)) || [...M.yards, M.rank].some(y => i >= y.i0 - 1 && i <= y.i1 + 1 && j >= y.j0 - 1 && j <= y.j1 + 1);
        const along = pts => pts.flatMap((p, n) => { if (!n) return [p]; const q = pts[n - 1], m = Math.max(1, Math.ceil(Math.hypot(p[0] - q[0], p[1] - q[1]))); return Array.from({ length: m }, (_, s) => [q[0] + (p[0] - q[0]) * (s + 1) / m, q[1] + (p[1] - q[1]) * (s + 1) / m]); });
        return along(p).every(on) && said.length === 1; } finally { M.net.cells.set(k, cut); console.error = ce; } })()"""))
    check('roads: a hot row is drawn hot in traffic, the avenue too when it is a bottom row street', ev(pg, "M.rows.filter(r => r.ave || r.fixed || (r.d.rowN && r.d.rowN[r.sg])).every(r => M.roadPaint.some(o => o.c.row === r))"))
    check('quarters: one landmark rule (ties to the first name), the same in the layout and the flag', pg.evaluate("landmarkOf([{ n: 'B', kids: [1] }, { n: 'A', kids: [1] }]).n === 'A'") and pg.evaluate("M.districts.every(d => { const bs = M.blds.filter(b => b.d === d && !b.gone); return bs.length < 6 || bs.find(b => b.lm).c === landmarkOf(bs.map(b => b.c)); })"))
    check('quarters: a crossing knows its row, and one whose street has no buildings yet is drawn as park (no zebra)', ev(pg, "M.lc.filter(o => o.zebra).every(o => o.row && M.rows.includes(o.row) && (!roadless(o.row) || M.lc.some(x => x.strip && x.row === o.row)))"))
    check('see-through: selecting a building behind others fades just those in front (painted later, outlines overlapping); deselecting restores them', pg.evaluate("""(() => { const b = M.blds.filter(b => !b.gone).map(b => [b, inFrontOf(b).size]).sort((x, y) => y[1] - x[1])[0][0];
      selectBuilding(b); const f = M.front, ok = f && f.size > 0 && [...f].every(x => M.items.indexOf(x.it) > M.items.indexOf(b.it)) && !f.has(b) && overlap(silhouette(b), silhouette([...f][0]));
      sel = null; markSel(null); return ok && M.front === null; })()"""))
    # A point inside the selected building's outline, under a faded building in front of it, picks the selected building: what
    # shows through is what a click gets. Where only a faded building is, the click still finds it.
    check('see-through: a click goes through the faded buildings to the one behind, and still finds a faded one with nothing behind it', pg.evaluate("""(() => {
      const ins = (p, x, y) => { let n = false; for (let i = 0, j = p.length - 1; i < p.length; j = i++) if ((p[i][1] > y) !== (p[j][1] > y) && x < (p[j][0] - p[i][0]) * (y - p[i][1]) / (p[j][1] - p[i][1]) + p[i][0]) n = !n; return n; };
      const b = M.blds.filter(b => !b.gone).map(b => [b, inFrontOf(b).size]).sort((x, y) => y[1] - x[1])[0][0]; selectBuilding(b);
      const s = silhouette(b), xs = s.map(p => p[0]), ys = s.map(p => p[1]), pts = [];
      for (let x = Math.min(...xs); x <= Math.max(...xs); x += 2) for (let y = Math.min(...ys); y <= Math.max(...ys); y += 2) if (ins(s, x, y)) pts.push([x, y]);
      const under = pts.filter(([x, y]) => [...M.front].some(f => ins(silhouette(f), x, y)));
      const f = [...M.front].find(f => { const c = silhouette(f).reduce((a, p) => [a[0] + p[0] / 6, a[1] + p[1] / 6], [0, 0]); return !ins(s, ...c) && hitBld(...c) === f; });
      const ok = under.length > 0 && under.every(([x, y]) => hitBld(x, y) === b) && !!f;
      sel = null; markSel(null); return ok; })()"""))
    # The yard's and the rank's roads are part of the network, and every cell is painted once (a shared stretch has one set of dashes).
    check('roads: the depot roads are network cells, each cell painted once', pg.evaluate("[M.yardRoad, M.rank.road].every(r => [...routeCells(r.pts, [r.a, r.b])].every(k => M.net.cells.has(k))) && new Set(M.roadPaint.map(o => ckey(o.c.i, o.c.j))).size === M.roadPaint.length"))
    check('cab: a taxi rank on open ground, clear of every town and the yard, with a road of its own', pg.evaluate("""(r => r && r.road && r.road.pts.length > 1 && [...M.towns, M.yard].every(o => r.i0 >= o.i1 || r.i1 <= o.i0 || r.j0 >= o.j1 || r.j1 <= o.j0) && M.items.some(o => o.rank))(M.rank)"""))
    CAB = """(() => { const b = M.blds.find(b => b.c.n === 'Win32_Processor'), p = cabPlan(b), st = routeStops(b), eq = (u, v) => Math.abs(u[0] - v[0]) < .01 && Math.abs(u[1] - v[1]) < .01;
      const r = M.rank.road.pts, gate = r[r.length - 1];
      return p.at.length === st.length && p.at.every((k, n) => eq(p.pts[k], P(...st[n].front)) && (!n || k > p.at[n - 1])) && eq(p.pts[0], P(...gate)) && p.at[p.at.length - 1] === p.pts.length - 1; })()"""
    check('cab: it drives from the rank to the first stop (the ultimate parent), then through every stop in order, ending at the class', pg.evaluate(CAB))
    # A trip into town keeps to the roads: no leg runs along a town's outer edge (the sidewalk rim by the grass).
    check('cab and crews: no leg of a trip runs along the edge of a town', pg.evaluate("""(() => {
      const t = ([x, y]) => [(x / W + y / H) / 2, (y / H - x / W) / 2], e = (u, v) => Math.abs(u - v) < .01;
      const edge = (a, b) => M.towns.some(T => [[0, T.i0], [0, T.i1], [1, T.j0], [1, T.j1]].some(([c, v]) => e(a[c], v) && e(b[c], v) && !e(a[1 - c], b[1 - c]) &&
        Math.max(a[1 - c], b[1 - c]) > [T.i0, T.j0][1 - c] + .01 && Math.min(a[1 - c], b[1 - c]) < [T.i1, T.j1][1 - c] - .01));
      const wd = [...M.net.cells.values()].filter(c => c.wide).map(c => c.wide), arc = (a, b) => wd.some(w => [a, b].every(p => Math.hypot(p[0] - w.cx, p[1] - w.cy) <= 4 + .01 && Math.hypot(p[0] - w.cx, p[1] - w.cy) >= 2 - .01));
      const bad = pts => pts.map(t).some((p, k, q) => k && (edge(q[k - 1], p) || !e(p[0], q[k - 1][0]) && !e(p[1], q[k - 1][1]) && !arc(q[k - 1], p)));   // nor across a town (but round a wide bend)
      return !M.blds.filter(b => !b.gone && b.c.chain.length > 1).some(b => bad(cabPlan(b).pts) || bad(crewPath(b))); })()"""))
    CTL = """(() => { const b = M.blds.find(b => b.c.n === 'Win32_Processor'); showRoute(b); const out = [!!side.querySelector('#cab [data-act=cab]')];
      callCab(sel); out.push(!!cab && !side.querySelector('#cab [data-act^="cab-"], #cab input') && !!cab.el.querySelector('.beam'));
      if (cab.an) { cab.an.onfinish = null; cab.an.cancel(); } cab.k = cab.at[0]; cabLeg();
      out.push(cab.next === 1 && cab.cur === routeStops(b)[0] && side.querySelector('ol.dir li.here') !== null);
      clearRoute(); out.push(cab === null && !side.querySelector('ol.dir li.here'));
      home(); anim++; setVB(); return out; })()"""   # anim++: stop the view the cab set flying, so the scenes after start still
    check('cab: call (no controls, headlights on), a stop lights its line, closing the directions ends the ride', pg.evaluate(CTL) == [True] * 4)
    check('quarters: neighbourhood names never end in Close or Square', pg.evaluate("LOTS.every(n => !/ (Close|Square)$/.test(n))"))
    # The landmark (X_Long0, the one with a kid) is on the 40-class street, so that street comes before the bigger 50-class one.
    LONG = """(() => { const c = (n, base) => ({ n, chain: [{ n: 'R' }, { n: 'M' }, { n: base }, { n }], external: '', kids: [], p: [] });
      const ls = Array.from({ length: 40 }, (_, k) => c('X_Long' + k, 'X_Base')); ls[0].kids = [1];
      const p = makeParcel({ name: 'root\\\\T' }, [...ls, ...Array.from({ length: 50 }, (_, k) => c('X_Aa' + k, 'X_Abase')), ...Array.from({ length: 5 }, (_, k) => c('X_Ab' + k, 'X_B' + k))], 'T', 'city', true);
      const p2 = makeParcel({ name: 'root\\\\T' }, Array.from({ length: 12 }, (_, k) => c('X_Ab' + k, 'X_B' + k)), 'T', 'city', true);
      const ok = q => { const seen = new Set(); for (const { at: [i, j] } of [...q.lots.values(), ...q.spareLots]) { const k = i + ',' + j; if (seen.has(k) || i % 2 || j % 2 || j < 6 || i % (2 * q.bw + 2) >= 2 * q.bw || i >= q.w || j + 2 > q.d) return false; seen.add(k); } return true; };
      const mine = p.faces.filter(f => f.kind === 'house' && f.s.base === 'X_Base');
      return [mine.length >= 2 && ls.every(x => mine.some(f => f.lots.includes(p.lots.get(x)))) && mine.every(f => f.lots.every(l => [...p.lots].every(([x, v]) => v !== l || streetOf(x) === 'X_Base'))),
        p.faces[0].kind === 'house' && p.faces[0].s.base === 'X_Base' && p.faces[0].lots.includes(p.lots.get(ls[0])), ok(p), ok(p2), p.spare >= 3]; })()"""
    long = ev(pg, LONG, [False])
    check('quarters: a long street takes faces of its own, the landmark\'s street first, every lot once and on the grid (%s)' % long, all(long))
    # lamps and labels, on the sample city here and on a city with a pocket town (PM) below: the collector's lamps are on both curbs
    LAMPS = [
        ('quarters: every lamp stands on a curb beside a road, never on one', "M.trees.some(t => t.lamp) && M.trees.filter(t => t.lamp).every(t => { const on = (i, j) => M.net.cells.has(ckey(Math.floor(i / 2) * 2, Math.floor(j / 2) * 2)); return !on(t.i, t.j) && [[.3, 0], [-.3, 0], [0, .3], [0, -.3]].some(([a, b]) => on(t.i + a, t.j + b)); })"),
        ('quarters: crossroads and Ts have a lamp at every block corner', "(() => { const cs = [...M.net.cells.values()].filter(c => (c.piece === 'cross' || c.piece === 'T') && M.districts.some(d => c.i > d.i0 && c.i < d.i1 && c.j > d.j0 && c.j < d.j1)); return cs.length > 0 && cs.every(c => [0, 1, 2, 3].every(k => !(c.arms[k] && c.arms[(k + 1) % 4]) || M.trees.some(t => t.lamp && Math.abs(t.i - (c.i + 1 + [1.08, -1.08, -1.08, 1.08][k])) < .15 && Math.abs(t.j - (c.j + 1 + [1.08, 1.08, -1.08, -1.08][k])) < .15))); })()"),
        ('quarters: street lamps take the upper curb in even blocks, the lower in odd', "(() => { let n = 0; const ok = M.rows.every(r => { if (r.axis !== 'h' || r.ave || r.kind === 'collector') return true; const d = r.d; return M.trees.filter(t => t.lamp && Number.isInteger(t.i) && (t.i - cellsOf(r)[0] - 2) % 4 === 0 && t.i >= r.i0 && t.i <= r.i1 && (Math.abs(t.j - (r.j0 - .08)) < .01 || Math.abs(t.j - (r.j1 + .08)) < .01)).every(t => { n++; return Math.abs(t.j - (Math.floor((t.i - d.i0) / (2 * d.bw + 2)) % 2 ? r.j1 + .08 : r.j0 - .08)) < .01; }); }); return n > 0 && ok; })()"),
        ('quarters: no lamp stands within .3 of a shrub or planter, or inside a building', "M.trees.some(t => t.lamp) && M.trees.filter(t => t.lamp).every(l => !M.trees.some(t => t.shrub && Math.hypot(t.i - l.i, t.j - l.j) < .3) && !M.blds.some(b => l.i > b.i0 && l.i < b.i1 && l.j > b.j0 && l.j < b.j1))"),
        ('labels: no street name is cut short; every line fits its row', "M.labels.length > 0 && M.labels.every(l => l.lines.every(t => !t.endsWith('…')) && l.lines.join('').length >= 3) && M.labels.every(l => { const r = M.rows.find(r => r.d === l.d && r.sg === l.sg); return r && l.lines.every(t => t.length * .228 * l.fs / 8.5 <= (l.v ? r.j1 - r.j0 : 2 * l.d.bw)); })")]
    for n, e in LAMPS: check(n, ev(pg, e))
    # the Nature Kit's ground props, the industrial yards and the wider pool of models (#59, #60, #62), once the art's list is in
    pg.wait_for_function('!!ART', timeout=15000)
    NATURE = [
        ('ground: flowers, tufts and rocks lie on open ground and in parks, never on a road, a lot, the river, the rail or the beach', "M.props.length > 0 && M.props.every(p => !M.net.cells.has(ckey(Math.floor(p.i / 2) * 2, Math.floor(p.j / 2) * 2)) && !M.wet.has(ckey(Math.floor(p.i / 2) * 2, Math.floor(p.j / 2) * 2)) && p.j < M.coast(p.i) - 2 && !M.blds.some(b => p.i > b.i0 && p.i < b.i1 && p.j > b.j0 && p.j < b.j1))"),
        ('yards: tanks, towers and containers stand only in the park lots of an industrial estate or the port', "M.trees.some(t => t.ind) && M.trees.filter(t => t.ind).every(t => ['industrial', 'port'].includes((M.districts.find(d => t.i > d.i0 && t.i < d.i1 && t.j > d.j0 && t.j < d.j1) || {}).kind))"),
        ('art: forty industrial buildings of one height and no count use at least 8 models', "!!ART && new Set(((c, fl) => { const d = M.districts.find(d => d.kind === 'industrial'); return Array.from({ length: 40 }, (_, k) => artFor({ d, fl, h: fl * FL, i0: 0, i1: 1, z: 'vend', c: { n: 'Fixture_Class' + k, c } })); })(-1, 3).map(a => a.s)).size >= 8"),
        ('art: counted industrial buildings still get taller models when busier, from at least 6', "!!ART && (f => { const lo = f(5, 2), hi = f(500, 5), mean = l => l.reduce((n, a) => n + a.s[6], 0) / l.length; return new Set(hi.map(a => a.s)).size >= 6 && mean(hi) > mean(lo) + 3; })((c, fl) => { const d = M.districts.find(d => d.kind === 'industrial'); return Array.from({ length: 40 }, (_, k) => artFor({ d, fl, h: fl * FL, i0: 0, i1: 1, z: 'vend', c: { n: 'Fixture_Class' + k, c } })); })"),
        ('art: the same class always gets the same model', "!!ART && (f => f(-1, 3).every((a, k) => a.s === f(-1, 3)[k].s))((c, fl) => { const d = M.districts.find(d => d.kind === 'industrial'); return Array.from({ length: 40 }, (_, k) => artFor({ d, fl, h: fl * FL, i0: 0, i1: 1, z: 'vend', c: { n: 'Fixture_Class' + k, c } })); })")]
    for n, e in NATURE: check(n, ev(pg, e))
    # the rail's stations and train, the port's piers and the boats (#70, #71): where each may stand, on a model m
    # FURN: the rail's furniture (kind post). Each crossing tile has two barricades and two signs in its own cell, each .4 or
    # more from the middle of the track; a line between two places has a buffer stop at each end of its path and a loop none; a
    # signal stands within .5 of a straight track cell's middle line, off every road and platform.
    FURN = """(m => { const P = m.art.filter(a => a.kind === 'post'), ev = v => Math.floor(v / 2) * 2, X = m.rails.flatMap(L => L.tiles.filter(t => t.n[0] === 'x').map(t => [t, +t.n.slice(-1)]));
      return P.every(a => ART['rail-day'][a.n] && ART['rail-night'][a.n]) && X.every(([t, d]) => { const q = P.filter(a => Math.abs(a.i - t.i) < 1 && Math.abs(a.j - t.j) < 1 && (a.n === 'xsign' || a.n === 'gate-' + d)); return q.length === 4 && q.filter(a => a.n === 'xsign').length === 2 && q.every(a => Math.abs(d ? a.i - t.i : a.j - t.j) >= .4); }) &&
        P.filter(a => a.n === 'xsign' || a.n.startsWith('gate-')).length === 4 * X.length &&
        m.rails.every(L => { const e = [L.path[0], L.path[L.path.length - 1]], b = P.filter(a => a.n.startsWith('buffer-') && e.some(p => Math.hypot(a.i - p[0], a.j - p[1]) < .1)); return L.loop ? true : b.length === 2; }) && P.filter(a => a.n.startsWith('buffer-')).length === 2 * m.rails.filter(L => !L.loop).length &&
        P.filter(a => a.n === 'signal').every(a => m.railC.has(ckey(ev(a.i), ev(a.j))) && !m.net.cells.has(ckey(ev(a.i), ev(a.j))) && ![...m.stations, ...m.goods].some(o => a.i > o.r[0] && a.i < o.r[2] && a.j > o.r[1] && a.j < o.r[3])); })"""
    # EDGES: what lies round a town (townEdges). A lot is a 2 x 2 cell of open ground: no road, track, river or hill on it, short
    # of the beach, in no town or depot, off every platform, yard, pier and other lot, with no wild tree or ground prop left on
    # it. Its scene suits a town near it: a field by a suburb, rough ground by an industrial town or a port, sand by a port, a
    # park by a city. No hedge, signpost or tree of the edge stands on a road, a track, the river, a platform or a lot.
    EDGES = """(m => { const ev = v => Math.floor(v / 2) * 2, ov = (a, b) => a[0] < b[2] && a[2] > b[0] && a[1] < b[3] && a[3] > b[1], E = m.art.filter(a => a.kit === 'edge'), L = E.filter(a => a.kind === 'lot'),
        sites = [...m.towns, m.yard, m.rank].map(T => [T.i0, T.j0, T.i1, T.j1]), plats = [...m.stations, ...m.goods].map(o => o.r), by = { field: ['suburb'], waste: ['industrial', 'port'], dune: ['port'], park: ['city'], home: ['city', 'suburb'] },
        off = (i, j) => { const k = ckey(ev(i), ev(j)); return !m.net.cells.has(k) && !m.wet.has(k) && !plats.some(r => i > r[0] && i < r[2] && j > r[1] && j < r[3]); };
      return L.length === m.lots.length && E.every(a => ART['edge-day'][a.n] && ART['edge-night'][a.n] && ART_BB[a.kind]) && L.every((a, n) => { const r = m.lots[n], k = ckey(r[0], r[1]), kind = a.n.split('-')[0];
          return r[0] === a.i - 1 && r[1] === a.j - 1 && r[0] % 2 === 0 && r[1] % 2 === 0 && !m.net.cells.has(k) && !m.wet.has(k) && !terrainAt(m, k) && r[3] < m.coast(a.i) - 1.5 && !sites.some(T => ov(r, T)) && !plats.some(o => ov(r, o)) &&
            !m.lots.some((o, q) => q !== n && ov(r, o)) && !m.trees.some(t => t.wild && t.i > r[0] && t.i < r[2] && t.j > r[1] && t.j < r[3]) && !m.props.some(t => t.i > r[0] && t.i < r[2] && t.j > r[1] && t.j < r[3]) &&
            (!by[kind] || m.towns.some(T => by[kind].includes(T.kind) && Math.max(T.i0 - r[2], r[0] - T.i1, T.j0 - r[3], r[1] - T.j1) <= (kind === 'dune' ? 12 : kind === 'home' ? 10 : 8))); }) &&
        E.filter(a => a.kind !== 'lot').every(a => off(a.i, a.j) && !m.lots.some(o => a.i > o[0] && a.i < o[2] && a.j > o[1] && a.j < o[3])) && m.trees.filter(t => t.edge).every(t => t.wild && off(t.i, t.j)); })"""
    # STATIONS: a platform, or a freight line's goods yard, beside its line's track and off every track, no part of it on a road
    # or on another platform or yard, and none in a town but a platform wholly in the square its line ends in. At most one
    # platform at each end of a passenger line, one more in the square a branch runs through (its via), and one on a loop; at most one yard at each end of a freight line. Each is the
    # sprite for the side its track is on.
    STATIONS = """(m => [...m.stations, ...m.goods].every(s => { const [a, c, e, d] = s.r, L = s.line, yard = m.goods.includes(s), q = s.sq, gap = p => Math.max(a - p[0], p[0] - e, c - p[1], p[1] - d), side = s.at[1] > s.j + .5 ? 0 : s.at[0] > s.i + .5 ? 1 : s.at[1] < s.j - .5 ? 2 : 3;
        return m.rails.includes(L) && yard === (L.kind === 'freight') && s.n === (yard ? 'goods-' : 'station-') + side && ART['rail-day'][s.n] && ART['rail-night'][s.n] && gap(s.at) < 1.2 && m.rails.every(R => R.cells.every(q => gap([q[0] + 1, q[1] + 1]) >= .7)) &&
          (q ? !yard && (L.sq.includes(q) || L.via && L.via.sq === q) && a >= q.i0 && e <= q.i1 && c >= q.j0 && d <= q.j0 + SQ : !m.towns.some(t => a < t.i1 && e > t.i0 && c < t.j1 && d > t.j0)) &&
          [[a, c], [e, c], [a, d], [e, d], [s.i, s.j]].every(([i, j]) => !m.net.cells.has(ckey(Math.floor(i / 2) * 2, Math.floor(j / 2) * 2))) && [...m.stations, ...m.goods].every(o => o === s || !(a < o.r[2] && e > o.r[0] && c < o.r[3] && d > o.r[1])); }) &&
      m.rails.every(L => m.stations.filter(s => s.line === L).length <= (L.kind === 'pass' ? (L.via ? 3 : 2) : L.loop ? 1 : 0) && m.goods.filter(s => s.line === L).length <= (L.kind === 'freight' ? 2 : 0)))"""
    # TRAIN: a train a line at most, its cars a wagon's length apart on the line's path, each in the sprite of its heading. A line
    # between two places has the same engine at each end, facing out: a passenger set's cab cars with that set's cars between, or
    # a diesel at each end of freight wagons, and no car of it stands on a road. A loop has one engine, in front: steam with coaches,
    # a boxcab with its cars, or a tram.
    TRAIN = """(m => m.trains.every(t => { const L = t.line, cs = t.cars, z = cs[cs.length - 1], mid = cs.slice(1, -1);
        return m.rails.includes(L) && m.trains.filter(o => o.line === L).length === 1 && cs.every((c, k) => { const at = pathAt(L, c.s); return c.run && Math.abs(c.s - t.s0 - CAR * (k + .5)) < 1e-9 && Math.abs(at.i - c.i) < 1e-9 && Math.abs(at.j - c.j) < 1e-9 && c.n === carName(c, at.h); }) &&
          (L.loop ? z.f === 1 && cs.slice(0, -1).every(c => c.f === 0) && (TRAMS.includes(z.base) ? cs.length === 1 : STEAM.includes(z.base) ? cs.length > 1 && cs.slice(0, -1).every(c => /^locomotive-passenger/.test(c.base)) : z.base === 'diesel-box-a' && cs.length > 1 && cs.slice(0, -1).every(c => /^diesel-box-[bc]$/.test(c.base)))
            : cs.length >= 2 && cs[0].base === z.base && cs[0].f === -1 && z.f === 1 && mid.every(c => c.f === 0) && cs.every(c => !m.net.cells.has(ckey(Math.floor(c.i / 2) * 2, Math.floor(c.j / 2) * 2))) &&
              (L.kind === 'pass' ? SETS.some(n => z.base === n + '-a' && mid.every(c => c.base === n + '-b' || c.base === n + '-c')) : DIESEL.includes(z.base) && mid.every(c => WAGONS.includes(c.base)))); }))"""
    # DOCKS: a pier only due south of a port (a port town, or a port estate) whose town is within DOCK_REACH of the sea, its foot on
    # the sand and its head over the water, clear of the river mouth; a moored boat beside a pier.
    DOCKS = """(m => { const mi = m.river ? m.river.pts[m.river.pts.length - 1][0] : 1e9;
      const ports = m.towns.filter(t => t.j1 >= m.coast((t.i0 + t.i1) / 2) - DOCK_REACH).flatMap(t => { const es = t.estates.filter(d => d.kind === 'port'); return es.length ? es.map(d => [d.i0, d.i1]) : t.kind === 'port' ? [[t.i0, t.i1]] : []; });
      return m.docks.every(d => { const c = m.coast(d.i); return ports.some(([a, e]) => d.i > a - 1 && d.i < e + 1) && d.j > c - 2.3 && d.j < c && d.j + d.len > c + 2 && Math.abs(d.i - mi) > MOUTH; }) &&
        m.boats.filter(b => b.moored).every(b => m.docks.some(d => Math.abs(Math.abs(b.i - d.i) - .95) < 1e-6 && b.j > d.j && b.j < d.j + d.len)); })"""
    # BOATS: every boat, moored or at sea, wholly on the water (its half length clear of the shore, so on no land and no bridge),
    # clear of the river mouth, and no two on top of each other; at least four at sea.
    BOATS = """(m => { const mi = m.river ? m.river.pts[m.river.pts.length - 1][0] : 1e9, sea = m.boats.filter(b => !b.moored);
      return sea.length >= 4 && m.boats.every(b => [-b.half, 0, b.half].every(o => b.j - b.half > m.coast(b.i + o)) && Math.abs(b.i - mi) > MOUTH - 1 && !m.bridges.some(g => b.i > g.i - 1 && b.i < g.i + 3 && b.j > g.j - 1 && b.j < g.j + 3)) &&
        sea.every(b => Math.abs(b.i - mi) > MOUTH + b.half && b.j - b.half > m.coast(b.i) + 2 && m.boats.every(o => o === b || Math.hypot(o.i - b.i, o.j - b.j) >= b.half + o.half)); })"""
    # TRACK: one of Kenney's track tiles on every cell of every line, a corner tile exactly where the line turns, and the train's
    # path along them, no two points the same, a loop's ending where it starts. No line in a depot, on another line or beside
    # one, or in a town, but a passenger line's end: along the lower half of a square of its town and straight out over the edge
    # avenue. Where a line is on a road cell, the road is a straight piece and the kit's bare rails go straight across it.
    TRACK = """(m => { const own = new Map(); m.rails.forEach((L, q) => L.cells.forEach(c => own.set(ckey(c[0], c[1]), q)));
      return own.size === m.rails.reduce((a, L) => a + L.cells.length, 0) && own.size === m.railC.size && m.rails.every((L, q) => { const n = L.cells.length, path = L.path, z = path[path.length - 1];
        return ['pass', 'freight', 'loop'].includes(L.kind) && L.loop === (L.kind === 'loop') && L.tiles.length === n && L.tiles.every((t, k) => { const [i, j] = L.cells[k], road = m.net.cells.get(ckey(i, j)), a = L.cells[L.loop ? (k + n - 1) % n : Math.max(0, k - 1)], b = L.cells[L.loop ? (k + 1) % n : Math.min(n - 1, k + 1)];
            return t.i === i + 1 && t.j === j + 1 && ART['rail-day'][t.n] && ART['rail-night'][t.n] && (t.n[0] === 'b') === (a[0] !== b[0] && a[1] !== b[1]) && Math.abs(a[0] - i) + Math.abs(a[1] - j) <= 2 && Math.abs(b[0] - i) + Math.abs(b[1] - j) <= 2 &&
              (road ? road.piece === 'straight' && !road.wide && t.n === 'xing-' + (1 - road.rot) : t.n[0] !== 'x') && ![...m.yards, m.rank].some(T => i < T.i1 && i + 2 > T.i0 && j < T.j1 && j + 2 > T.j0) &&
              m.towns.every(T => !(i < T.i1 && i + 2 > T.i0 && j < T.j1 && j + 2 > T.j0) || L.kind === 'pass' && L.sq.some((q, e) => q && q.town === T && j === q.j0 + 2 && (e ? n - 1 - k : k) < 6 && (road ? i === q.i0 - 2 || i === q.i1 : i >= q.i0 - 4 && i <= q.i1 + 2)) || L.via && L.via.town === T && j === L.via.sq.j0 + 2 && (road ? i === L.via.sq.i0 - 2 || i === L.via.sq.i1 : true)) &&
              [-2, 0, 2].every(u => [-2, 0, 2].every(v => { const o = own.get(ckey(i + u, j + v)); return o === undefined || o === q; })); }) &&
          path.slice(1).every((p, k) => Math.hypot(p[0] - path[k][0], p[1] - path[k][1]) > 1e-6) && path.every(p => L.tiles.some(t => Math.abs(p[0] - t.i) <= 1.001 && Math.abs(p[1] - t.j) <= 1.001)) &&
          (!L.loop || Math.hypot(z[0] - path[0][0], z[1] - path[0][1]) < 1e-6); }); })"""
    # ROUNDS: a boat at sea sails a square round from where it lies, every side of it on the water, clear of the shore and the piers.
    ROUNDS = """(m => m.boats.every(b => !b.route ? !b.run : b.run && !b.moored && b.route.length === 4 && b.route[0][0] === b.i && b.route[0][1] === b.j && b.route.every((p, k) => { const q = b.route[(k + 1) % 4];
      return (p[0] === q[0]) !== (p[1] === q[1]) && [0, .25, .5, .75].every(f => { const i = p[0] + (q[0] - p[0]) * f, j = p[1] + (q[1] - p[1]) * f; return j - b.half > m.coast(i) + 2 && !m.docks.some(d => Math.abs(d.i - i) < b.half + 1.5 && j - b.half < m.coast(d.i) + d.len); }); })))"""
    RAILPORT = [
        ('rail: a passenger line from a square in the centre to a square in the suburb, a freight line from the port to the industrial zone, and a branch from another square of the centre through the square of another town to a third', "M.rails[0].sq.every((q, k) => q && q.town === [M.rails[0].a, M.rails[0].b][k]) && JSON.stringify(M.rails.map(L => [L.kind, L.a.ns.name, L.b.ns.name])) === JSON.stringify([['pass', M.towns.find(t => t.kind === 'city').ns.name, M.towns.find(t => t.kind === 'suburb').ns.name], ['freight', M.towns.find(t => t.kind === 'port').ns.name, M.towns.find(t => t.kind === 'industrial').ns.name], ['pass', M.rails[0].a.ns.name, M.rails[2].b.ns.name]]) && (L => L.via && L.sq[0] && L.sq[0] !== M.rails[0].sq[0] && L.sq[0].town === L.a && ![L.a, L.b, M.rails[0].b].includes(L.via.town) && L.via.sq.town === L.via.town && M.towns.every(t => M.rails.some(R => R.a === t || R.b === t || R.via && R.via.town === t)))(M.rails[2])"),
        ('rail: Kenney\'s track on every cell of every line, a corner where it turns, bare rails straight across any road, and no line on or beside another', f"M.rails.every(L => L.tiles.length > 4) && M.rails.some(L => L.tiles.some(t => t.n[0] === 'x')) && {TRACK}(M)"),
        ('sea: boats at sea have a round to sail, every side of it on the water and clear of the piers', f"M.boats.some(b => b.route) && {ROUNDS}(M)"),
        ('rail: a station in the square at each end of the passenger line, three on the branch (each end and the square it runs through) and a goods yard at each end of the freight line, beside the track and never on one or on a road', f"M.stations.map(s => s.line.kind + (s.sq ? '+' : '')).join() === 'pass+,pass+,pass+,pass+,pass+' && M.stations.filter(s => s.line === M.rails[2]).map(s => s.sq.town).join() === [M.rails[2].a, M.rails[2].b, M.rails[2].via.town].join() && M.goods.length === 2 && {STATIONS}(M)"),
        ('rail: a square a line ends in has no shrub on the track or the platform', "M.trees.every(t => !t.shrub || !M.railC.has(ckey(Math.floor(t.i / 2) * 2, Math.floor(t.j / 2) * 2)) && !M.stations.some(s => t.i > s.r[0] && t.i < s.r[2] && t.j > s.r[1] && t.j < s.r[3]))"),
        ('rail: a train a line: a passenger set with a cab car at each end, freight with the same diesel at each end, and one engine in front on a loop', f"M.trains.length === 3 && {TRAIN}(M) && [...Array(20).keys()].some(k => {STRESS}(k + 1).rails.some(L => L.loop))"),
        ('port: the port town has piers on its shore, feet on the sand and heads over the water, with boats moored beside them', f"M.docks.length > 0 && M.docks.every(d => d.town.kind === 'port') && M.boats.some(b => b.moored) && {DOCKS}(M)"),
        ('sea: at least four boats at sea; no boat on land, on a bridge, in the river mouth or on another boat', f"{BOATS}(M)"),
        ('rail and port: every station, wagon, pier and boat is a painted item with a sprite by day and by night', "M.art.length > 0 && M.items.filter(o => o.a).length === M.art.length && M.art.every(a => ART[a.kit + '-day'][a.n] && ART[a.kit + '-night'][a.n] && ART_BB[a.kind])"),
        ('rail and port: every engine, wagon and boat the map may pick is in the sheets, in every heading', "[0, 1, 2, 3].every(d => ENGINES.every(n => ART['rail-day'][n + '-' + d]) && [...WAGONS, ...COACHES].every(n => ART['rail-night'][n + '-' + d % 2]) && [...MOORED, ...SAILING, ...SHIPS].every(n => ART['port-day'][n + '-' + d] && ART['port-night'][n + '-' + d])) && CARGO.every(n => ART['port-day'][n])"),
        ('rail and port: the same city gives the same stations, train, piers and boats', "JSON.stringify(buildModel(D).art.map(a => [a.n, a.i, a.j])) === JSON.stringify(M.art.map(a => [a.n, a.i, a.j]))"),
        ('rail and port: no tree stands on a platform or on a quay\'s cargo', "M.trees.every(t => ![...M.stations, ...M.goods].some(s => t.i > s.r[0] && t.i < s.r[2] && t.j > s.r[1] && t.j < s.r[3]) && !M.art.some(a => a.kind === 'cargo' && Math.abs(a.i - t.i) < 1 && Math.abs(a.j - t.j) < 1))"),
        ('rail: every road crossing has a barricade and a warning sign on each side of the track, off the rails, every line between two places a buffer stop at each end, and there are signals', f"{FURN}(M) && M.art.some(a => a.n === 'signal') && M.art.some(a => a.n === 'xsign')"),
        ('rail: crossings, buffer stops and signals keep their rules on 20 generated regions', f"[...Array(20).keys()].every(k => {FURN}({STRESS}(k + 1)))"),
        ('edges: every kind of town has its land, and the outskirts their houses, signposts, hedges, camps and a tree line', "['field-', 'waste-', 'dune-', 'home-', 'park', 'camp', 'hedge-', 'sign'].every(n => M.art.some(a => a.kit === 'edge' && a.n.startsWith(n))) && M.trees.filter(t => t.edge).length > 200 && M.trees.some(t => t.bush)"),
        ('edges: a lot is open, level, dry ground off every road, track, town, depot and platform, and no tree, hedge or signpost of the edge stands on a road or a track', f"{EDGES}(M)"),
        ('edges: nothing round a town is a building or a class', "M.art.filter(a => a.kit === 'edge').every(a => !a.c && !M.blds.includes(a)) && M.lots.every(o => !M.blds.some(b => b.i0 < o[2] && b.i1 > o[0] && b.j0 < o[3] && b.j1 > o[1]))"),
        ('edges: the same city gives the same edges', "JSON.stringify(buildModel(D).trees.filter(t => t.edge).map(t => [t.i, t.j, t.s])) === JSON.stringify(M.trees.filter(t => t.edge).map(t => [t.i, t.j, t.s]))"),
        ('edges: they keep their rules on 20 generated regions', f"[...Array(20).keys()].every(k => {EDGES}({STRESS}(k + 1)))"),
        ('sea: a region with no port town has no piers and still has boats at sea', f"(m => m.docks.length === 0 && m.boats.length >= 4 && !m.boats.some(b => b.moored) && {BOATS}(m))({STRESS}(1))"),
        ('rail and port: stations, trains, piers and boats keep their rules on 20 generated regions', f"[...Array(20).keys()].every(k => (m => {STATIONS}(m) && {TRAIN}(m) && {DOCKS}(m) && {BOATS}(m) && {TRACK}(m) && {ROUNDS}(m))({STRESS}(k + 1)))")]
    for n, e in RAILPORT: check(n, ev(pg, e))
    # the train and the boats run while Life and animation effects are on, on a layer of their own; else they stand, painted
    RIDES = """async () => { const keep = { ...vb }, c = M.trains[0].cars[0], [x, y] = P(c.i, c.j), wait = ms => new Promise(r => setTimeout(r, ms)), out = {};
      const seen = () => [...document.querySelectorAll('#rides g')].filter(g => g.querySelector(':scope > image') && getComputedStyle(g).opacity === '1').map(g => getComputedStyle(g).transform).join(';');
      vb = { x: x - 400, y: y - 300, w: 800, h: 800 * innerHeight / innerWidth }; setVB(); paint();
      for (let k = 0; k < 40 && !M.riding; k++) { await wait(150); paint(); }
      const a = seen(); await wait(700); const b = seen();
      out.run = M.riding && !!a && a !== b; out.cars = document.querySelectorAll('#rides g image').length;
      setToggle('life', false); out.off = !M.riding && !document.querySelector('#rides *');
      setToggle('life', true); out.on = M.riding;
      const was = store('cimcity-animations'); store('cimcity-animations', 'off'); applyMotion(); stopRides(); paint(); out.calm = !M.riding && !document.querySelector('#rides *');
      store('cimcity-animations', was || ''); applyMotion(); paint(); out.back = M.riding;
      vb = keep; setVB(); paint(); return out; }"""
    r = pg.evaluate(RIDES)
    check('rides: with Life on the train and the boats move, on a layer of their own (%d sprites)' % r['cars'], r['run'] and r['cars'] > 4)
    check('rides: Life off, or animation effects off, and they stand; on again and they run', r['off'] and r['on'] and r['calm'] and r['back'])
    check('quarters: radio masts stand on their square', pg.evaluate("M.districts.every(d => (([i, j], s) => i >= s.i0 && i <= s.i1 && j >= s.j0 && j <= s.j1)(mastOf(d), M.squares.find(s => s.d === d))) && M.masts.every(([i, j]) => M.squares.some(s => i >= s.i0 && i <= s.i1 && j >= s.j0 && j <= s.j1))"))
    check('labels: a very long one-word name wraps into lines that each fit, none lost', pg.evaluate("(n => { const l = wrapName(n, 3.4, 6); return l.length > 1 && l.join('').replace(/ /g, '') === n.replace(/ /g, '') && l.every(t => t.length * .228 * 6 / 8.5 <= 3.4); })('MSFT_NetAdapterEncapsulatedPacketTaskOffloadCapabilities Close')") and pg.evaluate("wrapName('Win32 Close', 20, 8.5)") == ['Win32 Close'] and pg.evaluate("wrapName('MSFT_NetAdapterRss St.', 2.5, 6)") == ['MSFT_NetAdapter', 'Rss St.'])
    # a quarter's fill: its houses over its house-face lots plus every comb slot's 8 lots a side in its pocket zones (#48)
    FILLD = "(d => { const h = new Set(d.lots.values()), f = d.faces.filter(f => f.kind === 'house' || f.kind === 'close'); return f.reduce((a, x) => a + x.lots.filter(l => h.has(l)).length, 0) / (f.filter(f => f.kind === 'house').reduce((a, x) => a + x.lots.length, 0) + 16 * (d.zones || []).reduce((a, z) => a + z.nc, 0)); })"
    FILL = "M.districts.map(d => [d.name, " + FILLD + "(d)])"
    fill = ev(pg, FILL, [['error', 0]])
    check('quarters: rows are mostly houses, 60%% at least in every quarter (%s)' % [x for x in fill if x[1] < .6], all(f >= .6 for _, f in fill))
    check('quarters: a quarter of short streets is not a sliver (at least half of square wide)', pg.evaluate("(() => { const c = (n, base) => ({ n, chain: [{ n: 'R' }, { n: 'M' }, { n: base }, { n }], external: '', kids: [], p: [] }); const p = makeParcel({ name: 'root\\\\T' }, Array.from({ length: 300 }, (_, k) => c('X_Q' + k, 'X_B' + (k >> 2))), 'T', 'city', true); return p.w >= 20; })()"))
    # #48: a namespace with little inheritance (root\wmi: 7,000 classes, most on a base class of 1 or 2) was hundreds of 5-house
    # closes, 18% houses and 17 times deeper than wide, padded with thousands of park bands. Shaped like it: 3,000 classes, 2 a base.
    FLAT = """(() => { const W = ['Query', 'Trace', 'Event', 'Setting', 'Counter', 'Provider', 'Session', 'Buffer', 'Worker', 'Column', 'Broker', 'Index'];
      const cls = Array.from({ length: 3000 }, (_, k) => { const n = 'XePkg_' + W[Math.floor(k / 1000)] + W[Math.floor(k / 5) % W.length] + (k % 1000 >= 500 ? 'Ex' : '') + 'N' + k;
        return { n, chain: [{ n: 'B' + (k >> 1) }, { n }], external: '', kids: [], p: [], as: false }; });
      const T = makeTown({ name: 'root\\\\FlatWmi', classes: cls }), ds = T.estates, all = ds.flatMap(d => d.faces);
      const fill = """ + FILLD + """;
      return { lowFill: ds.filter(d => !(fill(d) >= .6)).map(d => d.name), 
        park: +(all.filter(f => f.kind === 'park').length / all.length).toFixed(2), deep: Math.max(...ds.map(d => d.pairs)) }; })()"""
    flat = ev(pg, FLAT, {'lowFill': ['error'], 'park': 1})
    check('quarters: a flat namespace (#48) is blocks, 60%% houses in every quarter, a quarter of its faces park at most (%s)' % flat,
          not flat['lowFill'] and flat['park'] <= .25)
    # #48 (spec 6): a quarter of many tiny streets is pockets: closes of 8 houses at most on stubs off a collector, a key of
    # more than 8 a close off its close (a branch: a stub whose head end is away from the collector). FLAT, plus a key of 14.
    POCKET = """(() => { const W = ['Query', 'Trace', 'Event', 'Setting', 'Counter', 'Provider', 'Session', 'Buffer', 'Worker', 'Column', 'Broker', 'Index'];
      const cls = [...Array.from({ length: 3000 }, (_, k) => { const n = 'XePkg_' + W[Math.floor(k / 1000)] + W[Math.floor(k / 5) % W.length] + (k % 1000 >= 500 ? 'Ex' : '') + 'N' + k;
        return { n, chain: [{ n: 'B' + (k >> 1) }, { n }], external: '', kids: [], p: [], as: false }; }),
        ...Array.from({ length: 14 }, (_, k) => { const n = 'XePkg_ZzBranchN' + k; return { n, chain: [{ n: 'Zb' + k }, { n }], external: '', kids: [], p: [], as: false }; })];
      const T = makeTown({ name: 'root\\\\FlatWmi', classes: cls }), ds = T.estates, all = ds.flatMap(d => d.faces), fill = """ + FILLD + """;
      const zq = ds.filter(d => d.zones && d.zones.length), bad = [], keys = new Map();
      const cells = s => [Math.ceil(s.i0 / 2) * 2, s.j0, Math.floor(s.i1 / 2) * 2, s.j1];
      for (const d of zq) { const n = x => [...d.lots.values()].filter(l => l.sg === x).length, col = d.segs.filter(s => s.kind === 'collector' && s.axis === 'h');
        const cs = d.segs.map((s, x) => x).filter(x => d.segs[x].kind === 'close'), mine = new Map();
        for (const x of cs) { if (n(x) > 8) bad.push('over 8 ' + d.name + ' ' + x); const k = d.segs[x].close.key; mine.set(k, (mine.get(k) || 0) + n(x)); }
        for (const [k, h] of mine) { keys.set(k, h); if (h > 8 && !cs.some(x => { const s = d.segs[x]; return s.close.key === k && s.head && s.axis === 'v' && !col.some(c => s.j1 === c.j0 || s.j0 === c.j1); })) bad.push('no branch ' + k); }
        if (d.segs.some(s => s.kind === 'close' && s.axis === 'h' && !(d.segs[s.branch] && d.segs[s.branch].head && d.segs[s.branch].close.key === s.close.key))) bad.push('link ' + d.name);
        if (d.d !== 6 * d.pairs + 4) bad.push('depth ' + d.name); }
      for (const d of ds) { const fl = d.faces.flatMap(f => f.lots), at = fl.map(l => l.at + ''), inF = new Set(fl);
        if (new Set(at).size !== at.length || new Set(d.lots.values()).size !== d.lots.size || [...d.lots.values(), ...d.spareLots].some(l => !inF.has(l))) bad.push('lots ' + d.name);
        for (const l of fl) { const s = d.segs.find(s => { const [a, b, c, e] = cells(s); return l.at[0] < c && l.at[0] + 2 > a && l.at[1] < e && l.at[1] + 2 > b; }); if (s) { bad.push('on a road ' + d.name + ' ' + l.at); break; } }
        if (!(fill(d) >= .6)) bad.push('fill ' + d.name + ' ' + fill(d)); }
      return { zq: zq.length, branch: keys.get('XePkg_ZzBranch') || 0, bad, park: +(all.filter(f => f.kind === 'park').length / all.length).toFixed(2) }; })()"""
    # root\wmi-shaped keys: mostly 3 to 5 houses (after the 3-house fallback), and one of 14. Closes share among keys, so every
    # quarter still fills 60%; a quarter that would not falls back to packed rows. Pockets are still used.
    POCKET2 = """(() => { const F = ['Alpha', 'Bravo', 'Charlie', 'Delta', 'Echo'], a = 'abcdefghijklmnopqrstuvwxyz', cls = [];
      const mk = (n, base) => ({ n, chain: [{ n: base }, { n }], external: '', kids: [], p: [], as: false });
      for (let i = 0, k = 0; k < 600; i++) for (let x = 0; x < 3 + i % 3 && k < 600; x++, k++) cls.push(mk('Kq_' + F[i % 5] + 'G' + a[i % 26] + a[(i / 26) | 0] + 'N' + k, 'B' + k));
      for (let k = 0; k < 14; k++) cls.push(mk('Kq_ZuluBranchN' + k, 'Zb' + k));
      const ds = makeTown({ name: 'root\\\\Keys', classes: cls }).estates, fill = """ + FILLD + """;
      return { zq: ds.filter(d => d.zones.length).length, low: ds.filter(d => !(fill(d) >= .6)).map(d => d.name + ' ' + fill(d).toFixed(2)) }; })()"""
    pocket2 = ev(pg, POCKET2, {'zq': 0, 'low': ['error']})
    NAMES = """(() => { const a = 'abcdefghijklmnopqrstuvwxyz', up = x => x[0].toUpperCase() + x.slice(1);
      const cls = Array.from({ length: 600 }, (_, k) => { const n = 'Vx_' + up(a[k % 26] + a[(k / 26 | 0) % 26]) + up(a[(k * 7) % 26] + 'q') + 'N' + k; return { n, chain: [{ n: 'B' + k }, { n }], external: '', kids: [], p: [], as: false }; });
      const fs = makeTown({ name: 'root\\\\Vend', classes: cls }).estates.flatMap(d => d.faces.filter(f => f.kind === 'close')), nb = new Map();
      for (const f of fs) { const b = f.name.replace(/ \\d+$/, ''); if (!nb.has(b)) nb.set(b, []); nb.get(b).push(closeKey(f.s.cls[0].n)); }
      return [fs.length, [...nb].filter(([, ks]) => ks.length > 3 && new Set(ks).size > 1).map(([b, ks]) => b + ' x' + ks.length)]; })()"""
    names = ev(pg, NAMES, [0, ['error']])
    check('pockets: a close is named after its first class\'s own close key, never a vendor fallback repeated (%s)' % [names[0], names[1][:3]], names[0] > 0 and names[1] == [])
    check('pockets: short keys share closes, 60%% fill in every quarter, pockets still used (%s)' % pocket2, pocket2['zq'] >= 1 and not pocket2['low'])
    # PM: a city with a 600-class flat town; PM2: the same plus a street of 20 on one base in a pocket quarter, so a pair comes before
    # its zones (part filled, the rest park) and a street line runs along a zone's top
    FLATNET = """(big => { const W = ['Query', 'Trace', 'Event', 'Setting', 'Counter', 'Provider', 'Session', 'Buffer', 'Worker', 'Column', 'Broker', 'Index'];
      const cls = [...Array.from({ length: 600 }, (_, k) => ({ n: 'XePkg_' + W[Math.floor(k / 200)] + W[Math.floor(k / 5) % 12] + 'N' + k, s: 'B' + (k >> 1), p: [] })), ...Array.from({ length: big }, (_, k) => ({ n: 'XePkg_TraceAaBigN' + k, s: 'BigB', p: [] }))];
      const data = normalize({ format: 'cimcity/1', namespaces: [{ name: 'root\\\\cimv2', classes: [{ n: 'Win32_Processor', p: [] }] }, { name: 'root\\\\FlatWmi', classes: cls }] }), d0 = D; D = data;
      try { const m = buildModel(data); return [m, m.districts.filter(d => d.zones.length).length, m.districts.filter(d => d.zones.length && d.zones[0].p0 > 0).length, """ + NET + """(m)]; } finally { D = d0; } })"""
    flatnet = ev(pg, "(() => { const [a, ...x] = " + FLATNET + "(0), [b, ...y] = " + FLATNET + "(20); window.PM = a; window.PM2 = b; return [...x, ...y]; })()", [0, 0, False, 0, 0, False])
    check('pockets: a city with a pocket town is one road network of Kenney pieces, with a street above a zone too (%s)' % flatnet, flatnet[0] >= 1 and flatnet[2] and flatnet[4] >= 1 and flatnet[5])
    # #48 (spec 6) on the map, on both cities (PM, PM2): a close road ends at its head in an end piece, and in a pocket quarter only a close
    # head is an end piece, none beside another road; one label a close, along its stub; a branch's road joins its link to its
    # close, never the collector, and is road exactly when the link is; closes fill the slots in close-key order; no bare ground.
    POCKETMAP = """(m => { const o = { closes: 0, links: 0, heads: [], ends: [], beside: [], labels: [], branch: [], order: [], bare: [], lamps: [], headLamps: [], names: [] };
      const zq = m.districts.filter(d => d.zones.length), rows = m.rows.filter(r => zq.includes(r.d)), cell = (i, j) => m.net.cells.get(ckey(i, j));
      // a close's head: at the end away from the collector (j0 above it, j1 - 2 below), a branch's at the end away from its link
      const headJ = r => { const col = rows.find(c => c.d === r.d && c.kind === 'collector' && c.axis === 'h' && c.j0 - 10 <= r.j0 && r.j1 <= c.j1 + 10), br = r.d.segs.some(s => s.branch === r.sg);
        return (r.j1 <= col.j0) !== br ? r.j0 : r.j1 - 2; };
      const mine = r => [...m.net.cells.values()].filter(c => c.row === r), nbr = r => mine(r).flatMap(c => ARMS.filter((_, k) => c.arms[k]).map(([a, b]) => cell(c.i + a, c.j + b))).filter(Boolean).map(c => c.row);
      for (const r of rows.filter(r => r.kind === 'close' && r.axis === 'v' && !roadless(r))) { o.closes++; const e = mine(r).filter(c => c.piece === 'end');
        if (r.head ? !(e.length === 1 && e[0].j === headJ(r)) : e.length) o.heads.push(r.close.name); }
      for (const c of m.net.cells.values()) if (c.piece === 'end' && zq.some(d => c.i >= d.i0 && c.i < d.i1 && c.j >= d.j0 && c.j < d.j1)) {
        if (!(c.row && c.row.kind === 'close' && c.row.head)) o.ends.push(c.i + ',' + c.j);
        for (const a of [-2, 0, 2]) for (const b of [-2, 0, 2]) if ((a || b) && !(ARMS[c.rot][0] === a && ARMS[c.rot][1] === b) && cell(c.i + a, c.j + b)) o.beside.push(c.i + ',' + c.j); }
      for (const d of zq) for (const f of d.faces.filter(f => f.kind === 'close')) { const ls = m.labels.filter(l => l.d === d && l.sg === f.sg), r = rows.find(r => r.d === d && r.sg === f.sg);
        if (ls.length !== 1 || !ls[0].v || ls[0].lines.some(t => t.endsWith('…') || t.length * .228 * ls[0].fs / 8.5 > r.j1 - r.j0 - .6)) o.labels.push(f.name); }
      for (const L of rows.filter(r => r.kind === 'close' && r.axis === 'h')) { o.links++;
        const B = rows.find(r => r.d === L.d && r.sg === L.d.segs[L.sg].branch), F = rows.find(r => r.d === L.d && r.axis === 'v' && r.close === L.close && !r.head);
        const n = B && L.d.rowN[B.sg]; if (B) delete L.d.rowN[B.sg]; const off = roadless(L); if (B) L.d.rowN[B.sg] = n;   // its branch's houses gone: no road
        if (!B || !F || !off || roadless(L) !== roadless(B) || nbr(B).some(x => x && x.kind === 'collector') || !nbr(B).includes(L) || !nbr(L).includes(F)) o.branch.push(L.close.name); }
      for (const d of zq) { const col = d.segs.filter(s => s.kind === 'collector' && s.axis === 'h'), at = s => { const z = col.findIndex(c => s.j0 >= c.j0 - 10 && s.j1 <= c.j1 + 10); return [z, s.j0 > col[z].j0 ? 1 : 0, s.i0]; };
        const cs = d.segs.filter(s => s.kind === 'close' && s.axis === 'v').map(s => [at(s), s.close.key]).sort((a, b) => a[0][0] - b[0][0] || a[0][1] - b[0][1] || a[0][2] - b[0][2]);
        for (let k = 1; k < cs.length; k++) { const a = cs[k - 1][1], b = cs[k][1]; if (((a === '') - (b === '') || a.localeCompare(b)) > 0) o.order.push(d.name + ' ' + a + ' > ' + b); } }
      const park = new Set(m.trees.filter(t => t.park).map(t => t.park + ''));
      for (const d of zq) { const bl = new Set(m.blds.filter(b => b.d === d).map(b => Math.floor(b.i0 / 2) * 2 + ',' + Math.floor(b.j0 / 2) * 2)), strip = new Set();
        for (const r of m.rows.filter(r => r.d === d && roadless(r))) { const [a, b, c, e] = cellsOf(r); for (let i = a; i < c; i += 2) for (let j = b; j < e; j += 2) strip.add(i + ',' + j); }
        for (let i = d.i0; i < d.i1; i += 2) for (let j = d.j0 + SQ; j < d.j1; j += 2) { const k = i + ',' + j; if (!park.has(k) && !bl.has(k) && !strip.has(k) && !m.net.cells.has(k)) o.bare.push(d.name + ' ' + (i - d.i0) + ',' + (j - d.j0)); } }
      for (const r of rows.filter(r => r.kind === 'collector')) { const v = r.axis === 'v';   // seam lamps on both curbs (a crossLamps corner lamp is off the seams)
        for (let u = v ? r.j0 + 4 : r.i0 + 6; u < (v ? r.j1 : r.i1) - 2; u += v ? 4 : 6) for (const s of v ? [r.i0 - .08, r.i1 + .08] : [r.j0 - .08, r.j1 + .08]) {
          const [i, j] = v ? [s, u] : [u, s]; if (!m.trees.some(t => t.lamp && Math.abs(t.i - i) < .01 && Math.abs(t.j - j) < .01)) o.lamps.push(r.d.name + ' ' + r.axis + ' ' + u); } }
      for (const r of rows.filter(r => r.kind === 'close' && r.axis === 'v' && r.head && !roadless(r))) { const top = headJ(r) === r.j0, j = top ? r.j0 - .08 : r.j1 + .08;
        if (!m.trees.some(t => t.lamp && Math.abs(t.i - (r.i0 + 1)) < .01 && Math.abs(t.j - j) < .01)) o.headLamps.push(r.close.name); }
      // a close is named after its own first class's close key (a vendor fallback key is not a name): no base name on more than 3
      // closes whose first classes' close keys differ
      const nb = new Map(); for (const d of zq) for (const f of d.faces.filter(f => f.kind === 'close')) { const b = f.name.replace(/ \\d+$/, ''); if (!nb.has(b)) nb.set(b, []); nb.get(b).push(closeKey(f.s.cls[0].n)); }
      for (const [b, ks] of nb) if (ks.length > 3 && new Set(ks).size > 1) o.names.push(b + ' x' + ks.length);
      return o; })"""
    pms = [ev(pg, POCKETMAP + '(%s)' % m, {}) for m in ('PM', 'PM2')]
    pm = {k: (sum(x.get(k, 0) for x in pms) if k in ('closes', 'links') else [e for x in pms for e in x.get(k, [])]) for k in pms[0]} if all(pms) else {}
    print('  pocket map (PM and PM2):', {k: (v if isinstance(v, int) else v[:4]) for k, v in pm.items()})
    check('pockets: every close road ends at its turning head in an end piece; in a pocket quarter only close heads are end pieces, none beside another road',
          pm.get('closes', 0) > 0 and pm.get('heads') == [] and pm.get('ends') == [] and pm.get('beside') == [])
    check('pockets: each close has one label, along its stub, that fits it', pm.get('closes', 0) > 0 and pm.get('labels') == [])
    check('pockets: no close base name on more than 3 closes of different close keys', pm.get('closes', 0) > 0 and pm.get('names') == [])
    check('pockets: a branch\'s road joins its link to its close, never the collector, and is road exactly when the link is', pm.get('links', 0) > 0 and pm.get('branch') == [])
    check('pockets: a pocket quarter\'s closes fill slots in close-key order', pm.get('closes', 0) > 0 and pm.get('order') == [])
    check('pockets: no bare ground in a pocket quarter (zone gaps, empty slots, the leg\'s column, where lines cross are park)', pm.get('closes', 0) > 0 and pm.get('bare') == [])
    check('pockets: lamps along the collector on both curbs, at every seam across and every 4 tiles down the leg', pm.get('closes', 0) > 0 and pm.get('lamps') == [])
    check('pockets: a lamp beside every close\'s turning head', pm.get('closes', 0) > 0 and pm.get('headLamps') == [])
    for n, e in LAMPS: check(n + ' (cities with pocket towns)', ev(pg, "[PM, PM2].every(M => " + e + ")"))
    # a suburb (front-yard shrubs) of several blocks, so crossroads: no corner lamp beside a shrub
    SUB = """(() => { const cls = Array.from({ length: 400 }, (_, k) => ({ n: 'MSFT_Disk' + ['Aa', 'Bb', 'Cc', 'Dd', 'Ee'][k % 5] + 'N' + k, s: 'Base' + (k >> 3), p: [] }));
      const data = normalize({ format: 'cimcity/1', namespaces: [{ name: 'root\\\\cimv2', classes: [{ n: 'Win32_Processor', p: [] }] }, { name: 'root\\\\Microsoft\\\\Windows\\\\Storage', classes: cls }] }), d0 = D; D = data;
      try { window.SUB = buildModel(data); return SUB.districts.filter(d => d.kind === 'suburb' && d.nb > 1).length; } finally { D = d0; } })()"""
    check('lamps: a suburb of several blocks is built', (ev(pg, SUB, 0) or 0) > 0)
    for n, e in LAMPS[:4]: check(n + ' (a suburb with crossroads)', ev(pg, "(M => " + e + ")(SUB)"))
    check('roads: on the cities with pocket towns too, a street with no buildings yet is no road, and a park face is park', ev(pg, "[PM, PM2].every(M => " + NOROAD + " && M.districts.every(d => d.faces.every(f => f.kind !== 'park' || f.lots.every(l => M.trees.some(t => t.park && t.park[0] === d.i0 + l.at[0] && t.park[1] === d.j0 + l.at[1])))))"))
    wides = [ev(pg, WIDE + '(%s)' % m, {}) for m in ('PM', 'PM2')]
    print('  wide bends (PM, PM2):', wides)
    check('bends: on the cities with pocket towns, every ring corner and every collector corner is wide, nothing on an annulus',
          all(w.get('n', 0) > 0 and w.get('ring') == [] and w.get('col') == [] and w.get('over') == [] for w in wides))
    pocket = ev(pg, POCKET, {'zq': 0, 'branch': 0, 'bad': ['error'], 'park': 1})
    check('pockets: a flat namespace has pocket zones, closes of 8 at most, a branch for every key of 9+, every lot once and off the roads, 60%% fill, park faces 25%% at most (%s)' % pocket,
          pocket['zq'] >= 1 and pocket['branch'] == 14 and not pocket['bad'] and pocket['park'] <= .25)
    # #48: a quarter is blocks: pairs of lot rows back to back between streets 6 tiles apart, cross streets between blocks.
    GRID = """(() => { const c = (n, base) => ({ n, chain: [{ n: 'R' }, { n: 'M' }, { n: base }, { n }], external: '', kids: [], p: [] });
      const mk = (N, per) => makeParcel({ name: 'root\\\\G' }, Array.from({ length: N }, (_, k) => c('G_Q' + k, 'G_B' + Math.floor(k / per))), 'G', 'city', true);
      const big = mk(300, 12), one = mk(1, 1), thin = mk(6, 6);
      const ok = p => p.d === 6 * p.pairs + 4 && p.w === 2 * p.bw * p.nb + 2 * (p.nb - 1) && p.bw >= 4 && p.bw <= 7;
      const twoSided = p => p.segs.filter(s => s.axis === 'h' && !s.ave && s.j0 > 4).every(s => p.faces.some(f => f.sg === p.segs.indexOf(s) && f.lots.some(l => l.face === 1)) && p.faces.some(f => f.sg === p.segs.indexOf(s) && f.lots.some(l => l.face === 3)));
      const corners = p => [...p.lots.values()].filter(l => p.segs[l.sg].axis === 'v').every(l => l.face === 0 || l.face === 2);
      const oneStreetAFace = p => p.faces.every(f => new Set(f.lots.map(l => [...p.lots].find(([, x]) => x === l)?.[0]).filter(Boolean).map(streetOf)).size <= 1);
      return [ok(big) && ok(one) && ok(thin), big.nb >= 2 && big.segs.some(s => s.axis === 'v' && s.fixed), one.nb === 1 && !one.segs.some(s => s.axis === 'v'), corners(big), oneStreetAFace(big), big.spareLots.length >= Math.max(3, Math.ceil(300 * .15)), twoSided(big)]; })()"""
    grid = ev(pg, GRID, [False] * 7)
    check('blocks: depth 6n+4, width of whole blocks and cross streets, 4 to 7 lots a face', grid[0])
    check('blocks: a big quarter has fixed cross streets', grid[1])
    check('blocks: a one-class quarter is one block, no cross street', grid[2])
    check('blocks: a lot beside a cross street faces it', grid[3])
    check('blocks: one class street a face', grid[4])
    check('blocks: spare lots are 15% of the classes, 3 at least', grid[5])
    check('blocks: every street below the first has lots on both sides', grid[6])
    PADS = """(() => { const T = makeTown({ name: 'root\\\\P', classes: Array.from({ length: 900 }, (_, k) => ({ n: (k < 600 ? 'A_' : 'Z_') + 'Q' + k, chain: [{ n: 'R' }, { n: 'M' }, { n: 'B' + (k >> 3) }, { n: (k < 600 ? 'A_' : 'Z_') + 'Q' + k }], external: '', kids: [], p: [] })) });
      const ds = T.estates; return [ds.every(d => d.d === 6 * d.pairs + 4), ds.every(d => [...d.lots.values(), ...d.spareLots].every(l => l.at[1] + 2 <= d.d)),
        ds.some(d => d.faces.some(f => f.kind === 'park')), (q => q.pairs * q.nb >= 8 && q.faces.filter(f => f.kind === 'park').length >= 2)(makeParcel({ name: 'root\\G' }, Array.from({ length: 300 }, (_, k) => ({ n: 'G_Q' + k, chain: [{ n: 'R' }, { n: 'M' }, { n: 'G_B' + Math.floor(k / 12) }, { n: 'G_Q' + k }], external: '', kids: [], p: [] })), 'G', 'city', true))]; })()"""
    pads = ev(pg, PADS, [False] * 4)
    check('parks: padded estates stay whole pairs deep', pads[0])
    check('parks: no lot below its estate after padding', pads[1])
    check('parks: padding is park faces, not strips', pads[2])
    check('parks: a quarter of 8+ blocks has a park block', pads[3])
    # padded by whole pairs (one pair deep too), every house and spare lot still fronts its own segment, each lot once
    check('parks: after padding, every lot fronts its segment', ev(pg, """(() => { const c = (n, base) => ({ n, chain: [{ n: 'R' }, { n: 'M' }, { n: base }, { n }], external: '', kids: [], p: [] });
      const mk = (N, per) => makeParcel({ name: 'root\\\\G' }, Array.from({ length: N }, (_, k) => c('G_Q' + k, 'G_B' + Math.floor(k / per))), 'G', 'city', true);
      const fronts = p => p.faces.filter(f => f.kind !== 'park').flatMap(f => f.lots).every(l => { const s = p.segs[l.sg], [fi, fj] = frontOf({ i0: 0, j0: 0 }, l); return fi >= s.i0 && fi <= s.i1 && fj >= s.j0 && fj <= s.j1; });
      const once = p => new Set(p.faces.flatMap(f => f.lots).map(l => l.at + '')).size === p.faces.length * p.bw;
      return [[300, 12, 18], [6, 6, 12], [40, 5, 6], [1, 1, 24]].every(([N, per, pad]) => { const p = mk(N, per); padParcel(p, p.d + pad); return fronts(p) && once(p) && p.d === 6 * p.pairs + 4 && p.segs.every(s => s.ave ? s.j0 === p.d : s.j1 <= p.d); }); })()"""))
    # padded by 3 pairs, and a column wider (makeTown): every 2 x 2 tile of the padding is park, a lot or a cross street cell,
    # the would-be street rows between the park pairs and the column included
    check('parks: padding is park all through, no bare strip', ev(pg, """(() => { const c = (n, base) => ({ n, chain: [{ n: 'R' }, { n: 'M' }, { n: base }, { n }], external: '', kids: [], p: [] });
      const p = makeParcel({ name: 'root\\\\G' }, Array.from({ length: 300 }, (_, k) => c('G_Q' + k, 'G_B' + Math.floor(k / 12))), 'G', 'city', true), cut = 4 + 6 * (p.pairs - 1);
      padParcel(p, p.d + 18); for (const s of p.segs) if (s.i1 === p.w) s.i1 += 2; p.w += 2;
      Object.assign(p, { i0: 0, j0: 0, i1: p.w, j1: p.d });
      const m = { rows: [], cross: [], labels: [], trees: [], squares: [], blds: [], by: new Map() }; fillDistrict(m, p);
      const park = new Set(m.trees.filter(t => t.park).map(t => t.park + '')), lot = new Set(p.faces.filter(f => f.kind !== 'park').flatMap(f => f.lots).map(l => l.at + ''));
      const cross = (i, j) => p.segs.some(s => s.axis === 'v' && i >= s.i0 && i < s.i1 && j >= s.j0 && j < s.j1), bad = [];
      for (let i = 0; i < p.w; i += 2) for (let j = cut + 2; j < cut + 18; j += 2) if (!park.has(i + ',' + j) && !lot.has(i + ',' + j) && !cross(i, j)) bad.push(i + ',' + j);
      return bad; })()""", ['error']) == [])
    check('blocks: every street segment with houses has houses on both sides, or is a quarter edge', ev(pg, """M.rows.filter(r => r.axis === 'h' && !r.ave && r.j0 > r.d.j0 + 4 && M.blds.some(b => b.d === r.d && b.sg === r.sg)).every(r => { const bs = M.blds.filter(b => b.d === r.d && b.sg === r.sg); return bs.some(b => b.front[1] < b.j0) && bs.some(b => b.front[1] > b.j1) || M.blds.filter(b => b.d === r.d).length < 2 * r.d.bw || r.d.faces.some(f => f.sg === r.sg && f.kind !== 'house'); })"""))
    check('blocks: a quarter 2+ blocks wide has crossroads', ev(pg, "M.districts.filter(d => d.nb >= 2).every(d => [...M.net.cells.values()].some(c => (c.piece === 'cross' || c.piece === 'T') && c.i > d.i0 && c.i < d.i1 && c.j > d.j0 && c.j < d.j1))"))
    check('blocks: the road network is one part, all Kenney pieces', ev(pg, "M.net.bad.length === 0"))
    check('quarters: a class added live goes to the quarter of its family, not by alphabet', pg.evaluate("(() => { const c = n => ({ n, chain: [{ n }], external: '', kids: [], p: [], as: false }); const T = makeTown({ name: 'root\\\\Fam', classes: [...Array.from({ length: 150 }, (_, k) => c(String.fromCharCode(65 + k % 26) + 'v' + k + '_Q' + k)), ...Array.from({ length: 100 }, (_, k) => c('Acme_WidgetThing' + k))] }); const has = d => d.streets.some(s => s.cls.some(x => x.n.startsWith('Acme_'))); return T.estates.length === 2 && ['Acme_WidgetZebra', 'Acme_WidgetAAA'].every(n => has(estatesFor(T, c(n))[0])); })()"))
    ONENAME = "M.labels.length === M.districts.reduce((a, d) => a + new Set(d.faces.filter(f => f.kind === 'house' || f.kind === 'close').map(f => f.s)).size, 0) && M.labels.every(l => l.lines.length <= 3)"
    check('labels: one name a class street, on its first face (no name stacked down a 1-house row)', ev(pg, ONENAME))
    check('labels: the same on the cities with pocket towns, a close a name', ev(pg, "[PM, PM2].every(M => " + ONENAME + ")"))
    check('quarters: family and close keys', pg.evaluate("[familyKey('MSFT_NetAdapterRssElementSetting'), closeKey('MSFT_NetAdapterRssElementSetting'), familyKey('CIM_PolicySet'), familyKey('Win32_Process'), familyKey('EventTrace'), closeKey('Prov03_Ev2'), familyKey('__Something')]") == ['MSFT_Net', 'MSFT_NetAdapter', 'CIM_Policy', 'Win32_Process', 'EventTrace', 'Prov03_Ev2', '__Something'])
    check('layout: one construction yard for the region, apart from every town, none in an estate', pg.evaluate('M.yards.length === 1 && M.yards[0] === M.yard && !M.districts.some(d => d.yard) && ' + APART))
    check('layout: the yard has a road of its own to a town, not counted among the roads between towns', pg.evaluate('!!M.yardRoad && M.yardRoad.a === M.yard.town && M.yardRoad.b === M.yard && !M.roads.includes(M.yardRoad)'))
    check('layout: roads are never on an estate lot or a depot pad (row streets are the estates own)', pg.evaluate("M.net.cells.size > 0 && [...M.net.cells.values()].every(c => ![...M.yards, M.rank].some(y => c.i + 1 > y.i0 && c.i + 1 < y.i1 && c.j + 1 > y.j0 && c.j + 1 < y.j1) && (c.row || !M.districts.some(d => c.i + 1 > d.i0 && c.i + 1 < d.i1 && c.j + 1 > d.j0 && c.j + 1 < d.j1)))"))
    pg.evaluate(FOCUS); pg.wait_for_timeout(300); pg.screenshot(path=str(out / 'story-0-yard.png'))
    # --- a class is created: a crew builds it ---
    pg.evaluate('listClasses()')   # the search list exists once something has asked for it; a new class is added to it
    before = pg.evaluate(SNAP); n0 = pg.evaluate('M.blds.length')
    pg.evaluate("demo.create(D.namespaces[0].name, 'Win32_DemoOne', 'Win32_Service')")
    pg.wait_for_timeout(150)
    check('create: a building was added, not inserted', pg.evaluate('M.blds.length') == n0 + 1 and pg.evaluate("M.by.has(D.namespaces[0].name + '|Win32_DemoOne')"))
    check('create: it stands in a spare lot, which is no park any more', pg.evaluate("(b => !!b.lot && !M.lc.some(o => o.park && o.at[0] === b.lot[0] && o.at[1] === b.lot[1]))(M.by.get(D.namespaces[0].name + '|Win32_DemoOne'))"))
    check('create: the crew is on the road', pg.evaluate("document.querySelectorAll('#life g').length") >= 1 and pg.evaluate("crewN") == 1)
    check('create: the crew starts at the yard and ends at the building', pg.evaluate("(b => { const p = crewPath(b), y = P(...M.yardRoad.pts[M.yardRoad.pts.length - 1]), f = P(...b.front); return p[0][0] === y[0] && p[0][1] === y[1] && p[p.length - 1][0] === f[0] && p[p.length - 1][1] === f[1]; })(M.by.get(D.namespaces[0].name + '|Win32_DemoOne'))"))
    check('create: it is said in the live region', 'New building in' in pg.text_content('#liveSay') and 'Win32_DemoOne' in pg.text_content('#liveSay'))
    pg.wait_for_timeout(500); pg.screenshot(path=str(out / 'story-1-crew.png'))
    # Grown into an empty spare lot whose street is no road yet (the placement rule steered there for the test): before, its
    # segment is roadless and park; after, a road joined to the network, with its park strip gone.
    GROW = """(() => { const T = M.towns.find(t => t.ns.name === D.namespaces[0].name), rowOf = (d, sg) => M.rows.find(r => r.d === d && r.sg === sg);
      const d = T.estates.find(d => d.slots.some((g, k) => !g.length && d.segs[d.spareLots[k].sg].axis === 'h' && roadless(rowOf(d, d.spareLots[k].sg)))); if (!d) return ['no such lot'];
      const k = d.slots.findIndex((g, k) => !g.length && d.segs[d.spareLots[k].sg].axis === 'h' && roadless(rowOf(d, d.spareLots[k].sg))), r = rowOf(d, d.spareLots[k].sg);
      const before = roadless(r) && M.lc.some(o => o.strip && o.row === r) && ![...M.net.cells.values()].some(c => c.row === r);
      const ef = estatesFor, fs = freeSlot; estatesFor = () => [d]; freeSlot = () => k;
      try { demo.create(D.namespaces[0].name, 'Win32_GrowRoad', 'Win32_Service'); } finally { estatesFor = ef; freeSlot = fs; }
      const b = M.by.get(D.namespaces[0].name + '|Win32_GrowRoad');
      return [before, !!b && b.d === d && b.slot === k && b.sg === r.sg, !roadless(r), !!M.net.cells.get(ckey(Math.floor(b.front[0] / 2) * 2, Math.floor(b.front[1] / 2) * 2)) && [...M.net.cells.values()].some(c => c.row === r),
        M.net.bad.length === 0 && M.net.parts === 1, !M.lc.some(o => o.strip && o.row === r)]; })()"""
    grow = ev(pg, GROW, ['error'])
    check('create: the first building on a face whose street is no road yet makes it a road, joined, its park strip gone (%s)' % grow, grow == [True] * 6)
    pg.wait_for_function("(b => b.frame && b.h > 0)(M.by.get(D.namespaces[0].name + '|Win32_DemoOne'))", timeout=10000)
    check('create: it goes up as a building site, no crane', not pg.evaluate("document.querySelector('#life path[stroke=\"#E8A33D\"]')"))
    pg.screenshot(path=str(out / 'story-1b-frame.png'))
    pg.wait_for_function("(b => b.h === b.fl * FL && !b.rising)(M.by.get(D.namespaces[0].name + '|Win32_DemoOne'))", timeout=10000)
    pg.screenshot(path=str(out / 'story-2-built.png'))
    check('create: it rose to its full height, with its windows', pg.evaluate("!M.by.get(D.namespaces[0].name + '|Win32_DemoOne').frame"))
    pg.wait_for_function("crewN === 0", timeout=10000)
    check('create: then the crew drove home to the yard', pg.evaluate("document.querySelectorAll('#life > g:not(.walker)').length") == 0)
    check('create: no building of the layout moved', pg.evaluate(SNAP) == before)
    check('create: the animation layer is aria-hidden', pg.get_attribute('#life', 'aria-hidden') == 'true')
    check('create: it is in the side lists and the search list', pg.evaluate("M.blds.filter(b => b.d.ns.name === D.namespaces[0].name).some(b => b.c.n === 'Win32_DemoOne')") and 'Win32_DemoOne' in pg.evaluate("document.querySelector('#classList').innerHTML"))
    check('create: a click finds it', pg.evaluate("(b => { const [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2, b.h / 2); return hitBld(x, y) === b; })(M.by.get(D.namespaces[0].name + '|Win32_DemoOne'))"))
    check('create: it faces its street, the avenue below its estate when its lot is on the bottom row', ev(pg, "(b => { const [fx, fy] = frontOf(b.d, b.d.spareLots[b.slot]); return Math.hypot(b.front[0] - fx, b.front[1] - fy) < .01; })(M.by.get(D.namespaces[0].name + '|Win32_DemoOne'))"))
    # --- a full estate shrinks its new lots: up to four share a lot, nobody overlaps ---
    spare = pg.evaluate("M.towns.find(t => t.ns.name === D.namespaces[0].name).estates.reduce((a, d) => a + d.slots.length, 0)")   # every quarter of the town: a full one spills into the next
    pg.evaluate("window.__lifeOff = document.body.classList.remove('life')")   # no animations: the lots fill at once
    pg.evaluate("(spare => { for (let k = 0; k < spare * 4 + 3; k++) demo.create(D.namespaces[0].name, 'Win32_Fill' + k, 'Win32_Service'); })(%d)" % spare)
    pg.wait_for_timeout(400)
    r = pg.evaluate("""(() => { const d = M.towns.find(t => t.ns.name === D.namespaces[0].name).estates[0], big = d.slots.map(g => g.length);
      const boxes = M.blds.filter(b => b.lot && !b.gone && b.d === d), bad = [];
      for (let a = 0; a < boxes.length; a++) for (let c = a + 1; c < boxes.length; c++) { const x = boxes[a], y = boxes[c]; if (x.i0 < y.i1 && y.i0 < x.i1 && x.j0 < y.j1 && y.j0 < x.j1) bad.push(x.c.n + '/' + y.c.n); }
      return { big, bad, small: boxes.filter(b => b.i1 - b.i0 < 1).length, total: boxes.length, max: Math.max(...big) }; })()""")
    check('shrink: no lot holds more than four buildings (%s)' % r['max'], r['max'] <= 4)
    check('shrink: buildings that share a lot do not overlap (%s)' % r['bad'][:3], not r['bad'])
    check('shrink: shared lots hold smaller buildings (%d of %d)' % (r['small'], r['total']), r['small'] >= 2)
    check('shrink: still no building of the layout moved', pg.evaluate(SNAP) == before)
    pg.evaluate(FOCUS); pg.wait_for_timeout(500); pg.screenshot(path=str(out / 'story-3-shrunk.png'))
    # --- nothing left: a site marker and a line, no crash ---
    pg.evaluate("demo.create(D.namespaces[0].name, 'Win32_NoRoom', 'Win32_Service')"); pg.wait_for_timeout(200)
    full = pg.evaluate("M.by.has(D.namespaces[0].name + '|Win32_NoRoom')")
    check('full: a class that finds no lot gets no building', not full)
    check('full: the line says the city has to load again', 'next time the city loads' in pg.text_content('#liveSay'))
    # --- boarded up, then demolished; the lot is empty (a park) and nothing moves ---
    pg.evaluate("window.__d = M.by.get(D.namespaces[0].name + '|Win32_Fill0'); demo.remove(D.namespaces[0].name, 'Win32_Fill0')")
    pg.wait_for_timeout(200)
    check('delete: the building is boarded up first', pg.evaluate('!!__d.boarded && !__d.gone') and 'boarded up' in pg.text_content('#liveSay'))
    pg.screenshot(path=str(out / 'story-4-boarded.png'))
    pg.wait_for_function('__d.gone', timeout=8000)
    check('delete: then demolished, and a click goes through it', pg.evaluate("(b => { const [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2, b.h / 2); return hitBld(x, y) !== b; })(__d)") and 'demolished' in pg.text_content('#liveSay'))
    check('delete: still no building of the layout moved', pg.evaluate(SNAP) == before)
    # --- the street at the bottom of a building has traffic ---
    pg.evaluate("(b => { selectBuilding(b); openInterior(b); })(M.blds.find(b => b.c.n === 'Win32_Process') || M.blds[0])"); pg.wait_for_timeout(300)
    cars = pg.evaluate("[...document.querySelectorAll('#interior .street-line i')].map(i => getComputedStyle(i).animationName + ':' + Math.round(i.getBoundingClientRect().width))")
    check('street: four cars drive on the street at the bottom of a building %s' % cars, len(cars) == 4 and all(c.startswith('drive:') for c in cars))
    pg.screenshot(path=str(out / 'story-5a-street.png'))
    pg.evaluate("closeInterior()")
    # --- a class made again (a MOF recompile deletes and makes it): the boards come down, or a new building stands ---
    pg.evaluate("document.body.classList.remove('life')")
    pg.evaluate("demo.create(D.namespaces[0].name, 'Win32_Recompile', 'Win32_Service')")
    pg.evaluate("demo.remove(D.namespaces[0].name, 'Win32_Recompile')"); pg.wait_for_timeout(100)
    boarded = pg.evaluate("!!M.by.get(D.namespaces[0].name + '|Win32_Recompile').boarded")
    pg.evaluate("demo.create(D.namespaces[0].name, 'Win32_Recompile', 'Win32_Service')"); pg.wait_for_timeout(100)
    check('recompile: deleted and made again before the demolition, the building opens again', boarded and pg.evaluate("(b => !b.boarded && !b.c.gone && !b.gone)(M.by.get(D.namespaces[0].name + '|Win32_Recompile'))") and 'is back' in pg.text_content('#liveSay'))
    pg.evaluate("demo.remove(D.namespaces[0].name, 'Win32_Recompile')"); pg.wait_for_function("M.blds.some(b => b.c.n === 'Win32_Recompile' && b.gone)", timeout=8000)
    n1 = pg.evaluate('M.blds.length')
    pg.evaluate("demo.create(D.namespaces[0].name, 'Win32_Recompile', 'Win32_Service')"); pg.wait_for_timeout(100)
    check('recompile: made again after the demolition, a new building stands in its place', pg.evaluate('M.blds.length') == n1 + 1 and pg.evaluate("(b => !b.gone && !b.boarded)(M.by.get(D.namespaces[0].name + '|Win32_Recompile'))"))
    pg.evaluate("document.body.classList.add('life')")
    # --- floors under a crane: a count that grows adds its floors one at a time ---
    pg.evaluate("window.__g = M.blds.find(b => !b.c.a && !b.c.as && b.c.c >= 1 && b.c.c < 10 && !b.gone)"); fl0 = pg.evaluate('__g.fl')
    pg.evaluate("document.body.classList.add('life')")
    pg.evaluate("(b => { const [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2); vb.w = 900; vb.h = vb.w * innerHeight / innerWidth; vb.x = x - vb.w / 2; vb.y = y - vb.h / 2; setVB(); })(__g)")
    pg.evaluate("demo.grow(__g, 20000)"); pg.wait_for_timeout(500)
    check('crane: the floors go up one at a time', pg.evaluate("__g.rising && __g.h < __g.fl * FL"))
    pg.screenshot(path=str(out / 'story-5b-crane.png'))
    pg.wait_for_function('!__g.rising', timeout=10000)
    check('crane: it ends at the new height, the crane is gone, and the floors are said (%d to %d)' % (fl0, pg.evaluate('__g.fl')), pg.evaluate("__g.fl > %d && __g.h === __g.fl * FL && document.querySelectorAll('#life > g:not(.walker)').length === 0" % fl0) and 'gained' in pg.text_content('#liveSay'))
    # --- a burst: one van, not one per event; arrivals walk ---
    pg.evaluate("document.body.classList.add('life')")
    pg.evaluate(FOCUS); pg.wait_for_timeout(300)
    pg.evaluate("window.__k = actKey(M.blds.find(b => b.c.n === 'Win32_Process'))")
    pg.evaluate("demo.arrive(__k, 9, 0)"); pg.wait_for_timeout(100)
    vans = pg.evaluate('crewN')
    pg.evaluate("demo.arrive(__k, 9, 0); demo.arrive(__k, 12, 0)"); pg.wait_for_timeout(100)
    check('burst: one van for a burst of arrivals (%d), not one per answer (%d)' % (vans, pg.evaluate('crewN')), vans == 1 and pg.evaluate('crewN') == 1)
    check('burst: people walk, at most 8 at once (%d)' % pg.evaluate("document.querySelectorAll('#life > .walker').length"), 0 < pg.evaluate("document.querySelectorAll('#life > .walker').length") <= 8)
    pg.screenshot(path=str(out / 'story-5-burst.png'))
    # --- city services: a police car to a refused read, an ambulance to a failed one, a garbage truck to a deleted class ---
    pg.evaluate("demo.fail('Win32_Service'); demo.fail('Win32_Process', 'timeout'); demo.remove(D.namespaces[0].name, 'Win32_Fill1')"); pg.wait_for_timeout(100)
    kinds = pg.evaluate("[...document.querySelectorAll('#life .svc')].map(g => g.getAttribute('class').split(' ')[1]).sort()")
    check('services: a police car, an ambulance and a garbage truck drive out (%s)' % kinds, kinds == ['ambulance', 'garbage', 'police'])
    pg.evaluate("demo.fail('Win32_Service')"); pg.wait_for_timeout(50)
    check('services: one police car a building, not one per answer', pg.evaluate("document.querySelectorAll('#life .svc.police').length") == 1)
    pg.evaluate('showServices()'); pg.wait_for_timeout(100)
    said = pg.text_content('#liveSay')
    check('services: the panel says each count (%s)' % said, 'City services: 1 building denied access, 1 couldn' in said and '1 boarded up' in said and 'transit line' in said)
    check('services: the panel lists the buildings and the lines, focus on its heading', pg.evaluate("['Win32_Service', 'Win32_Process', 'Win32_Fill1'].every(n => [...side.querySelectorAll('[data-b]')].some(x => x.textContent.startsWith(n))) && side.querySelectorAll('[data-l]').length === Math.min(M.lines.length, LIST_PAGE) && document.activeElement.classList.contains('bh')"))
    pg.screenshot(path=str(out / 'story-5c-services.png'))
    pg.wait_for_function('svcN === 0', timeout=15000)
    check('services: then they drive back to the yard', pg.evaluate("document.querySelectorAll('#life .svc').length") == 0)
    # heat on a building on a corner lot, through the traffic reading: it marks the cross street it faces hot
    check('blocks: heat on a corner lot marks its cross street hot', ev(pg, """(() => { const b = M.blds.find(b => !b.gone && b.d.segs[b.sg].axis === 'v' && b.heat < 20); if (!b) return false;
      demo.on(); applyTraffic({ perf: { ...D.perf, [b.c.n]: { metric: 'CPU %', load: 60, top: [] } } });
      const r = M.rows.find(r => r.d === b.d && r.sg === b.sg); return b.heat === 60 && r.axis === 'v' && r.hot === true; })()"""))
    pg.close()
    # --- a new namespace: a town in free ground, a road to the nearest town, a crew, then every building rises; nothing moves ---
    pg = page(br)
    nb = pg.evaluate('M.blds.length'); SN = "M.blds.slice(0, %d).map(b => [b.c.n, b.i0, b.i1, b.j0, b.j1].join(',')).join(';')" % nb
    snap = pg.evaluate(SN + " + '|' + M.towns.map(t => [t.ns.name, t.i0, t.j0, t.i1, t.j1].join(',')).join(';') + '|' + M.coast(40) + '|' + M.coast(300)")
    nt, nr = pg.evaluate('[M.towns.length, M.roads.length]')
    pg.evaluate("demo.town('root\\\\DemoTown', 14)"); pg.wait_for_timeout(200)
    check('town: one more town, one more road', pg.evaluate('[M.towns.length, M.roads.length]') == [nt + 1, nr + 1])
    check('town: a town that appears later has a square, segments with an extent, a zebra at each west mouth, its street a road once it has a building', ev(pg, "(T => M.squares.some(s => s.d.town === T) && M.rows.filter(r => r.d.town === T).every(r => r.i1 > r.i0 && r.j1 > r.j0) && M.rows.filter(r => r.d.town === T && r.axis === 'h' && !r.ave && r.i0 === r.d.i0).every(r => M.cross.some(c => c.mouth && c.row === r)) && M.rows.filter(r => r.d.town === T && !r.ave).every(r => !(r.fixed || r.d.rowN && r.d.rowN[r.sg]) || [...M.net.cells.values()].some(c => c.row === r)))(M.towns[M.towns.length - 1])"))
    check('town: nothing that stood moved, and the coast is where it was', pg.evaluate(SN + " + '|' + M.towns.slice(0, %d).map(t => [t.ns.name, t.i0, t.j0, t.i1, t.j1].join(',')).join(';') + '|' + M.coast(40) + '|' + M.coast(300)" % nt) == snap)
    check('town: clear of every other town and of the sea', pg.evaluate("(T => M.towns.slice(0, -1).every(o => T.i0 >= o.i1 + 10 || T.i1 <= o.i0 - 10 || T.j0 >= o.j1 + 10 || T.j1 <= o.j0 - 10) && T.j1 < M.wj && T.i0 > 0 && T.j0 > 0)(M.towns[M.towns.length - 1])"))
    check('town: it is said, with its road', 'New town' in pg.text_content('#liveSay') and 'A road joins it' in pg.text_content('#liveSay'))
    check('town: it joins the road network with only Kenney pieces, none side by side', pg.evaluate("M.net.bad.length === 0 && [...M.net.cells.values()].some(c => c.i >= M.towns[M.towns.length - 1].i0 && c.i <= M.towns[M.towns.length - 1].i1)"))
    check('town: still one yard, apart from the new town too, and the buildings are in the painter order', pg.evaluate("M.yards.length === 1 && " + APART + " && M.items.every((o, k, a) => !k || a[k - 1].k <= o.k + 1e-9)"))
    pg.evaluate("(T => { const [x, y] = P((T.i0 + T.i1) / 2, (T.j0 + T.j1) / 2); vb.w = 1500; vb.h = vb.w * innerHeight / innerWidth; vb.x = x - vb.w / 2; vb.y = y - vb.h / 2; setVB(); })(M.towns[M.towns.length - 1])")
    pg.wait_for_timeout(700); pg.screenshot(path=str(out / 'story-6-town-rising.png'))
    pg.wait_for_function("M.blds.filter(b => b.d.ns.name === 'root\\\\DemoTown').every(b => !b.rising && !b.frame && b.h === b.fl * FL)", timeout=12000)
    pg.screenshot(path=str(out / 'story-7-town.png'))
    pg.wait_for_function("crewN === 0", timeout=10000)
    check('town: every building stands at full height at the end, and the crew drove home', True)
    pg.evaluate("window.__says = []; new MutationObserver(m => __says.push(...m.map(r => r.target.textContent))).observe(document.querySelector('#liveSay'), { childList: true, characterData: true, subtree: true })")
    pg.evaluate("applyActivity({ spaces: [{ ns: 'root\\\\DemoTown', t: 'deleted' }] })"); pg.wait_for_timeout(200)
    check('town: a deleted namespace is said once for the town, not once for each building (%s)' % pg.evaluate('__says.length'), pg.evaluate('__says.length') == 1)
    check('town: a deleted namespace boards its whole town up', pg.evaluate("M.blds.filter(b => b.d.ns.name === 'root\\\\DemoTown').every(b => b.boarded)"))
    # a city switch mid-crew: the layer is clear, no crew is counted, nothing is left half built
    pg.evaluate("demo.create(D.namespaces[0].name, 'Win32_SwitchMe', 'Win32_Service')"); pg.wait_for_timeout(150)
    pg.evaluate("showTab(tab === 'windows' ? 'configmgr' : 'windows')"); pg.wait_for_timeout(300)
    check('switch: a city switch ends the crews and clears the layer', pg.evaluate("crewN === 0 && document.querySelector('#life').children.length === 0"))
    pg.evaluate("showTab(tab === 'windows' ? 'configmgr' : 'windows')"); pg.wait_for_timeout(300)
    check('switch: back again, the building that was going up stands finished', pg.evaluate("(b => !!b && !b.rising && b.h === b.fl * FL)(M.by.get(D.namespaces[0].name + '|Win32_SwitchMe'))"))
    pg.close()
    # --- reduced motion: the end state at once, no sprites ---
    pg = page(br, reduced_motion='reduce')
    pg.evaluate("demo.create(D.namespaces[0].name, 'Win32_DemoR', 'Win32_Service')")
    check('reduced motion: the building stands at full height at once, no crew, no people',
          pg.evaluate("(b => b.h === b.fl * FL && !b.rising && crewN === 0 && document.querySelectorAll('#life *').length === 0)(M.by.get(D.namespaces[0].name + '|Win32_DemoR'))"))
    check('reduced motion: it is still said', 'Win32_DemoR' in pg.text_content('#liveSay'))
    pg.evaluate("demo.fail('Win32_Service'); showServices()")
    check('reduced motion: no police car, and the services panel still lists the building', pg.evaluate("svcN === 0 && !document.querySelector('#life .svc') && [...side.querySelectorAll('[data-b]')].some(x => x.textContent.startsWith('Win32_Service'))"))
    pg.evaluate("(b => { selectBuilding(b); openInterior(b); })(M.blds[0])"); pg.wait_for_timeout(200)
    check('reduced motion: the cars on the street stand still', pg.evaluate("[...document.querySelectorAll('#interior .street-line i')].every(i => getComputedStyle(i).animationName === 'none')"))
    pg.evaluate('closeInterior()')
    pg.evaluate("document.body.classList.add('life')"); pg.evaluate("demo.on()")
    k = pg.evaluate("actKey(M.blds.find(b => b.c.n === 'Win32_Process'))")
    pg.evaluate("(k => { const b = M.by.get(k); const [x, y] = P((b.i0 + b.i1) / 2, (b.j0 + b.j1) / 2); vb.w = 700; vb.h = vb.w * innerHeight / innerWidth; vb.x = x - vb.w / 2; vb.y = y - vb.h / 2; setVB(); demo.arrive(k, 3, 2); })(%r)" % k); pg.wait_for_timeout(200)
    check('reduced motion: arrivals show as a marker at the door (%s)' % pg.evaluate("[...document.querySelectorAll('#life text')].map(t => t.textContent)"), pg.evaluate("[...document.querySelectorAll('#life text')].some(t => t.textContent.includes('+3'))") and pg.evaluate("document.querySelectorAll('#life > .walker').length") == 0)
    check('reduced motion: it says why, once, and how to show motion anyway', 'Animation effects are off' in pg.text_content('#toast') and 'Settings' in pg.text_content('#toast'))
    pg.screenshot(path=str(out / 'story-8-reduced-marker.png'))
    # Settings: Animation effects starts off (Windows says reduced), a slide switch turns it on, and that is kept
    pg.click('#tSettings'); pg.wait_for_timeout(150)
    check('settings: Animation effects starts off here, because the system asks for reduced motion', pg.get_attribute('#swAnim', 'aria-checked') == 'false' and 'Windows has animation effects off' in pg.text_content('#animHint'))
    gfx = pg.text_content('#gfxHint')
    check('settings: Graphics says what the window draws with (%s)' % gfx[:90], gfx.startswith(('Software: ', 'Hardware: ', 'WebGL not available')) and 'threads' in gfx and pg.is_visible('#copyGfx'))
    pg.screenshot(path=str(out / 'story-9-settings.png'))
    pg.click('#swAnim'); pg.wait_for_timeout(100)
    check('settings: the switch turns animation on, says so, and keeps it', pg.get_attribute('#swAnim', 'aria-checked') == 'true' and pg.evaluate("store('cimcity-animations')") == 'on' and not pg.evaluate("document.body.classList.contains('calm')") and 'Animation effects on' in pg.text_content('#liveSay') and pg.is_visible('#animSystem'))
    pg.click('#closeSettings'); pg.wait_for_timeout(100)
    pg.evaluate("demo.arrive(%r, 2, 0)" % k); pg.wait_for_timeout(150)
    check('settings: with animation on, people walk even though the system asked for reduced motion', pg.evaluate("document.querySelectorAll('#life > .walker').length") > 0)
    pg.click('#tSettings'); pg.click('#animSystem'); pg.wait_for_timeout(100)
    check('settings: Use the Windows setting puts it back to off here', pg.get_attribute('#swAnim', 'aria-checked') == 'false' and pg.evaluate("document.body.classList.contains('calm')") and not pg.is_visible('#animSystem'))
    pg.click('#closeSettings')
    pg.evaluate("demo.load(70, 50)")
    check('weather: reduced motion, the sky changes at once', pg.evaluate("$('#weather').className") == 'smog' and pg.evaluate("getComputedStyle($('#weather')).transitionDuration") == '0s')
    pg.close()
    # --- weather: the machine's CPU as the sky, free memory as a water tower, in words in the legend; made-up readings ---
    pg = page(br)
    pg.evaluate("demo.load(8, 40)")
    check('weather: a calm machine is a clear sky, no layer', pg.evaluate("$('#weather').className") == 'clear' and not pg.is_visible('#weather'))
    pg.evaluate("demo.load(82, 71)")
    say = pg.text_content('#wxSay')
    check('weather: a busy CPU is smog over the map, in words in the legend (%s)' % say, pg.evaluate("$('#weather').className") == 'smog' and 'CPU 82%, memory 71% used (22.7 of 32.0 GB)' in say)
    check('weather: the layer is aria-hidden and takes no clicks', pg.get_attribute('#weather', 'aria-hidden') == 'true' and pg.evaluate("getComputedStyle($('#weather')).pointerEvents") == 'none')
    check('weather: a reading says nothing aloud', 'CPU' not in pg.text_content('#liveSay'))
    check('weather: the side panel says the same words as the legend (%s)' % pg.text_content('#wxSide'), pg.text_content('#wxSide') == say)
    pg.evaluate("demo.load(95, 93)")
    check('weather: one reading at 90%+ is not a storm yet', pg.evaluate("$('#weather').className") == 'smog')
    pg.evaluate("demo.load(96, 93)")
    check('weather: two in a row are a storm, and the water tower runs dry', pg.evaluate("$('#weather').className") == 'storm' and 'running dry' in pg.text_content('#wxSay'))
    pg.screenshot(path=str(out / 'story-10-weather-storm.png'))
    pg.evaluate("setTheme(false, false)")
    check('weather: the light theme keeps the storm and the words', pg.evaluate("$('#weather').className") == 'storm' and pg.is_visible('#wxSay'))
    pg.screenshot(path=str(out / 'story-11-weather-light.png'))
    pg.click('#wxBtn')
    check('weather: the Weather button turns the sky off, keeps the words and the focus', pg.get_attribute('#wxBtn', 'aria-pressed') == 'false' and not pg.is_visible('#weather')
          and 'CPU 96%' in pg.text_content('#wxSay') and pg.evaluate('document.activeElement.id') == 'wxBtn')
    pg.click('#wxBtn')
    check('weather: and on again', pg.is_visible('#weather'))
    pg.click('#tTraffic')
    check('weather: Traffic off clears the sky', not pg.is_visible('#weather'))
    pg.close()
    # --- weather from an export: the exporter's memory bytes, in the side panel ---
    pg = page(br)
    pg.evaluate("raw => { DATA.windows = normalize(raw); showTab('windows'); }", {'format': 'cimcity/1', 'machine': 'X', 'namespaces': [{'name': 'root\\cimv2', 'classes': [{'n': 'Win32_Processor', 'c': 1, 'p': []}]}],
                'perf': {'Win32_Processor': {'metric': 'CPU %', 'load': 30, 'top': []}, 'Win32_PhysicalMemory': {'metric': 'Memory used %', 'load': 50, 'top': [], 'used': 8589934592, 'total': 17179869184}}})
    say = pg.text_content('#wxSide')
    check('weather: an export\'s memory bytes are in the side panel (%s)' % say, say == 'Cloudy: CPU 30%, memory 50% used (8.0 of 16.0 GB)')
    pg.close()
    br.close()
print(f'{passed[0]} passed, {len(fails)} failed')
sys.exit(1 if fails else 0)
