# Ideas for Kenney's kits

## Why

I'm building [CimCity](https://cimcity.app), an isometric city map, entirely from Kenney's kits. A few things I needed aren't in any kit I checked, so I mocked them up to suggest as additions.

`ideas.png` shows all 56. They're my mock-ups, built in code in the kits' colours and proportions, not Kenney models. The track, trains, road tiles, cars, boats, trees, crops, house, tank and containers beside them are Kenney's own, there for scale.

Kits I checked: Train Kit, City Kit Roads, Industrial, Commercial and Suburban, Factory Kit, Building Kit, Retro Urban Kit, Watercraft Pack, Pirate Kit, Nature Kit, Car Kit, Fantasy Town Kit, Survival Kit and Mini Forest. I could be wrong about some of these, so the closest existing piece is listed for each.

## What: rail (Train Kit)

The Train Kit has track, engines, coaches, wagons and trams, and nothing around the track. A piece is as long as `railroad-straight` unless noted.

| Piece | What it is | Closest existing piece |
| --- | --- | --- |
| `platform-straight` | Platform section at coach floor height. | Pirate Kit `platform`, which is wooden and a different height. |
| `platform-ramp` | Sloped platform end, half a straight long. | None. |
| `platform-canopy` | Canopy on two posts. | Retro Urban `detail-awning-*`, a small shop awning. |
| `platform-bench` | Bench. | Retro Urban `detail-bench` would do. |
| `platform-lamp` | Platform lamp. | City Kit Roads `light-square` would do. |
| `platform-sign` | Station name board. | City Kit Roads `road-sign-*`, which are road signs. |
| `station-small` | Small station building. | None. I use an Industrial hall. |
| `footbridge` | Footbridge over one track, stairs both sides. | Factory Kit `catwalk-stairs`, an indoor walkway. |
| `railroad-crossing-road` | Road tile with rails set into the asphalt. | City Kit Roads `road-crossing`, which is a zebra crossing. |
| `crossing-gate-open`, `crossing-gate-closed` | Crossing barrier, arm up and down. | City Kit Roads `construction-barrier`, which has no arm. |
| `crossing-sign` | Crossbuck with two red lights. | City Kit Roads `road-sign-warning`. |
| `signal-light` | Three-aspect colour-light signal. | City Kit Roads `traffic-light`. |
| `signal-semaphore` | Semaphore signal. | None. |
| `signal-ground` | Ground signal. | None. |
| `railroad-straight-buffer` | Straight ending in a buffer stop. | Train Kit `railroad-straight-bend`, which loops the track up. |
| `bridge-girder` | Plate-girder deck. | City Kit Roads `road-bridge`, for roads. |
| `bridge-pier` | Pier for the bridge decks. | City Kit Roads `bridge-pillar`, too slight for rail. |
| `bridge-abutment` | Bank end of a bridge. | None. |
| `bridge-truss` | Through truss span. | None. |
| `bridge-viaduct` | One brick arch; arches join end to end. | Nature Kit `bridge_stone`, a foot bridge. |
| `tunnel-portal` | Tunnel mouth in a hillside. | Nature Kit `cliff_cave_*`, a rock arch with no hillside. |
| `railroad-switch-left`, `railroad-switch-right` | Turnouts. | None. The kit has curves but no junction. |
| `railroad-cross` | Two tracks crossing at a right angle. | None. |
| `overhead-mast` | Mast and contact wire for the electric trains. | City Kit Roads `electricity-pole`, a street power line. |
| `freight-platform` | Loading dock at wagon floor height. | None. |
| `crane-gantry` | Gantry crane over a track and a stacking lane. | Factory Kit `crane`, an indoor crane on one column. |
| `container-stack` | Loose containers the size of the wagon's. | Industrial and Watercraft containers, each at its own size. |
| `fence-yard` | Palisade security fence. | Garden, wooden and construction fences only. |
| `water-tower` | Steam-era water tower with a spout. | Industrial `water-tower`, a ball tank with no spout. |
| `shed-engine` | Single-road engine shed. | None. |
| `example-*` | The pieces above put together. | |

## What: water, roads, port and farm (City Kit Roads size)

A tile is 1 by 1, the same as `road-straight`.

| Piece | What it is | Closest existing piece |
| --- | --- | --- |
| `river-straight`, `river-bend` | River one road tile wide, with sand banks. | Nature Kit `ground_river*`, thick blocks at a different size that don't sit level with a road tile. |
| `river-mouth` | River opening into the sea. | Nature Kit `ground_riverEnd`, which closes the river off. |
| `shore-straight`, `shore-corner`, `shore-corner-inner` | Sand between grass and sea. | Nature Kit `platform_beach` and Pirate Kit `patch-sand` (I only went by the names). |
| `road-bridge-river` | One-tile humped road bridge. | City Kit Roads `road-bridge`, a viaduct that needs ramps both sides. |
| `road-wide-straight`, `road-wide-bend` | Four-lane road with `road-straight`'s kerb. | None. Tiles laid side by side leave kerbs between the lanes. |
| `road-wide-taper` | Four lanes narrowing to two. | None. |
| `quay-edge` | Quay with apron, coping and fenders. | Pirate Kit wooden docks. The Watercraft Pack has no dock. |
| `quay-bollard` | Mooring bollard. | None. |
| `crane-container` | Ship-to-shore container crane. | Factory Kit indoor cranes. |
| `crane-tower` | Tower crane for a building site. | None. City Kit Roads has the fence, cones and barriers. |
| `farm-barn` | Red barn, about 1 by 1.4 tiles. | None. Suburban has houses, Industrial has steel sheds. |
| `farm-house` | Two-storey farmhouse with a porch. | Suburban houses would do, and I use them today. |
| `farm-silo` | Tall banded silo. | Industrial `detail-tank`, a low tank. |
| `example-*` | The pieces above put together. | |

## Regenerating

`node tools/art/ideas/render.mjs` writes `ideas.png` from `ideas.html`. None of this is on the map or in the bake.
