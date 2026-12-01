# Ideas for Kenney's kits

Mock-ups of pieces the map could use and Kenney's kits do not have, built in code from three.js primitives in the kits' own colours and proportions, to send to Kenney as ideas for future additions. They are not Kenney models and they do not go on the map: nothing here is wired into the bake. `node tools/art/ideas/render.mjs` serves `tools/art`, opens `ideas.html` in a headless Edge and writes `ideas.png`: every idea in one file, the rail pieces first and the rest below them. `ideas.html` is the source of that picture, not something to open; opened from disk it only shows `ideas.png`. The track, trains, road tiles, cars, boats, trees, crops, the suburban house, the tank and small containers shown beside the mock-ups are the kits' own models, for scale. `render.mjs ref --out=ref.png` draws the kits' nearest pieces on their own, which is how the "checked" column below was filled in.

Kits checked, by the folder names under `tools/art/kits`: Train Kit (`trn`), City Kit Roads (`road`), City Kit Industrial (`ind`), City Kit Commercial (`com`), City Kit Suburban (`sub`), Factory Kit (`fac`), Building Kit (`bld`), Retro Urban Kit (`urb`), Watercraft Pack (`wat`), Pirate Kit (`pir`), Nature Kit (`nat`), Car Kit (`car`), Fantasy Town Kit (`fan`) and Survival Kit (`srv`). Mini Forest was looked at too and is not unpacked.

## Rail (the upper part of `ideas.png`): additions to the Train Kit

The Train Kit's 103 models are track, engines, coaches, wagons and trams, so most of these are missing outright. Sizes are the kit's own: a piece is as long as `railroad-straight` (4 units) unless it says otherwise.

| Piece | What it is | Checked, and why it does not serve |
| --- | --- | --- |
| `platform-straight` | A platform section at the coaches' floor height, with a white edge and a yellow line. | `trn` has none. `pir` has wooden `platform` and `structure-platform`, a different material and height. |
| `platform-ramp` | The sloped end of a platform, half a straight long. | None in `trn`, `bld`, `pir`. |
| `platform-canopy` | A canopy on two posts that stands on a platform section. | None in `trn`. `urb` has `detail-awning-*`, a small shop awning. |
| `platform-bench` | A bench. | `urb` has `detail-bench`, which is about the right size and would do; none in the Train Kit's own colours. |
| `platform-lamp` | A platform lamp. | `road` has `light-square` and `light-curved` and `urb` has `detail-light-single`. At the map's sizes they are a little shorter than the mock and would do; the mock only matches the other station pieces. |
| `platform-sign` | A station name board on two posts. | `road` has `road-sign-*` and `sign-highway`, which are road signs. |
| `station-small` | A small station building that stands on a wider platform. | No station in any kit. The map builds one from an `ind` hall. |
| `footbridge` | A covered-side footbridge over one track, with stairs both sides. | `fac` has `catwalk-stairs` and `catwalk-straight`, indoor walkways about as high as a wagon's floor. |
| `railroad-crossing-road` | A City Kit road tile with the rails let into the asphalt: the level crossing. | `road` has `road-crossing`, which is a zebra crossing. Nothing joins the two kits. |
| `crossing-gate-open`, `crossing-gate-closed` | A crossing barrier, arm up and arm down. | `road` has `construction-barrier` and road barriers, none with an arm. |
| `crossing-sign` | A crossbuck with two red lights. | `road` has `road-sign-warning` and `traffic-light`, neither a rail crossing sign. |
| `signal-light` | A three-aspect colour-light signal with a relay box. | `road` has `traffic-light`, a road signal. None in `trn`. |
| `signal-semaphore` | A semaphore signal. | None. |
| `signal-ground` | A ground (dwarf) signal. | None. |
| `railroad-straight-buffer` | A straight that ends in a buffer stop. | `trn` has `railroad-straight-bend`, which turns the track up into a loop, not a stop. |
| `bridge-girder` | A plate-girder deck, one straight long. | `trn` has ramps (`railroad-straight-hill-*`) but nothing to carry track over a gap. `road` has `road-bridge` for roads. |
| `bridge-pier` | A pier for the bridge decks. | `road` has `bridge-pillar`, sized for its road bridge and too slight for a rail deck. |
| `bridge-abutment` | The bank end of a bridge: wall, wing walls and the end of the embankment. | None. |
| `bridge-truss` | A through truss span, one straight long. | None. |
| `bridge-viaduct` | One brick arch of a viaduct; arches join end to end. | `nat` has `bridge_stone` foot bridges at its own small size. |
| `tunnel-portal` | A tunnel mouth in a hillside. | `nat` has `cliff_cave_*`, a rough rock arch about as wide as a train at the map's sizes, with no hillside behind it. |
| `railroad-switch-left`, `railroad-switch-right` | Turnouts: the straight and a road that swings two units aside, as `railroad-curve` does. | `trn` has curves and corners but no piece where two tracks join. |
| `railroad-cross` | Two tracks crossing at a right angle. | None. |
| `overhead-mast` | A mast with its cantilever and one straight of contact wire, for the electric trains. | `road` has `electricity-pole` and `electricity-wires`, street power lines. |
| `freight-platform` | A loading dock at wagon-floor height. | None in `trn`. `fac` has `floor` tiles, flat. |
| `crane-gantry` | A gantry crane that straddles a track and a stacking lane, with a spreader. | `fac` has `crane`, `crane-lift` and `crane-magnet`, indoor factory cranes on a single column. |
| `container-stack` | Loose containers the size of the one on `train-carriage-container-*`. | `ind` has `shipping-container-a/b/c` and `wat` has `cargo-container-a/b/c`, each at its own kit's size; the Train Kit's container is fixed to its wagon. |
| `fence-yard` | A palisade fence, one straight long. | `sub` has garden `fence-*`, `nat` has wooden `fence_*`, `road` has `construction-fence`; none is a security fence. |
| `water-tower` | A steam-era water tower with a spout. | `ind` has `water-tower`, a small steel ball tank on a lattice, with no spout. |
| `shed-engine` | A single-road engine shed. | None. The `ind` buildings looked at (`building-a`, `-f`, `-k`, `-p`) are closed blocks. |
| `example-station`, `example-crossing`, `example-bridge`, `example-yard` | The pieces above put together. | |

## Not rail (the lower part of `ideas.png`): what the map still draws in code, and a farm

These are at City Kit Roads' size: a tile is 1 by 1, as `road-straight` is. Each is drawn as a block of ground so the water can sit below the grass.

| Piece | What it is | Checked, and why it does not serve |
| --- | --- | --- |
| `river-straight`, `river-bend` | A river as wide as a road tile, with sand banks. | `nat` has `ground_river*` tiles. They are thick blocks at the Nature Kit's size and colours, with rounded dirt banks, and do not sit level with a road tile. |
| `river-mouth` | The river opening into the sea, its banks turning into the shore's sand. | `nat` has `ground_riverEnd`, which closes a river off in a dirt bank, and `ground_riverOpen`, a tile of open water; neither has a shore. |
| `shore-straight`, `shore-corner`, `shore-corner-inner` | Sand between grass and sea: an edge and both corners. | `nat` has `platform_beach` and `pir` has `patch-sand` (names only: not looked at closely). `urb` has `cliff-*`. |
| `road-bridge-river` | A one-tile humped road bridge over the river, with parapets and a pier. | `road` has `road-bridge` on `bridge-pillar`, a viaduct half a tile high that needs `road-slant-high` ramps on both sides. `nat` has foot bridges. |
| `road-wide-straight`, `road-wide-bend` | A four-lane road with `road-straight`'s kerb: two tiles wide, and a bend three tiles square. | `road` is two lanes throughout. `road-straight`, `road-side` and `road-square` each carry their own kerbs, so tiles laid side by side leave kerbs between the lanes. `urb` has `road-asphalt-*` tiles that fill any width, textured and without markings or a matching kerb. |
| `road-wide-taper` | Four lanes narrowing to `road-straight`'s two, so the wide road can join the rest. | None. |
| `quay-edge` | A quay: paved apron, coping, fenders on the wall, and (as an option) a crane rail. | `pir` has wooden docks (`structure-platform-dock`), `wat` has no dock at all. The map lays the Pirate Kit's planks in a row. |
| `quay-bollard` | A mooring bollard. | None. |
| `crane-container` | A ship-to-shore container crane on rails. | `fac` cranes are indoor, as above. `wat` has the cargo ships it would load. |
| `crane-tower` | A lattice tower crane for a building site. | `road` has `construction-fence`, `-cone`, `-barrier` and `-light`, but no crane. |
| `farm-barn` | A red barn with a gambrel roof, big braced doors and a loft door at each end. It is the Suburban houses' size, about 1 by 1.4 tiles. | `sub` has 21 houses and no farm building. `ind` has halls and sheds in grey steel. `fan` has medieval wall and roof pieces, and a `windmill` that is bare sails with no tower. `srv` has small open shelters. |
| `farm-house` | A two-storey farmhouse with a porch and a chimney, in the Suburban kit's cream and green. | `sub` houses are town houses with garages and drives; none has a porch or reads as a farm. They would do, and the map uses them beside its fields today. |
| `farm-silo` | A banded silo with a domed cap, a ladder and a chute. | `ind` has `detail-tank` and `detail-tank-large` (low tanks) and `water-tower`; `fac` has `hopper-high-round`, an indoor hopper. None is a tall silo. |
| `example-farm` | The three with the Nature Kit's crop rows and the Car Kit's tractor, which are what a farm has already. | `nat` has `crops_*`, `crop_*` and `fence_*`; `car` has `tractor`; `fan` has `cart`. |
| `example-coast`, `example-port` | The pieces above put together. | |
