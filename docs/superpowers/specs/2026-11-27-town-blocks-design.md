# Town blocks: city-builder layout for quarters (#48, step 2)

## Intent

Step 1 (PR #54) made large flat namespaces dense again, but every quarter is still a stack of parallel one-sided rows. The owner wants towns that read like a city builder:
- real blocks with streets on every side and crossroads;
- buildings facing every street;
- parks and trees among the blocks;
- street lights;
- roads that curve.

Cul-de-sacs are welcome, but many of them should cluster like a real subdivision: short closes off a collector street, one close hanging off another, houses round each turning head. They should never form a row of dead ends.

Success: render `root\wmi` (about 7,000 classes, schema only) and the sample city, and the owner says it looks like a town. The tests are a floor, not the goal.

## Goals

1. **Double-sided streets.** Every street has houses on both sides.
2. **Blocks and crossroads.** Cross streets cut each quarter into blocks, so streets meet at cross and T pieces.
3. **Corner lots.** A lot at the end of a block faces the cross street.
4. **Park blocks.** A shelf's padding becomes whole park blocks, not strips. A big quarter also gets one park block inside it.
5. **Lamps.** Lamps go at crossroads corners as well as along streets.
6. **Pockets.** A quarter with many 1- and 2-class streets gets pockets: closes off a collector street, a close able to branch off another close.
7. **Curved corners.** Town ring-road corners and pocket collector corners curve with a wider radius than today's bend.

## Non-goals

- Freeform streets off the 2-tile lattice (approach C, rejected).
- New building art or a new road kit. Kenney pieces stay. The only new drawn piece is the wide bend (goal 7).
- Changing how classes group into estates (`estatesOf`) or how towns are placed (`placeTowns`, `buildRoads`).
- Performance work: no performance testing until the feature work is done, per the owner.

## Anti-goals

These make it a failure even if every test passes:
- Long parallel rows with no cross streets, which is what we have today.
- A pocket that is a row of closes side by side along one edge.
- Big empty park strips. Step 1 cut park bands from 3,905 to 236, and that must not regress.
- Any road a car can't drive: every cell stays in one connected network (`roadNet` `bad` stays empty).
- Taking the look of a specific game. City-builder style is genre inspiration only.

## Constraints

- **Lattice.** Roads are 2-tile Kenney cells on even corners, and no two roads run side by side (`cleanOn`, the NET test). Every new street must stay on this lattice.
- **Determinism.** The layout reads only namespace and class names. Live counts never move a lot.
- **Streets need buildings.** A street exists only once it has a building (`rowN`). Spare lots fill live (`growCity`, the create flow at web/index.html ~4242), so new houses must land in existing spare lots and turn their street into road the same way they do now.
- **Single source.** The map lives in `web/index.html` and the desktop app embeds the built page. No new files or dependencies.

## Approaches considered

- **A. Block grid inside each quarter.**
  - Double-sided streets, cross streets every few lots, park blocks, lamps at crossings.
  - Keeps the lattice, the cell network, `drive()` and most tests.
  - The row-shaped tests change.
- **B. Block templates chosen by name hash** (grid, park, cul-de-sac pocket, plaza).
  - Fast variety, but big namespaces repeat the same few shapes.
- **C. Freeform procedural streets.**
  - The most natural look.
  - Breaks the lattice, the road pieces, vehicle routing and most layout tests, so it is a rewrite.

**Picked by the owner: A, plus B's cul-de-sac pocket.** Quarters with many small streets use pockets, and every other quarter uses A's grid.

## Design

### Sketch

A grid quarter, top to bottom. `═║` are streets, `▪` houses (each faces the street it touches), `♣` park, `*` lamps.

```
 ════════════════ avenue ═════════════════
 [ square ]
 ══*══════╬*═════════╬*═════════╬*═══   street 1 (houses both sides)
   ▪▪▪▪▪  ║ ▪▪▪▪▪    ║ ♣ ♣ ♣    ║
   ▪▪▪▪▪  ║ ▪▪▪▪▪    ║ ♣ ♣ ♣    ║       a park block
 ══*══════╬*═════════╬*═════════╬*═══   street 2
   ▪▪▪▪▪  ║ ▪▪▪▪▪    ║ ▪▪▪▪▪    ║
   ▪▪▪▪▪  ║ ▪▪▪▪▪    ║ ▪▪▪▪▪    ║
 ════════════════ avenue ═════════════════
```

A pocket. A collector comes in from the west avenue, runs east and curves down to the avenue below. Closes are combs off both sides of it, and one close branches off another's head.

```
 ═══════════════════ avenue ══════════════════
   ▪ ║ ▪   ▪ ║ ▪   ▪ ║ ▪
   ▪ ║ ▪   ▪ ║ ▪   ▪ ╚══ ▪▪     a close off a close
   ▪ ║ ▪   ▪ ║ ▪   ▪ ║ ▪
 ════╩═══════╩═══════╩═══════╮   the collector
   ▪ ║ ▪   ▪ ║ ▪             │
   ▪ ║ ▪   ▪ ║ ▪   ♣ ♣ ♣     │   it curves
   ▪ ● ▪   ▪ ● ▪   ♣ ♣ ♣     │   ● a close's turning head (end piece)
 ════════════════════════════╯ avenue ════════
```

### 1. A lot knows its street and which way it faces

Today a lot is `[k * LOT, b * PITCH]`, and everything assumes its street is the one below it:
- `rowJ` is `j + LOT`;
- `front` is `[i + 1, j + LOT + 1]`;
- `fillDistrict` puts lamps at `r.j - .08`.

Change the lot to `{ at: [di, dj], face: 0..3, street: <street ref> }`, with `face` using the same sides as `ARMS`. `addBuilding` and the create path (~4242–4260) then compute these from the lot instead of the fixed offset:
- `front`: the centre of the street cell in front of the lot;
- `rowJ` (renamed to `street`) and the per-street `rowN` key.

Everything else reads `b.front` or the street ref. That includes `row.hot`, traffic paint, the "street at the bottom of a building" cars and the routes.

### 2. Streets become segments, not rows

`m.rows` entries become street segments `{ d, axis: 'h'|'v', i0, j0, i1, j1, s, close, ave, head }`, each a rectangle of road cells:
- `roadNet` puts the segment's rectangle once the segment has a building;
- the zebra goes where the segment meets an avenue (`m.cross`).

Vertical segments are the cross streets and the pocket closes.

### 3. Grid quarters (`makeParcel`, when `pack` is false)

- **Block pairs.** A block pair is street, then a lot row facing up, then a lot row facing down, then the next street, so a street repeats every 6 tiles (2 + 2 + 2). The quarter's top street runs under its square. The bottom lot row faces the avenue below, as today.
- **Cross streets.** A cross street runs every `bw` lots, from the street under the square to the avenue below, crossing each street: a T at the ends and a cross in between. It also takes the cells where it crosses a lot row.
  - Cross streets are fixed structure: they are laid whether or not a building faces them, through park and empty spare blocks too. *(My call.)*
  - Only the east–west segments between two cross streets keep the `rowN` rule: each block face's segment becomes road once it has a building.
  - So every house is always reachable, and growing a house live only ever adds an east–west segment.
  - `bw` is chosen like `wl` is today: the width with the fewest empty lots, between 4 and 7 lots per block face. A quarter narrower than 2 blocks has no cross street, but is still double-sided.
- **Corner lots.** The end lot of each lot row beside a cross street faces the cross street.
- **Lot order.** A class street (base-class group) fills lots in reading order, street by street and block by block.
  - Its houses are on both sides of one street first: the upper side, then the lower, then the next block face.
  - It is named once, on its first block face (the existing label rule, per segment).
- **Spare lots.** Spare lots stay 15% of the classes, at least 3, as whole block faces at the bottom, where growth expects them.

### 4. Parks

- **Shelf padding.** `padParcel` still pads a shelf's shorter estates to the shelf's depth, but adds whole block pairs drawn as park (trees, no street).
  - Cross streets still run through park block pairs, so the blocks next to them get crossroads.
  - There is no east–west street between two park block pairs: they merge into one bigger park.
- **Interior park.** A quarter with 8 or more blocks gives one interior block to a park, at a position chosen by `hsh(quarter name)`.
  - Its classes move one lot on in reading order.
  - The park doesn't count against the 60% fill check.

### 5. Lamps

- **Streets.** Along each street, a lamp at every other lot corner on one side, alternating sides by block.
- **Crossroads.** One lamp at each corner of every cross and T cell.
- **Check.** The lamp test becomes "every lamp stands on a curb beside a road cell".

### 6. Pockets (`makeParcel`, when `pack` is true: the step-1 condition)

This replaces step 1's packed through rows, and the close keys and close names come back.

- **The quarter, top to bottom.** *(My call.)* A pocket is a zone inside a grid quarter, not the whole quarter:
  - the square;
  - grid block pairs for the quarter's streets of `minRow` or more classes;
  - the pocket zone;
  - spare lots as grid block faces at the bottom, as in grid quarters, so growth works the same.
- **The pocket zone's depth.** It runs: a 2-tile park gap, closes above (8 tiles), the collector (2), closes below (8), then a 2-tile park gap.
  - The gaps keep every turning head 2 tiles off the street above and the avenue below, so heads stay end pieces and no road runs side by side with another.
  - The zone's depth is snapped up to the 6-tile pitch with park at its bottom, so `padParcel` still pads in whole block pairs.

- **The collector.**
  - It enters from the quarter's west avenue on the second street line and runs east.
  - Near the east edge it turns and runs down to the avenue below, so it is never a straight through row.
  - A pocket quarter wider than 3 combs may have its collector turn down earlier and run back west (a U), then down. That choice is the builder's.
- **Closes.**
  - A close is a north–south stub 2 tiles wide off the collector, above or below it.
  - Up to 4 lots sit on each side of the stub, facing it, which is at most 8 houses: the existing cap.
  - The stub ends in an end piece, its turning head.
  - Stubs repeat every 6 tiles along the collector (stub 2 + lots 2 + lots 2, back to back).
  - Stubs above and below the collector line up, so the collector gets cross pieces, not staggered Ts that would put roads side by side.
- **A close off a close.**
  - A close key with more than 8 houses carries on from its first close's head as a stub turned east or west (a bend, or a T for two branches).
  - It takes up to 8 more houses there, named with `nth` as today.
  - The branch takes the next comb slot along the collector: the first close's head bends, and the branch runs along the slot with its lots on the inner side. That way it never cuts into a neighbouring comb or the avenue. *(My call.)*
  - A branch is never forced. The check is that every close key of more than 8 houses branches. `root\wmi` has such keys, so its render shows branches.
- **Left over.** Leftover pocket area (the collector's bend corner, a short last comb) is park.
- **Ordering.** Closes come in close-key order, the same key fallback as today (close key, then family, vendor and corner).

### 7. Wide bends (the only new drawn piece)

- **The piece.** A wide bend turns a corner on a radius of 4 tiles, over the 2×2 block of cells that a radius-2 bend and its neighbours would use.
  - `roadPaint` draws its asphalt, gutter and kerb as quarter-annuli, the same way as the existing `bend` branch.
  - The arc is centred on the inner corner of the L of three road cells, between radius 2 and 4. It clips a sliver, under 0.6 tiles on each side, from the fourth cell diagonal to the corner.
  - That fourth cell's lot is left as park, with no house. *(My call.)* At the ring road's top corners it is square paving, and at the bottom corners the corner lot moves one lot on.
  - In a pocket, the collector's corner is already park.
- **Where it goes.** On the four ring-road corners of every town, and on pocket collector corners.
- **Cars.** In `drive()`, cars follow the arc through these cells, not the cell centres, so nothing drives on grass.
- **Network.** The cells stay network cells and keep their arms, so `drive()`, `cleanOn` and the NET test still work.

### 8. Routes

`routePoints` today walks a hard-coded west-gap and avenue path that assumes rows. Rebuild it as `drive()` legs between the gate and each stop's `front`. `drive()` already finds the fewest cells over the one-part network.

### Tests

`tests/story.py`:

**Checks that change** (rows become segments):
- "one street a row", at line 55;
- "pitch 4", at 71;
- "bottom row faces the avenue", at 72;
- "no close in a bottom band", at 74;
- the lamp check, at 154;
- "a close road ends at its turning head", at 153;
- "create: it faces its street", at 203;
- "town: a town that appears later…", at 289;
- the FLAT check, at 171. It changes from "through rows" to "pockets":
  - fill of at least 60%;
  - park share of at most 0.25;
  - pockets present;
  - every close key of more than 8 houses has a close off a close.

**New checks:**
- every street segment with houses on it has houses on both sides, except at a quarter edge;
- a quarter 2 or more blocks wide has a cross street with cross or T pieces;
- corner lots face the cross street;
- no park strip: every park band is a whole block;
- every lamp is on a curb;
- a pocket's closes are each at most 8 houses and end in an end piece, and every close key of more than 8 houses branches;
- wide bends sit on every town's ring-road corners, and `drive()` round a corner stays on asphalt.

**Checks that stay:** `M.net.bad` is empty, the NET test, and the 60%-fill and labels checks.

Other suites: `live.py`, `smoke.py` and `zoom.py` should pass unchanged except where they assert row geometry. The builder adjusts those as found.

### Rollout: three PRs, each rendered for the owner first

1. **Grid quarters, parks and lamps** (sections 1–5 and 8). The biggest change.
2. **Pockets** (section 6).
3. **Wide bends** (section 7).

Before opening each PR:
- render `root\wmi` from the scratchpad `wmi.json`, and the sample city, at town and close zoom;
- show the owner the renders (the memory rule).

## Left to the builder

- Exact `bw` bounds and the tie-breaks.
- Whether the interior park sits off-centre or centred.
- The U-shaped collector for very wide pockets.
- Paint details of the wide bend.
- How the label rule picks the segment for a street whose houses span two block faces.
- Renaming `rows` and `rowJ` in code, as long as the tests use the new names.
