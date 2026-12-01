# Things I wish Kenney's kits had

CimCity's map is built entirely from [Kenney](https://kenney.nl)'s kits, and they cover a frankly silly amount of it. Every so often though I go looking for a piece, check fourteen kits, and come back with nothing. A railway with no station. A river with no bank. A farm with no barn.

So, I mocked them up. `ideas.png` has 56 pieces I couldn't find, built in code from three.js boxes and cylinders, in the kits' own colours and proportions, to send to Kenney as suggestions.

To be clear about what these are: they're my mock-ups, not Kenney's models, and none of them are on the map. Nothing in this folder is wired into the bake. The track, trains, road tiles, cars, boats, trees, crops, the suburban house, the tank and the small containers you can see next to them *are* Kenney's, and they're only there for scale.

## How do I regenerate it?

```
node tools/art/ideas/render.mjs
```

That serves `tools/art`, opens `ideas.html` in a headless Edge and writes `ideas.png`, with the rail pieces at the top and everything else below. `ideas.html` is the source of the picture, not something you open. It needs the script to serve it the kits, so if you open it from disk it just shows you `ideas.png` instead.

`render.mjs ref --out=ref.png` draws the kits' nearest existing pieces on their own. That's how I filled in the "what I checked" columns below.

## Which kits did I check?

By their folder names under `tools/art/kits`: Train Kit (`trn`), City Kit Roads (`road`), City Kit Industrial (`ind`), City Kit Commercial (`com`), City Kit Suburban (`sub`), Factory Kit (`fac`), Building Kit (`bld`), Retro Urban Kit (`urb`), Watercraft Pack (`wat`), Pirate Kit (`pir`), Nature Kit (`nat`), Car Kit (`car`), Fantasy Town Kit (`fan`) and Survival Kit (`srv`). I had a look at Mini Forest too, but it didn't have anything the others don't, so it isn't unpacked.

If one of these pieces already exists in a kit I haven't opened, I could be wrong, and I'd love to be.

## Rail: what's missing from the Train Kit?

This is the top part of `ideas.png`.

The Train Kit has 103 models, and they're track, engines, coaches, wagons and trams. That's a lovely train set with nowhere to stop, so basically everything around the track is missing. Sizes follow the kit: a piece is as long as `railroad-straight` (4 units) unless I say otherwise.

| Piece | What it is | What I checked, and why it didn't do |
| --- | --- | --- |
| `platform-straight` | A platform section at the coaches' floor height, with a white edge and a yellow line. | `trn` has none. `pir` has wooden `platform` and `structure-platform`, a different material and height. |
| `platform-ramp` | The sloped end of a platform, half a straight long. | None in `trn`, `bld`, `pir`. |
| `platform-canopy` | A canopy on two posts that stands on a platform section. | None in `trn`. `urb` has `detail-awning-*`, a small shop awning. |
| `platform-bench` | A bench. | `urb` has `detail-bench`, which is about the right size and would do. There just isn't one in the Train Kit's own colours. |
| `platform-lamp` | A platform lamp. | `road` has `light-square` and `light-curved` and `urb` has `detail-light-single`. At the map's sizes they're a wee bit shorter than the mock and would do. The mock only exists to match the other station pieces. |
| `platform-sign` | A station name board on two posts. | `road` has `road-sign-*` and `sign-highway`, which are road signs. |
| `station-small` | A small station building that stands on a wider platform. | No station in any kit. I build one out of an `ind` hall, which is about as convincing as it sounds. |
| `footbridge` | A covered-side footbridge over one track, with stairs both sides. | `fac` has `catwalk-stairs` and `catwalk-straight`, indoor walkways about as high as a wagon's floor. |
| `railroad-crossing-road` | A City Kit road tile with the rails let into the asphalt: the level crossing. | `road` has `road-crossing`, which is a zebra crossing. Nothing joins the two kits, so a train meeting a road is on its own. |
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
| `example-station`, `example-crossing`, `example-bridge`, `example-yard` | The pieces above, put together. | |

## Everything else: water, wide roads, a port and a farm

This is the bottom part of `ideas.png`. Most of it is stuff the map still draws in code because I couldn't find a tile for it (not that you should, though). The rest is the farm.

These are at City Kit Roads' size, so a tile is 1 by 1, the same as `road-straight`. Each one is drawn as a block of ground so the water can sit below the grass.

| Piece | What it is | What I checked, and why it didn't do |
| --- | --- | --- |
| `river-straight`, `river-bend` | A river as wide as a road tile, with sand banks. | `nat` has `ground_river*` tiles. They are thick blocks at the Nature Kit's size and colours, with rounded dirt banks, and do not sit level with a road tile. |
| `river-mouth` | The river opening into the sea, its banks turning into the shore's sand. | `nat` has `ground_riverEnd`, which closes a river off in a dirt bank, and `ground_riverOpen`, a tile of open water; neither has a shore. |
| `shore-straight`, `shore-corner`, `shore-corner-inner` | Sand between grass and sea: an edge and both corners. | `nat` has `platform_beach` and `pir` has `patch-sand`. I only went by the names for those two and didn't look closely. `urb` has `cliff-*`. |
| `road-bridge-river` | A one-tile humped road bridge over the river, with parapets and a pier. | `road` has `road-bridge` on `bridge-pillar`, a viaduct half a tile high that needs `road-slant-high` ramps on both sides. `nat` has foot bridges. |
| `road-wide-straight`, `road-wide-bend` | A four-lane road with `road-straight`'s kerb: two tiles wide, and a bend three tiles square. | `road` is two lanes throughout. `road-straight`, `road-side` and `road-square` each carry their own kerbs, so tiles laid side by side leave kerbs between the lanes. `urb` has `road-asphalt-*` tiles that fill any width, textured and without markings or a matching kerb. |
| `road-wide-taper` | Four lanes narrowing to `road-straight`'s two, so the wide road can join the rest. | None. |
| `quay-edge` | A quay: paved apron, coping, fenders on the wall, and (as an option) a crane rail. | `pir` has wooden docks (`structure-platform-dock`), and `wat`, a kit of 46 boats, buoys and cargo, has no dock at all. I lay the Pirate Kit's planks in a row. |
| `quay-bollard` | A mooring bollard. | None. |
| `crane-container` | A ship-to-shore container crane on rails. | `fac` cranes are indoor, as above. `wat` has the cargo ships it would load. |
| `crane-tower` | A lattice tower crane for a building site. | `road` has `construction-fence`, `-cone`, `-barrier` and `-light`, but no crane. |
| `farm-barn` | A red barn with a gambrel roof, big braced doors and a loft door at each end. It is the Suburban houses' size, about 1 by 1.4 tiles. | `sub` has 21 houses and no farm building. `ind` has halls and sheds in grey steel. `fan` has medieval wall and roof pieces, and a `windmill` that is just the sails, no tower. `srv` has small open shelters. |
| `farm-house` | A two-storey farmhouse with a porch and a chimney, in the Suburban kit's cream and green. | `sub` houses are town houses with garages and drives; none has a porch or reads as a farm. They'd do, and they're what sits beside my fields today. |
| `farm-silo` | A banded silo with a domed cap, a ladder and a chute. | `ind` has `detail-tank` and `detail-tank-large` (low tanks) and `water-tower`; `fac` has `hopper-high-round`, an indoor hopper. None is a tall silo. |
| `example-farm` | The three together with the Nature Kit's crop rows and the Car Kit's tractor. So Kenney already has the crops, the fences and the tractor, just nowhere to park it. | `nat` has `crops_*`, `crop_*` and `fence_*`; `car` has `tractor`; `fan` has `cart`. |
| `example-coast`, `example-port` | The pieces above put together. | |
