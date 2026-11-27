# Town Blocks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Lay every quarter out as blocks:
- streets with houses on both sides;
- cross streets and crossroads;
- park blocks;
- lamps;
- later, cul-de-sac pockets and wide bends.

The goal replaces the stack of one-sided rows.

**Architecture:**
- **Data model.** `makeParcel` stops emitting bands. It emits street segments (`segs`), block faces (`faces`) and lots that know which segment they face (`{ at, face, sg }`).
- **Consumers.** Everything downstream reads segments and lots, never `j + LOT`:
  - `fillDistrict`, `roadNet`, `addBuilding` and `fitLot`;
  - `growCity`, traffic heat, park strips and lamps.
- **Routes.** `routePoints` becomes `drive()` legs over the road network.
- **Rollout.** Three PRs:
  1. Grid blocks, parks, lamps and routes. This plan details it.
  2. Pockets, in outline.
  3. Wide bends, in outline.

**Tech Stack:** One-page JS map in `web/index.html`, built by `web/build.py`. Playwright checks in Python (`tests/story.py`, `live.py`, `smoke.py`, `zoom.py`, `a11y.py`).

**Spec:** `docs/superpowers/specs/2026-11-27-town-blocks-design.md`

## Global Constraints

- **Lattice.** Roads are 2-tile Kenney cells on even corners, and no two roads run side by side. `M.net.bad` stays `[]` on every map.
- **Determinism.** The layout reads only namespace and class names, and live counts never move a lot. The `SNAP` test (story.py:23) keeps holding.
- **Streets need buildings.** An east–west segment becomes road only once a building faces it (`d.rowN[sg]`). Cross streets are fixed structure and always road.
- **Fill.** Houses are 60% or more of the house-face lots in every quarter. Park share is at most 0.25 on the FLAT fixture.
- **No new files or dependencies** in `web/`. The map stays one file.
- **Python and the console.** Python is `C:\Program Files\Python312\python.exe`. Run the suites with `$env:PYTHONIOENCODING='utf-8'`, because the console is cp1252.
- **Build first.** Build before each test run: `python web/build.py`.
- **Git.** Push with `git push origin HEAD:refs/heads/<branch>`.
- **Render before each PR.** Render `root\wmi` (scratchpad `wmi.json`) and the sample city, and show the owner before opening the PR.

## Review Focus

1. **A one-class quarter, and a quarter narrower than 2 blocks:** no cross street, still double-sided, still connected. Pinned in Task 1.
2. **A class grown live into the last spare lot of a face whose segment isn't road yet:** the segment becomes road, joins the network, and the park strip under it goes. Pinned in Task 3.
3. **A shelf whose estates differ in depth by several pairs:** padding is whole park pairs, and the bottom pair's lots and spare lots move down with it. Pinned in Task 2.
4. **A route to a building on a corner lot facing a cross street:** the route ends at that building's front, on asphalt. Pinned in Task 5.
5. **Heat on a building facing a cross street:** it marks that cross segment hot, not an east–west row. Pinned in Task 3.

---

## PR 1: grid blocks, parks, lamps, routes

Branch: `feat/48-town-blocks`, from `main`. Commit the spec and this plan as the branch's first commit.

### Geometry (all tasks use these numbers)

**Vertical.** Distances are measured from the estate's top edge `j0`.

- **Square:** `0..4`. It is unchanged, and `mastOf` still works.
- **Street S0:** `4..6`.
- **Pair k** (k = 0 … n−1):
  - the up-facing lot row (face 3) is at `6+6k .. 8+6k`;
  - the down-facing lot row (face 1) is at `8+6k .. 10+6k`.
- **Street S(k+1):** `10+6k .. 12+6k`, for k < n−1.
- **Bottom:** the last pair's down-facing row faces the avenue below.
- **Depth:** `d = 6n + 4`.

**Horizontal.**
- **Blocks:** `nb` blocks of `bw` lots each, with a 2-tile cross street between neighbouring blocks.
- **Width:** `w = 2·bw·nb + 2·(nb − 1)`.
- **Block edges:** block `b` starts at `di = b·(2·bw + 2)`.
- **Cross streets:** cross street `b` (between blocks b and b+1) covers `di .. di+2`, with `di = b·(2·bw + 2) + 2·bw`. It runs from `4` (S0's top) to `d`, where it meets the avenue.

**Faces.** A face is the `bw` lots of one lot row in one block. The two end lots of a face that sit next to a cross street face that cross street: face 0 (+i) or face 2 (−i). Their `sg` is the cross street's segment.

**Segments.** `{ axis: 'h'|'v', i0, j0, i1, j1, ave: bool, fixed: bool }`, relative to the estate, in tiles.
- **East–west segments.**
  - There is one per street line per block: `i0..i1` is the block's width, plus half of each neighbouring cross street, so they meet.
  - The bottom line's segments lie on the avenue: `j0 = d`, `j1 = d + 2`, `ave: true`.
- **Cross segments:** one per cross street per pair gap, with `fixed: true`.

**Lot.** `{ at: [di, dj], face: 0..3, sg }`. Its front, in world tiles:
- face 1: `[i + 1, j + 3]`
- face 3: `[i + 1, j − 1]`
- face 0: `[i + 3, j + 1]`
- face 2: `[i − 1, j + 1]`

Here `i = d.i0 + di` and `j = d.j0 + dj`.

---

### Task 1: Grid geometry in `makeParcel`

**Files:**
- Modify: `web/index.html:1066-1112`. That's the `makeParcel` block, plus `lotAt` and `rowJ` at 1126-1128, which are deleted.
- Test: `tests/story.py`. Add the checks after the FLAT check, at about line 172.

**Interfaces:**
- Produces: `makeParcel(ns, surf, name, kind, area)`, returning everything it returns today, except:
  - Removed: `bands` and `wl`. `rows` becomes the pair count `n`.
  - Added:
    - `segs: Seg[]`
    - `faces: { sg, lots: Lot[], kind: 'house'|'spare'|'park', s?: street, name?: string }[]`
    - `bw`, `nb`, `pairs`
  - `lots: Map<class, Lot>`
  - `spareLots: Lot[]`
  - `slots` stays parallel to `spareLots`.
  - `w`, and `d = 6·pairs + 4`.
- Produces: `frontOf(d, lot) -> [i, j]` (world tiles, per the table above), and `PAIR = 6`.

- [ ] **Step 1: Write the failing tests.** Use the `c = (n, base)` fixture helper from story.py:160.

```python
GRID = """(() => { const c = (n, base) => ({ n, chain: [{ n: 'R' }, { n: 'M' }, { n: base }, { n }], external: '', kids: [], p: [] });
  const mk = (N, per) => makeParcel({ name: 'root\\\\G' }, Array.from({ length: N }, (_, k) => c('G_Q' + k, 'G_B' + Math.floor(k / per))), 'G', 'city', true);
  const big = mk(300, 12), one = mk(1, 1), thin = mk(6, 6);
  const ok = p => p.d === 6 * p.pairs + 4 && p.w === 2 * p.bw * p.nb + 2 * (p.nb - 1) && p.bw >= 4 && p.bw <= 7;
  const twoSided = p => p.segs.filter(s => s.axis === 'h' && !s.ave && s.j0 > 4).every(s => p.faces.some(f => f.sg === p.segs.indexOf(s) && f.lots.some(l => l.face === 1)) && p.faces.some(f => f.sg === p.segs.indexOf(s) && f.lots.some(l => l.face === 3)));
  const corners = p => [...p.lots.values()].filter(l => p.segs[l.sg].axis === 'v').every(l => l.face === 0 || l.face === 2);
  const oneStreetAFace = p => p.faces.every(f => new Set(f.lots.map(l => [...p.lots].find(([, x]) => x === l)?.[0]).filter(Boolean).map(streetOf)).size <= 1);
  return [ok(big) && ok(one) && ok(thin), big.nb >= 2 && big.segs.some(s => s.axis === 'v' && s.fixed), one.nb === 1 && !one.segs.some(s => s.axis === 'v'), corners(big), oneStreetAFace(big), big.spareLots.length >= Math.max(3, Math.ceil(300 * .15))]; })()"""
grid = pg.evaluate(GRID)
check('blocks: depth 6n+4, width of whole blocks and cross streets, 4 to 7 lots a face', grid[0])
check('blocks: a big quarter has fixed cross streets', grid[1])
check('blocks: a one-class quarter is one block, no cross street', grid[2])
check('blocks: a lot beside a cross street faces it', grid[3])
check('blocks: one class street a face', grid[4])
check('blocks: spare lots are 15% of the classes, 3 at least', grid[5])
```

Also check that the two-sided rule holds: `twoSided(big)`. Add it as a seventh element.

- [ ] **Step 2: Build and run, and see them fail.** Run `python web/build.py; python tests/story.py`. Expected: the `blocks:` checks FAIL, because `pairs` and `segs` are undefined.

- [ ] **Step 3: Implement it in `makeParcel`.** Keep the existing street grouping, the landmark ordering, `pack`/`minRow`, close keys and the packed groups.
  - **Small streets.** In PR 1, small streets (closes, and packed groups alike) are named class streets that fill faces. A close's base name drops the " Close" suffix. Pockets bring closes back in PR 2.
  - **Choosing `bw` and `nb`.** For `bw` from 4 to 7:
    - set `nb = max(1, round(sq / bw))`;
    - count faces as `Σ ceil(len / bw)` over the class streets in order, then add the spare faces;
    - set `pairs = max(1, ceil(faces / (2·nb)))`;
    - count empty lots as `pairs · 2 · nb · bw − (classes + spare)`.

    Take the `bw` with the fewest empty lots; on a tie, the wider one. When `nb = 1`, a thin quarter, there are no cross streets.
  - **Face order** (reading order):
    - for each pair k, the up row then the down row;
    - within each row, block 0 → nb−1.

    Class streets take whole faces in order. Spare faces follow, and any face left over is `kind: 'park'`.
  - **Spare lots.** `spareLots` are the lots of the spare faces, in order: whole faces, at least `max(3, ceil(count · .15))` lots.
  - **Facing.** Set each lot's `face` and `sg` per the Geometry section, corner lots included.

- [ ] **Step 4: Run again.** Expected: the `blocks:` checks PASS. Other checks that read `bands` fail, and Tasks 3 and 6 fix them.

- [ ] **Step 5: Commit.** Message: `feat(map): quarters are blocks of two-sided streets (#48)`.

### Task 2: Park pairs and an interior park (`padParcel`)

**Files:**
- Modify: `web/index.html:1194-1201` (`padParcel`), and the end of `makeParcel` for the interior park.
- Test: `tests/story.py`.

**Interfaces:**
- Consumes: from Task 1, `faces`, `pairs`, `segs`, `lots` and `spareLots`.
- Produces: `padParcel(d, to)` adds `(to − d.d) / 6` park pairs above the last pair. It moves the last pair's lots, spare lots and segments (the bottom line included) down by `6·n`. It updates `pairs` and `d.d`.
- Produces: in a quarter with `pairs·nb >= 8`, one block chosen by `hsh(name) % (pairs·nb)` (not pair 0 and not the last pair) gives both of its faces to `kind: 'park'`. Its classes move on in reading order.

- [ ] **Step 1: Write the failing tests.**

```python
PADS = """(() => { const T = makeTown({ name: 'root\\\\P', classes: Array.from({ length: 900 }, (_, k) => ({ n: (k < 600 ? 'A_' : 'Z_') + 'Q' + k, chain: [{ n: 'R' }, { n: 'M' }, { n: 'B' + (k >> 3) }, { n: (k < 600 ? 'A_' : 'Z_') + 'Q' + k }], external: '', kids: [], p: [] })) });
  const ds = T.estates; return [ds.every(d => d.d === 6 * d.pairs + 4), ds.every(d => [...d.lots.values(), ...d.spareLots].every(l => l.at[1] + 2 <= d.d)),
    ds.some(d => d.faces.some(f => f.kind === 'park')), ds.filter(d => d.pairs * d.nb >= 8).every(d => d.faces.filter(f => f.kind === 'park').length >= 2)]; })()"""
pads = pg.evaluate(PADS)
check('parks: padded estates stay whole pairs deep', pads[0])
check('parks: no lot below its estate after padding', pads[1])
check('parks: padding is park faces, not strips', pads[2])
check('parks: a quarter of 8+ blocks has a park block', pads[3])
```

- [ ] **Step 2: Run it, and see it fail.**
- [ ] **Step 3: Implement `padParcel` and the interior park.**
- [ ] **Step 4: Run it, and see it pass.**
- [ ] **Step 5: Commit.** Message: `feat(map): park blocks, not park strips (#48)`.

### Task 3: World streets, roads and buildings from segments

**Files:**
- Modify `web/index.html`:
  - `fillDistrict`, 1419-1453;
  - `roadNet` rows, at 1353 and 1364;
  - `row.hot`, at 1540;
  - `addBuilding`, 1630-1640;
  - the park strips, at 1782, 2309 and 4662;
  - `growCity` and `fitLot`, 4237-4262;
  - the heat update, at 4729-4730.
- Test: `tests/story.py` and `tests/live.py:1154`.

**Interfaces:**
- Consumes:
  - from Task 1, `segs`, `faces`, `lots`, `spareLots` and `frontOf`;
  - from Task 2, the padded geometry.
- **Rows.** `m.rows` entries become `{ d, sg, axis, i0, j0, i1, j1, s, close: null, ave, fixed, hot }`, in world tiles, one per segment.
- **Road cells.** `roadNet` puts the cells of `[r.i0, r.j0, r.i1, r.j1]` when `r.fixed || d.rowN[r.sg]`. An `ave` segment marks the avenue cells it lies on as its own: `c.row = r`, as line 1364 does today.
- **Buildings.**
  - `addBuilding(m, c, d, s, lot)` replaces the `i, j` arguments. It sets `b.sg = lot.sg`, `b.front = frontOf(d, lot)` and `d.rowN[lot.sg]++`.
  - Delete `b.rowJ`. Its readers use `b.sg` (and `b.d`) instead.
- **Live growth.** `fitLot(b, lot, n, q, fresh)` keeps today's quarter split for 2–4 buildings in one lot. Each of those buildings keeps the lot's front.
- **Zebras.** `m.cross` keeps a zebra where an east–west segment's `i0 === 0` meets the west avenue (`aveC(d).w`). That is unchanged, so `lcCross` stays as it is.
- **Labels.** Each class street is named once, on its first face, centred on that face's lots. `room = bw · 2 − .6`.

- [ ] **Step 1: Write the failing tests.** They run on the sample city `M`.

```python
check('blocks: every street segment with houses has houses on both sides, or is a quarter edge', pg.evaluate("""M.rows.filter(r => r.axis === 'h' && !r.ave && r.j0 > r.d.j0 + 4 && M.blds.some(b => b.d === r.d && b.sg === r.sg)).every(r => { const bs = M.blds.filter(b => b.d === r.d && b.sg === r.sg); return bs.some(b => b.front[1] < b.j0) && bs.some(b => b.front[1] > b.j1) || M.blds.filter(b => b.d === r.d).length < 2 * r.d.bw; })"""))
check('blocks: a quarter 2+ blocks wide has crossroads', pg.evaluate("M.districts.filter(d => d.nb >= 2).every(d => [...M.net.cells.values()].some(c => (c.piece === 'cross' || c.piece === 'T') && c.i > d.i0 && c.i < d.i1 && c.j > d.j0 && c.j < d.j1))"))
check('blocks: the road network is one part, all Kenney pieces', pg.evaluate("M.net.bad.length === 0"))
check('blocks: heat on a corner lot marks its cross street', pg.evaluate("(b => !b || (b.heat = 60, M.rows.find(r => r.d === b.d && r.sg === b.sg).axis === 'v'))(M.blds.find(b => b.d.segs[b.sg].axis === 'v'))"))
```

Rewrite the old row-shaped checks to segments. The targets are story.py:48-56 (ROWS), 66-74 (ROADS), 90-91, 108, 110, 153, 174, 178, 203 and 289:
- **ROWS** becomes:
  - a segment's buildings are one class street, except a cross segment's corner lots;
  - every segment lies inside its estate (an `ave` segment lies on the avenue);
  - one square at each estate's head;
  - no building is on a road cell.
- **ROADS[1]** becomes `M.rows.filter(r => r.axis === 'h' && !r.ave).every(r => (r.j0 - r.d.j0 - 4) % 6 === 0)`, named `'roads: streets every 6 tiles (a pair of lot rows between)'`.
- **ROADS[2]**: a bottom-row building's `front[1] === d.j1 + 1`.
- **ROADS[4]**: drop it. PR 2 restores closes.
- **153**: a close road ending at its turning head. Drop it in PR 1, and PR 2 restores it.
- **203**: it becomes `Math.hypot(b.front[0] - fx, b.front[1] - fy) < .01`, where `fx` and `fy` are `frontOf(b.d, b.d.spareLots[b.slot])`.
- **289**: a later town has a square, segments with an extent, and a zebra at each west mouth. Its street becomes a road once it has a building.
- **live.py:1154**: find the row with `r.d === b.d && r.sg === b.sg`.

Add the Review Focus 2 test after story.py:186 ("create: it stands in a spare lot"):

```python
check('create: the first building on a face makes its street a road, joined, its park strip gone', pg.evaluate("(b => !!M.net.cells.get(ckey(Math.floor(b.front[0] / 2) * 2, Math.floor(b.front[1] / 2) * 2)) && M.net.bad.length === 0 && !M.lc.some(o => o.strip && o.row.d === b.d && o.row.sg === b.sg))(M.blds[M.blds.length - 1])"))
```

- [ ] **Step 2: Run it, and see the new and rewritten checks fail.**
- [ ] **Step 3: Implement the interfaces above.** Trees:
  - **Park faces:** the park tile plus 3 trees per lot, as today's "park past the houses".
  - **Empty lots in a house face:** the same.
  - **Shrubs:** before a lot's front, which follows `face`. A suburb puts 2 shrubs in each front yard. A city lot gets a planter on every third, when `hsh(c.n) % 3 === 0`.
- [ ] **Step 4: Run the whole of story.py.** Expected: 0 failures, except the lamp check (Task 4) and the FLAT check (Task 6).
- [ ] **Step 5: Commit.** Message: `feat(map): streets, roads and buildings come from block segments (#48)`.

### Task 4: Lamps

**Files:**
- Modify: `web/index.html:1447-1448`.
- Test: `tests/story.py:154`.

**Interfaces:**
- Consumes: `m.rows` from Task 3 and `M.net.cells`.
- Produces lamps:
  - **Along streets.** Along each east–west road segment, a lamp every 4 tiles from `i0`. It stands on the upper curb (`j0 − .08`) in even blocks and on the lower curb (`j1 + .08`) in odd blocks.
  - **At crossings.** At each `cross` or `T` cell inside an estate, one lamp `.08` outside each corner that has no arm on either side.

- [ ] **Step 1: Replace check 154.**

```python
check('quarters: every lamp stands on a curb beside a road, never on one', pg.evaluate("M.trees.filter(t => t.lamp).every(t => { const on = (i, j) => M.net.cells.has(ckey(Math.floor(i / 2) * 2, Math.floor(j / 2) * 2)); return !on(t.i, t.j) && [[.3, 0], [-.3, 0], [0, .3], [0, -.3]].some(([a, b]) => on(t.i + a, t.j + b)); })"))
check('quarters: crossroads have lamps', pg.evaluate("[...M.net.cells.values()].filter(c => c.piece === 'cross' && M.districts.some(d => c.i > d.i0 && c.i < d.i1 && c.j > d.j0 && c.j < d.j1)).every(c => M.trees.some(t => t.lamp && Math.abs(t.i - c.i - 1) < 1.3 && Math.abs(t.j - c.j - 1) < 1.3))"))
```

- [ ] **Step 2: Run it, and see it fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run it, and see it pass.**
- [ ] **Step 5: Commit.** Message: `feat(map): lamps along both curbs and at crossroads (#48)`.

### Task 5: Routes on the road network

**Files:**
- Modify: `web/index.html:2862-2884` (`routePoints`).
- Test: `tests/story.py`, next to the route checks. Find them with `grep -n "route" tests/story.py`.

**Interfaces:**
- Consumes: `drive(a, b) -> [i, j][]` (web/index.html:4271) and `b.front`.
- Produces: `routePoints(stops)` returns `[gate, ...drive(gate, s0.front), ...drive(s0.front, s1.front).slice(1), …]`. `gate = gateOf(town)`. `showRoute` is unchanged.

- [ ] **Step 1: Write the failing test.** This is Review Focus 4.

```python
check('route: every leg is on a road, to a corner-lot building too', pg.evaluate("(() => { const b = M.blds.find(b => b.d.segs[b.sg].axis === 'v' && routeStops(b).length >= 2) || M.blds.find(b => routeStops(b).length >= 2); const pts = routePoints(routeStops(b)); return pts.slice(1, -1).every(p => M.net.cells.has(ckey(Math.floor(p[0] / 2) * 2, Math.floor(p[1] / 2) * 2))); })()"))
```

- [ ] **Step 2: Run it, and see it fail.** The old west-gap path crosses lots.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run it, and see it pass.** Check the console too: there must be no "No road from" errors.
- [ ] **Step 5: Commit.** Message: `fix(map): a route drives the road network (#48)`.

### Task 6: FLAT numbers, the whole suite, the render and the PR

**Files:**
- Test: `tests/story.py`:
  - FILL at 158, which becomes house lots ÷ lots of `kind: 'house'` faces;
  - FLAT at 162-172. In it, `bands` becomes `faces`, closes are counted as 0 for PR 1, and `deep` becomes `pairs`;
  - LONG at 152, when it reads `bands`.

- [ ] **Step 1: Rewrite FILL, FLAT and LONG.**
  - FLAT asserts `not lowFill and park <= .25`. `park` is park faces ÷ all faces.
  - LONG asserts that a long street takes faces of its own, and that the first face of the landmark's street is face 0.
- [ ] **Step 2: Run every suite.**
  - `python tests/story.py`, `python tests/live.py`, `python tests/zoom.py` and `python tests/smoke.py`.
  - Expected: 0 failures in story and zoom.
  - Locally, live has had 3–4 timing failures that differ between runs, smoke loses its connection to its local server, and a11y needs axe installed. CI is authoritative for those three.
- [ ] **Step 3: Render.** Use `shot.py` and `measure.py` from the scratchpad, loading `wmi.json`. Render:
  - `root\wmi` and the sample city, each at town and close zoom;
  - `measure.py`'s numbers: deepest quarter, fill, park share and crossroads per quarter.

  Send the screenshots to the owner (SendUserFile) and wait for the owner's go-ahead.
- [ ] **Step 4: Commit, push and open the PR.**
  - Push: `git push origin HEAD:refs/heads/feat/48-town-blocks`.
  - PR title: `feat(map): towns are blocks, not rows (#48)`.
  - The body includes the renders, and the PR stays open on #48.

---

## PR 2: pockets and wide bends (one PR, at the owner's request, 2026-11-27)

**Branch:** `feat/48-pockets-bends`. It is cut from `feat/48-town-blocks` while PR #57 auto-merges. Once #57 is on main, rebase onto main with `git rebase --onto main feat/48-town-blocks`.

**Owner decision:** cul-de-sacs (spec §6) and wide bends (spec §7) ship together.

### Pocket geometry (Tasks 7 and 8 use these numbers)

A **pocket zone** takes 4 whole pairs, from street line `p0` to street line `p0 + 4`. Inside it, `r` is the distance down from the zone's top: `r = dj − (6 + 6·p0)`. The zone is `6·4 − 2 = 22` tiles deep.

**Rows, top to bottom** (`r`):

| r | What |
|---|---|
| 0–2 | park gap |
| 2–10 | upper closes |
| 10–12 | collector |
| 12–20 | lower closes |
| 20–22 | park gap |

The zone drops the east–west street lines `p0+1 … p0+3`, and drops the cross segments of pairs `p0 … p0+3`. Cross streets above and below the zone end in a T at lines `p0` and `p0+4`.

**The collector** is a `fixed` segment, `kind: 'collector'`. It has two parts:
- **Across:** `i 0 … w−2`, `r 10–12`. It meets the west avenue.
- **Down:** `i w−4 … w−2`, `r 10 … 22`. It meets street line `p0+4`.

The corner cell `(w−4, r 10)` is a bend. The 2-tile column `w−2 … w` beside the down leg is park, so the leg never runs beside the east avenue. Whatever street segment the leg meets on line `p0+4` becomes `fixed`.

**Comb slots.** There are `nc = floor((w − 6) / 6)` slots. For slot `c`:
- **Stub** (a close's road), `i 6c+2 … 6c+4`:
  - upper close: `r 2 … 10`, head (end piece) at `r 2–4`;
  - lower close: `r 12 … 20`, head at `r 18–20`.
- **Lots:** 4 on each side of the stub, 2 tiles apart in `r`.
  - West side: `at[0] = 6c`, `face 0`.
  - East side: `at[0] = 6c + 4`, `face 2`.
  - `sg` is the stub's segment.

Upper and lower stubs line up, so the collector gets cross pieces there.

**A close** is up to 8 houses on one stub. It is a segment with `kind: 'close'`, `close: { name, key }` and `head: true`. Like any east–west street, a close's segment becomes road only once a building faces it (`rowN`).

**Order.** Close keys come in close-key order, with today's fallback (close key, then family, then vendor, then corner). They fill:
1. upper slots west to east;
2. then lower slots;
3. then the next zone.

**A close off a close.** A key with more than 8 houses takes two slots, `c` and `c+1`, on the same side.
- **Link:** a `close` segment at `r 2–4` (upper; `r 18–20` for lower) from `i 6c+2` to `6c+10`. It joins stub `c`'s top to stub `c+1`.
- **Stub `c+1` (the branch):** runs `r 2 … 8` from the link, with its head at `r 6–8` (upper). It never reaches the collector, which leaves a 2-tile park gap at `r 8–10`.
- **First close** (stub `c`): its 4 west lots, plus its east lots at `r 4–10`, so 7 houses.
- **Branch:** its east lots at `r 2–8` (3), plus its west lots at `r 4–8` (2), so 5 houses. It is named `nth([base + ' Close'], 1)`.
- **More houses:** a key with more than 12 houses carries on in new 8-house closes.

**Where pockets apply.** A quarter gets pockets when `pack` is true (step 1's condition).
- The big streets' faces come first, filling pairs `0 … p0−1`.
- Then the zones, then the spare faces.
- `pairs` counts the zone pairs.
- A partly filled pair before a zone has its remaining faces as park.

Fill counts zone lots: zone houses ÷ zone lots, plus the house faces as before. It must stay at least 0.6.

**Labels.** One per close, on its stub. Use the existing label code with a vertical variant, or the head-end text centred over the stub. That choice is the builder's.

### Wide bend geometry (Task 9)

**Where.** A bend cell `C` gets a wide bend when all three hold:
- Both of its arm neighbours `A` and `B` are `straight` cells continuing along the arms.
- The fourth cell `D` (diagonal to `C`, inside the L) is not road.
- No building lot overlaps `D`.

The three cells `A`, `C` and `B` get `wide: { cx, cy }`. That is the arc centre: the corner of `D` farthest from `C`.

**Painting.** `roadPaint` draws one annulus between radius 2 and radius 4 about `(cx, cy)`, over 90°, in place of the three cells' asphalt. It adds:
- gutter and kerb bands on both rims, as the existing `bend` branch does;
- centre dashes along radius 3.

Cells that aren't wide are drawn unchanged.

**Corner lots.** Every estate gives up its two bottom outer corner lots to park:
- the down row's lot at `at[0] = 0`;
- the down row's lot at `at[0] = w − 2`.

These are the `D` cells of a town's bottom ring corners. A town's top corners have the square in `D`, so they are free. `makeParcel` holds both lots, like the interior park, and fill stays at least 0.6.

**Driving.** Where `drive()` passes through `A`, `C` and `B`, it replaces `C`'s centre point with 3 points on the radius-3 arc, at 22.5°, 45° and 67.5°. Every point stays on asphalt.

---

### Task 7: Pocket geometry in `makeParcel`

**Files:**
- Modify: `web/index.html`, `makeParcel` (~1071-1148).
- Test: `tests/story.py`, next to GRID.

**Interfaces:**
- Produces: segment kinds `'collector' | 'close'` on `segs` entries, plus `close: { name, key }` and `head: bool`.
- Produces: `d.zones: [{ p0, nc }]`.
- Produces: lots in zones, shaped `{ at, face, sg }` as elsewhere.
- Produces: `faces` entries of `kind: 'close'`, one per close, holding its lots (houses) and `name`.
- `pack === false` quarters are unchanged.

- [ ] **Step 1: Write the failing test.** POCKET uses the FLAT fixture (3,000 `XePkg_` classes), passed to `makeTown`, and adds one key of 14 houses: 14 classes `XePkg_ZzBranchN0…13`, each on its own base. It asserts:
  - at least one quarter has `zones.length >= 1`;
  - every close segment has 8 lots or fewer;
  - every key with more than 8 houses has a branch, that is, a close segment whose `head` is not on the collector line;
  - every lot is used once;
  - no lot overlaps a segment's cells;
  - every zone quarter has `d === 6·pairs + 4`;
  - fill is at least 0.6 in every quarter;
  - park share is at most 0.25.
- [ ] **Step 2: See it fail.**
- [ ] **Step 3: Implement the geometry exactly as in the table above.**
- [ ] **Step 4: See it pass.** The GRID, PADS and FLAT checks must still pass.
- [ ] **Step 5: Commit.** `feat(map): pockets of closes off a collector (#48)`

### Task 8: Pockets on the map

**Files:**
- Modify: `web/index.html`:
  - `fillDistrict` (world rows for collector and close segments);
  - `roadNet` (fixed collector);
  - labels;
  - park trees in the zone gaps and unused slots;
  - lamps along the collector, on both curbs.
- Test: `tests/story.py`.

**Interfaces:**
- Consumes: Task 7.
- Rows carry `kind` and `close`, as other segments do.
- `roadless(r)` is unchanged: a close needs a building, and the collector is `fixed`.

- [ ] **Step 1: Write the failing tests.** Run them on a model that includes a pocket quarter. Push a POCKET-shaped namespace into the data before `buildModel`, the way the new-town tests add one.
  - `M.net.bad` is empty and the network is one part.
  - Every close with a building ends in an `end` piece.
  - No end piece sits beside another road.
  - Each close has one label.
  - A branch's road connects to its parent close's road, not to the collector.
  - Restore the old check "a close road ends at its turning head in an end piece".
  - Restore the LONG "a quarter of only closes" part as "a pocket quarter's closes fill slots in close-key order".
- [ ] **Step 2: See them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: See them pass.** The whole of story.py and zoom.py must pass.
- [ ] **Step 5: Commit.** `feat(map): pockets drawn, named and lit (#48)`

### Task 9: Wide bends

**Files:**
- Modify: `web/index.html`:
  - `makeParcel` (hold the two bottom corner lots);
  - `roadNet` (mark `wide`);
  - `roadPaint` (the annulus);
  - `drive` (arc points).
- Test: `tests/story.py`.

**Interfaces:**
- Produces: `net.cells` entries gain `wide: { cx, cy } | undefined`.
- Produces: `drive()` points through a wide corner sit on the radius-3 arc.

- [ ] **Step 1: Write the failing tests.**
  - Every town's 4 ring-road corners are wide: the corner cell of the ring has `wide`.
  - Every pocket collector corner is wide.
  - No building overlaps the annulus. Test the building footprint corners against `2 ≤ dist(cx, cy) ≤ 4` within the 90° sector.
  - A `drive()` from just before to just after a ring corner has every point within `[2, 4]` of the arc centre while in the corner's cells.
  - The FILL check still passes, and FLAT still passes.
- [ ] **Step 2: See them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: See them pass.** The whole of story.py and zoom.py must pass.
- [ ] **Step 5: Commit.** `feat(map): wide bends on town corners and collectors (#48)`

### Task 10: Render, suites, PR

- [ ] **Step 1: Render.** Render `root\wmi` and the sample city at town and close zoom, as in Task 6, with the scripts in the session scratchpad `render/` folder. Look at:
  - the pockets (closes off a curving collector, a close off a close);
  - the wide corners;
  - the lamps;
  - the labels.
- [ ] **Step 2: Run the suites.** story.py and zoom.py, one at a time. Never run live.py locally.
- [ ] **Step 3: Commit, push and open the PR.** The controller does this. Title: `feat(map): cul-de-sac pockets and wide bends (#48)`. The body has the renders and `Closes #48`.

