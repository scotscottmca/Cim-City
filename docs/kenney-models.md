---
description: "Every Kenney model the rewrite uses, measured and pictured."
---

# The Kenney models in the rewrite

Every Kenney model in `app/CimCity/art` (#103), the free set. The app is built with ANIMPIC Studio's models, which are recorded in a private repository, and these only stand in for them in a build without access to that (`app/README.md`).

Don't edit this page: `tools/art/bake-app.mjs` writes it from `app/CimCity/art/models.json`, and a test fails if a model in the app has no complete entry there. The use, look and fit are written by hand in that file. Everything else is measured from the kit's own file.

## Rules for every model

- **Scale:** one unit is one tile of the map, which is a road tile or one building's plot. "As drawn" is the size after the app has scaled the model evenly to its width on the plot.
- **Origin:** on the ground, in the middle of the plot. Up is Y, and south on the map is Z.
- **Front:** buildings face north (-Z) in the file. The app turns them to face their street.
- **Parts:** each is one still mesh, with no moving parts, no animation and no bones, so a whole district of one model can be drawn at once.
- **Size bands:** a class's number of instances chooses the band, and its name chooses between the two models. Each band is taller and wider than the one before.
- **2D:** the same models drawn from straight above, so the roof has to say what the building is.
- **Colours:** the share of the model's surface. City kit models take them from one texture for the whole kit, and Nature Kit models from their materials.

All of them are CC0, by Kenney (kenney.nl), from Kenney Game Assets All-in-1 3.9.0.

## house-0a

![house-0a](kenney-models/house-0a.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `building-type-g.glb` |
| Used for | A class with 0 instances (size band 1 of 8), and any class that isn't counted yet or that the app never counts |
| Look | A small one-storey cottage. White walls, one long green pitched roof with a small gable over the entrance and a chimney, and round flower beds with bushes in front. |
| Fit | Its longer side is 0.66 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.45 × 0.77 × 1.18 |
| As drawn (X, Y, Z) | 0.66 × 0.35 × 0.54 tiles, scaled by 0.46 |
| Triangles | 1,067 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#42AC7C` 42%, `#595E76` 20%, `#E6E6EF` 18%, `#747990` 12%, `#D57F59` 4%, `#CDCDE0` 1%, `#8FB4E8` 1%, `#2A9370` 1% |
| Moving parts | None |

## house-0b

![house-0b](kenney-models/house-0b.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `building-type-h.glb` |
| Used for | A class with 0 instances (size band 1 of 8), and any class that isn't counted yet or that the app never counts |
| Look | A small, plain one-storey house. White walls, a green pitched roof with three dark solar panels on the front slope, and glass doors. |
| Fit | Its longer side is 0.66 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.3 × 0.74 × 0.92 |
| As drawn (X, Y, Z) | 0.66 × 0.37 × 0.47 tiles, scaled by 0.51 |
| Triangles | 770 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#42AC7C` 42%, `#6A7087` 31%, `#E6E6EF` 21%, `#454651` 5%, `#84ABE4` 1% |
| Moving parts | None |

## house-1a

![house-1a](kenney-models/house-1a.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `building-type-a.glb` |
| Used for | A class with 1 instance (size band 2 of 8) |
| Look | A low two-part family house. White walls, three green pitched roofs at different heights, and two planters with bushes in front. |
| Fit | Its longer side is 0.72 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.3 × 0.83 × 1.03 |
| As drawn (X, Y, Z) | 0.72 × 0.46 × 0.57 tiles, scaled by 0.55 |
| Triangles | 1,174 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#57C286` 45%, `#E6E6EF` 22%, `#595E76` 16%, `#747990` 11%, `#C8C8DC` 1%, `#96BAEA` 1%, `#464957` 1%, `#D57F59` 1% |
| Moving parts | None |

## house-1b

![house-1b](kenney-models/house-1b.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `building-type-c.glb` |
| Used for | A class with 1 instance (size band 2 of 8) |
| Look | A family house with an upper floor over its middle. White walls, three green roofs that step down to the sides, a garage door, and a planter in front. |
| Fit | Its longer side is 0.72 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.29 × 1.03 × 1.03 |
| As drawn (X, Y, Z) | 0.72 × 0.58 × 0.58 tiles, scaled by 0.56 |
| Triangles | 1,196 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#47B17E` 38%, `#ECECF3` 26%, `#5B6179` 19%, `#747990` 11%, `#CDCDE0` 3%, `#3C3E4A` 2%, `#84ABE4` 1%, `#D57F59` 1% |
| Moving parts | None |

## house-2a

![house-2a](kenney-models/house-2a.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `building-type-e.glb` |
| Used for | A class with 2 to 4 instances (size band 3 of 8) |
| Look | A two-storey house. White walls, a dark band between the floors, rows of small windows, a green awning along the front with planters under it, and one green pitched roof with twin chimneys and a small gable. |
| Fit | Its longer side is 0.78 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.3 × 1.14 × 1.03 |
| As drawn (X, Y, Z) | 0.78 × 0.68 × 0.62 tiles, scaled by 0.6 |
| Triangles | 1,731 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#42AC7C` 32%, `#595E76` 24%, `#E6E6EF` 21%, `#747990` 17%, `#CDCDE0` 2%, `#9DC0ED` 2%, `#2A9370` 1%, `#3C3E4A` 1% |
| Moving parts | None |

## house-2b

![house-2b](kenney-models/house-2b.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `building-type-l.glb` |
| Used for | A class with 2 to 4 instances (size band 3 of 8) |
| Look | A modern two-storey house. White ground floor, dark upper floor, half its roof flat and dark and half a single green slope, and planters in front. |
| Fit | Its longer side is 0.78 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.03 × 1.05 × 1.02 |
| As drawn (X, Y, Z) | 0.78 × 0.79 × 0.77 tiles, scaled by 0.75 |
| Triangles | 1,310 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#595E76` 53%, `#42AC7C` 14%, `#E6E6EF` 14%, `#464957` 8%, `#81869E` 7%, `#D57F59` 2%, `#84ABE4` 1%, `#2A9370` 1% |
| Moving parts | None |

## block-3a

![block-3a](kenney-models/block-3a.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `building-type-k.glb` |
| Used for | A class with 5 to 19 instances (size band 4 of 8) |
| Look | A narrow three-storey house. White walls with dark bands between the floors, under one steep green roof that slopes a single way. |
| Fit | Its longer side is 0.84 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 0.92 × 1.15 × 1.02 |
| As drawn (X, Y, Z) | 0.76 × 0.95 × 0.84 tiles, scaled by 0.82 |
| Triangles | 1,024 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#595E76` 26%, `#D2D2E3` 25%, `#747990` 23%, `#42AC7C` 19%, `#ECECF3` 4%, `#464957` 1%, `#96BAEA` 1%, `#D57F59` 1% |
| Moving parts | None |

## block-3b

![block-3b](kenney-models/block-3b.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-h.glb` |
| Used for | A class with 5 to 19 instances (size band 4 of 8) |
| Look | A three-storey corner block. White ground floor with a green awning at the front, two dark floors above, and a flat roof with a raised edge. |
| Fit | Its longer side is 0.84 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 0.88 × 1.29 × 1.01 |
| As drawn (X, Y, Z) | 0.74 × 1.08 × 0.84 tiles, scaled by 0.83 |
| Triangles | 1,512 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#676C84` 57%, `#444653` 23%, `#D8D8E6` 11%, `#81869C` 4%, `#36A076` 3%, `#7DA6E1` 2%, `#4EB882` 1% |
| Moving parts | None |

## block-4a

![block-4a](kenney-models/block-4a.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-a.glb` |
| Used for | A class with 20 to 99 instances (size band 5 of 8) |
| Look | A three-storey block with a dark shop front. Two white floors above with dark bands, and a wall with a notch down the middle of the front, which the flat dark roof follows. |
| Fit | Its longer side is 0.88 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 0.88 × 1.29 × 0.94 |
| As drawn (X, Y, Z) | 0.83 × 1.21 × 0.88 tiles, scaled by 0.94 |
| Triangles | 1,252 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#676C84` 51%, `#D8D8E6` 23%, `#3D3F4B` 19%, `#81869C` 3%, `#F3F3F8` 2%, `#7EA6E1` 2% |
| Moving parts | None |

## block-4b

![block-4b](kenney-models/block-4b.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-d.glb` |
| Used for | A class with 20 to 99 instances (size band 5 of 8) |
| Look | A block with a roof terrace. Dark ground floor, white floors above, a smaller top storey at one corner, and an orange planter with bushes on the roof. |
| Fit | Its longer side is 0.88 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 0.84 × 1.29 × 0.9 |
| As drawn (X, Y, Z) | 0.82 × 1.26 × 0.88 tiles, scaled by 0.98 |
| Triangles | 1,100 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#4C4F5D` 45%, `#5F657C` 22%, `#CDCDE0` 11%, `#EEEEF4` 10%, `#797E95` 8%, `#7DA6E1` 2%, `#D5805A` 1%, `#5AC487` 1% |
| Moving parts | None |

## block-5a

![block-5a](kenney-models/block-5a.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-f.glb` |
| Used for | A class with 100 to 499 instances (size band 6 of 8) |
| Look | A tall four-storey block of flats. Dark ground floor with a green awning and planters in front, three white floors with paired windows, dark bands, and a flat roof. |
| Fit | Its longer side is 0.9 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 0.84 × 1.69 × 1.03 |
| As drawn (X, Y, Z) | 0.73 × 1.48 × 0.9 tiles, scaled by 0.87 |
| Triangles | 1,794 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#5A6078` 53%, `#D8D8E6` 23%, `#747990` 11%, `#454856` 5%, `#86ADE4` 3%, `#5AC487` 2%, `#F3F3F8` 2% |
| Moving parts | None |

## block-5b

![block-5b](kenney-models/block-5b.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-g.glb` |
| Used for | A class with 100 to 499 instances (size band 6 of 8) |
| Look | A tall four-storey block with balconies up one side. Dark ground floor, white floors, a yellow awning at the front, and a flat roof. |
| Fit | Its longer side is 0.9 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 0.97 × 1.69 × 0.92 |
| As drawn (X, Y, Z) | 0.9 × 1.57 × 0.86 tiles, scaled by 0.93 |
| Triangles | 2,006 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#4C4F5D` 46%, `#5F657C` 21%, `#CDCDE0` 13%, `#EEEEF4` 11%, `#797E95` 6%, `#7DA6E1` 2%, `#FFAA41` 1% |
| Moving parts | None |

## tower-6a

![tower-6a](kenney-models/tower-6a.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-skyscraper-a.glb` |
| Used for | A class with 500 to 1,999 instances (size band 7 of 8) |
| Look | A glass office tower on a dark and white base. Blue windows in full-height frames on every side, and a flat dark roof with two vents. |
| Fit | Its longer side is 0.93 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.36 × 2.88 × 1.36 |
| As drawn (X, Y, Z) | 0.93 × 1.97 × 0.93 tiles, scaled by 0.68 |
| Triangles | 1,292 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#4C4F5D` 23%, `#5F657C` 23%, `#7CA5E1` 19%, `#DCDCE9` 12%, `#7B8096` 10%, `#F8F8FB` 8%, `#C3C3D9` 4% |
| Moving parts | None |

## tower-6b

![tower-6b](kenney-models/tower-6b.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-m.glb` |
| Used for | A class with 500 to 1,999 instances (size band 7 of 8) |
| Look | A tower of seven storeys. Dark ground floor, white floors with small windows and dark bands, and a green pyramid with a spire on the roof. |
| Fit | Its longer side is 0.93 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.24 × 3.15 × 1.24 |
| As drawn (X, Y, Z) | 0.93 × 2.36 × 0.93 tiles, scaled by 0.75 |
| Triangles | 3,740 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#4C4F5D` 41%, `#D3D3E3` 22%, `#5D637B` 19%, `#747990` 9%, `#F8F8FB` 5%, `#47B07E` 2%, `#7EA6E1` 2% |
| Moving parts | None |

## tower-7a

![tower-7a](kenney-models/tower-7a.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-skyscraper-b.glb` |
| Used for | A class with 2,000 or more instances (size band 8 of 8) |
| Look | A tall glass skyscraper on a dark and white base. Blue windows in full-height frames, and a flat dark roof with four vents. |
| Fit | Its longer side is 0.96 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.36 × 4.48 × 1.36 |
| As drawn (X, Y, Z) | 0.96 × 3.16 × 0.96 tiles, scaled by 0.71 |
| Triangles | 1,592 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#696E86` 35%, `#7CA5E1` 25%, `#DCDCE9` 18%, `#3D3F4B` 12%, `#F8F8FB` 4%, `#C2C2D8` 4%, `#81869C` 2% |
| Moving parts | None |

## tower-7b

![tower-7b](kenney-models/tower-7b.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `building-skyscraper-d.glb` |
| Used for | A class with 2,000 or more instances (size band 8 of 8) |
| Look | The tallest skyscraper. Pale ribs from top to bottom with light blue glass between them, a green awning at the front, and a round tank and vents on the roof. |
| Fit | Its longer side is 0.96 of the plot, centred on it. The front faces the plot's street, and nothing crosses the plot's edge. |
| Size in the file (X, Y, Z) | 1.28 × 5.47 × 1.39 |
| As drawn (X, Y, Z) | 0.89 × 3.78 × 0.96 tiles, scaled by 0.69 |
| Triangles | 1,892 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#C4C4D9` 24%, `#5F657C` 23%, `#81869C` 17%, `#BAD6F7` 13%, `#4C4F5D` 12%, `#F8F8FB` 10% |
| Moving parts | None |

## road-straight

![road-straight](kenney-models/road-straight.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `road-straight.glb` |
| Used for | A street or country road that carries on straight |
| Look | Dark grey road with a darker strip along each kerb, a thin pale line down the middle, and a pale blue-grey kerb on both sides. |
| Fit | Fills one road tile exactly. In the file it opens to the east and west, and the app turns it by quarter turns to match its neighbours. The road is 0.8 of a tile wide in the middle of each open edge, so any two tiles meet. |
| Size in the file (X, Y, Z) | 1 × 0.02 × 1 |
| As drawn (X, Y, Z) | 1 × 0.02 × 1 tiles, scaled by 1 |
| Triangles | 44 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#7D829C` 48%, `#666B80` 29%, `#BDC6EE` 10%, `#515566` 10%, `#A8B0D3` 2%, `#9299B7` 2% |
| Moving parts | None |

## road-bend

![road-bend](kenney-models/road-bend.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `road-bend.glb` |
| Used for | A corner |
| Look | The same road in a quarter circle round one corner of the tile, with a kerb on both sides. Outside the curve the tile is empty, and the grass shows. |
| Fit | Fills one road tile exactly. In the file it opens to the south and west, and the app turns it by quarter turns to match its neighbours. The road is 0.8 of a tile wide in the middle of each open edge, so any two tiles meet. |
| Size in the file (X, Y, Z) | 1 × 0.02 × 1 |
| As drawn (X, Y, Z) | 1 × 0.02 × 1 tiles, scaled by 1 |
| Triangles | 260 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#7D829C` 49%, `#666B80` 29%, `#B3BBE0` 11%, `#515566` 10%, `#9299B7` 1% |
| Moving parts | None |

## road-junction

![road-junction](kenney-models/road-junction.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `road-intersection.glb` |
| Used for | Where a street meets another in a T |
| Look | The same road open on three sides, with a kerb along the fourth, small kerbs in the two open corners, and short give-way lines. |
| Fit | Fills one road tile exactly. In the file it opens to the east, south and west, and the app turns it by quarter turns to match its neighbours. The road is 0.8 of a tile wide in the middle of each open edge, so any two tiles meet. |
| Size in the file (X, Y, Z) | 1 × 0.02 × 1 |
| As drawn (X, Y, Z) | 1 × 0.02 × 1 tiles, scaled by 1 |
| Triangles | 84 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#7D829C` 48%, `#666B80` 36%, `#515566` 8%, `#BDC6EE` 6%, `#9299B7` 1%, `#A8B0D3` 1% |
| Moving parts | None |

## road-crossroads

![road-crossroads](kenney-models/road-crossroads.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `road-crossroad.glb` |
| Used for | Where two streets cross |
| Look | The same road open on all four sides, with a small kerb in each corner and short give-way lines. |
| Fit | Fills one road tile exactly. In the file it opens to the north, east, south and west, and the app turns it by quarter turns to match its neighbours. The road is 0.8 of a tile wide in the middle of each open edge, so any two tiles meet. |
| Size in the file (X, Y, Z) | 1 × 0.02 × 1 |
| As drawn (X, Y, Z) | 1 × 0.02 × 1 tiles, scaled by 1 |
| Triangles | 116 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#7D829C` 49%, `#666B80` 42%, `#515566` 6%, `#BDC6EE` 2% |
| Moving parts | None |

## road-end

![road-end](kenney-models/road-end.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `road-end-round.glb` |
| Used for | The end of a close |
| Look | The same road ending in a half circle, with the kerb all the way round it. |
| Fit | Fills one road tile exactly. In the file it opens to the east, and the app turns it by quarter turns to match its neighbours. The road is 0.8 of a tile wide in the middle of each open edge, so any two tiles meet. |
| Size in the file (X, Y, Z) | 1 × 0.02 × 1 |
| As drawn (X, Y, Z) | 1 × 0.02 × 1 tiles, scaled by 1 |
| Triangles | 218 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#7D829C` 48%, `#666B80` 24%, `#BDC6EE` 13%, `#515566` 11%, `#A8B0D3` 3%, `#9299B7` 2% |
| Moving parts | None |

## pavement

![pavement](kenney-models/pavement.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `tile-low.glb` |
| Used for | The ground of a plot whose class has 20 or more instances |
| Look | A flat pale blue-grey slab. |
| Fit | Fills one plot exactly, under the building, with its top level with the roads. |
| Size in the file (X, Y, Z) | 1 × 0.02 × 1 |
| As drawn (X, Y, Z) | 1 × 0.02 × 1 tiles, scaled by 1 |
| Triangles | 12 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#A0A8C9` 100% |
| Moving parts | None |

## grass

![grass](kenney-models/grass.webp)

| | |
|---|---|
| Kit and file | Nature Kit 2.1, `ground_grass.glb` |
| Used for | The ground of the whole map |
| Look | A flat green square. |
| Fit | One tile. The app stretches a single one under everything. |
| Size in the file (X, Y, Z) | 1 × 0 × 1 |
| As drawn (X, Y, Z) | 1 × 0 × 1 tiles, scaled by 1 |
| Triangles | 2 |
| Materials | grass |
| Colours in the file | `#73EDDD` 100% |
| Repainted by the app | grass `#5FA047` |
| Moving parts | None |

## tree-a

![tree-a](kenney-models/tree-a.webp)

| | |
|---|---|
| Kit and file | Nature Kit 2.1, `tree_default.glb` |
| Used for | Parks, which are the spare plots |
| Look | A tall tree with one long eight-cornered crown and small stubs on its trunk. |
| Fit | Stands anywhere on a park's plot, turned by quarter turns, with its crown inside the plot. |
| Size in the file (X, Y, Z) | 0.76 × 1.71 × 0.65 |
| As drawn (X, Y, Z) | 0.36 × 0.81 × 0.31 tiles, scaled by 0.48 |
| Triangles | 114 |
| Materials | woodBark, leafsGreen |
| Colours in the file | `#70E6D6` 82%, `#F2BE9E` 18% |
| Repainted by the app | leafsGreen `#4F9440`, woodBark `#7A5433` |
| Moving parts | None |

## tree-b

![tree-b](kenney-models/tree-b.webp)

| | |
|---|---|
| Kit and file | Nature Kit 2.1, `tree_oak.glb` |
| Used for | Parks, which are the spare plots |
| Look | An oak: one broad six-sided crown on a trunk with roots that show. |
| Fit | Stands anywhere on a park's plot, turned by quarter turns, with its crown inside the plot. |
| Size in the file (X, Y, Z) | 0.64 × 1.23 × 0.74 |
| As drawn (X, Y, Z) | 0.36 × 0.7 × 0.42 tiles, scaled by 0.57 |
| Triangles | 196 |
| Materials | leafsGreen, woodBark |
| Colours in the file | `#70E6D6` 85%, `#F2BE9E` 15% |
| Repainted by the app | leafsGreen `#4F9440`, woodBark `#7A5433` |
| Moving parts | None |

## tree-c

![tree-c](kenney-models/tree-c.webp)

| | |
|---|---|
| Kit and file | Nature Kit 2.1, `tree_detailed.glb` |
| Used for | Parks, which are the spare plots |
| Look | A tree with a square crown and two smaller ones on side branches. |
| Fit | Stands anywhere on a park's plot, turned by quarter turns, with its crown inside the plot. |
| Size in the file (X, Y, Z) | 0.85 × 1.33 × 0.76 |
| As drawn (X, Y, Z) | 0.4 × 0.63 × 0.36 tiles, scaled by 0.47 |
| Triangles | 402 |
| Materials | leafsGreen, woodBark, _defaultMat |
| Colours in the file | `#70E6D6` 78%, `#F2BE9E` 22% |
| Repainted by the app | leafsGreen `#4F9440`, woodBark `#7A5433` |
| Moving parts | None |

## bush

![bush](kenney-models/bush.webp)

| | |
|---|---|
| Kit and file | Nature Kit 2.1, `plant_bushDetailed.glb` |
| Used for | Parks, between the trees |
| Look | A low bush of pointed leaves. |
| Fit | Stands anywhere on a park's plot. |
| Size in the file (X, Y, Z) | 0.6 × 0.36 × 0.6 |
| As drawn (X, Y, Z) | 0.24 × 0.14 × 0.24 tiles, scaled by 0.4 |
| Triangles | 104 |
| Materials | grass |
| Colours in the file | `#73EDDD` 100% |
| Repainted by the app | grass `#5FA047` |
| Moving parts | None |

## fence

![fence](kenney-models/fence.webp)

| | |
|---|---|
| Kit and file | City Kit - Suburban 2.0, `fence.glb` |
| Used for | Round a class or namespace that this user isn't allowed to read |
| Look | A close-boarded garden fence in brown wood, with a thicker post at each end. |
| Fit | Two in a row close one side of a plot, just inside its edge. It runs from west to east (X). |
| Size in the file (X, Y, Z) | 0.47 × 0.27 × 0.07 |
| As drawn (X, Y, Z) | 0.47 × 0.27 × 0.07 tiles, scaled by 0.99 |
| Triangles | 88 |
| Materials | colormap, texture `suburban.png` |
| Colours in the file | `#DC855E` 73%, `#C06E4C` 27% |
| Moving parts | None |

## barrier

![barrier](kenney-models/barrier.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `construction-barrier.glb` |
| Used for | Round a class or namespace that couldn't be read for any other reason, and across the road while a crew works |
| Look | A pale blue-grey concrete road barrier, wide at the foot and narrow at the top. |
| Fit | Two in a row close one side of a plot, just inside its edge. It runs from north to south (Z). |
| Size in the file (X, Y, Z) | 0.14 × 0.13 × 0.23 |
| As drawn (X, Y, Z) | 0.18 × 0.17 × 0.3 tiles, scaled by 1.33 |
| Triangles | 60 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#8389A4` 52%, `#A4ACCE` 38%, `#BDC6EE` 10% |
| Moving parts | None |

## cone

![cone](kenney-models/cone.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `construction-cone.glb` |
| Used for | At the corners of roadworks, and beside a crew at work |
| Look | An orange traffic cone with a broad white band, on a square orange foot. |
| Fit | Stands on the corner of a plot. |
| Size in the file (X, Y, Z) | 0.07 × 0.09 × 0.07 |
| As drawn (X, Y, Z) | 0.12 × 0.15 × 0.12 tiles, scaled by 1.6 |
| Triangles | 66 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#FF8444` 78%, `#E9E9F1` 22% |
| Moving parts | None |

## beacon

![beacon](kenney-models/beacon.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `construction-light.glb` |
| Used for | Between the barriers of roadworks, and beside a crew at work |
| Look | An upright panel with slanted orange and white stripes and a round lamp on top, on a dark foot. |
| Fit | Stands in the middle of a plot's side. |
| Size in the file (X, Y, Z) | 0.07 × 0.23 × 0.07 |
| As drawn (X, Y, Z) | 0.1 × 0.31 × 0.1 tiles, scaled by 1.33 |
| Triangles | 144 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#515566` 24%, `#FF7944` 19%, `#BDC6EE` 18%, `#E9E9F1` 18%, `#8086A0` 12%, `#AAB2D6` 7%, `#959CBB` 1% |
| Moving parts | None |

## truck

![truck](kenney-models/truck.webp)

| | |
|---|---|
| Kit and file | Car Kit 3.1, `truck-flat.glb` |
| Used for | The construction crew that comes when a building changes size |
| Look | A white pickup with a short cab, light blue windows, yellow headlights, a dark grey bumper and sills, and an open, empty bed with a dark floor. |
| Fit | Keeps to its own half of a road tile, and is the only model that moves about. It faces south (Z) in the file. |
| Size in the file (X, Y, Z) | 1.5 × 1.3 × 2.75 |
| As drawn (X, Y, Z) | 0.22 × 0.19 × 0.4 tiles, scaled by 0.15 |
| Triangles | 2,488 |
| Materials | colormap, texture `car.png` |
| Colours in the file | `#6B6D82` 35%, `#E8E8F0` 34%, `#3C3C42` 16%, `#3A3A40` 10% |
| Moving parts | None as drawn. In Kenney's file the four wheels are separate from the body, and here they are joined to it. |

## taxi

![taxi](kenney-models/taxi.webp)

| | |
|---|---|
| Kit and file | Car Kit 3.1, `taxi.glb` |
| Used for | The taxi that takes the user to a class, and the ones that wait at a rank |
| Look | A yellow taxi with a white sign on its roof, pale windows, a dark bumper and dark sills. |
| Fit | Keeps to its own half of a road tile. It faces south (Z) in the file. |
| Size in the file (X, Y, Z) | 1.5 × 1.5 × 2.75 |
| As drawn (X, Y, Z) | 0.15 × 0.15 × 0.28 tiles, scaled by 0.1 |
| Triangles | 2,072 |
| Materials | colormap, texture `car.png` |
| Colours in the file | `#6A6B80` 31%, `#FFB147` 26%, `#44444E` 20%, `#3A3A3F` 10%, `#F3F3F7` 5%, `#D9D9E7` 4%, `#65657A` 4%, `#7F8499` 1%, `#A0A8C9` 1% |
| Moving parts | None as drawn. In Kenney's file the four wheels are separate from the body, and here they are joined to it. |

## shelter

![shelter](kenney-models/shelter.webp)

| | |
|---|---|
| Kit and file | City Kit - Commercial 2.1, `detail-awning-wide.glb` |
| Used for | The shelter of a taxi rank |
| Look | A green sloping roof on two dark posts. |
| Fit | Stands on the back half of a spare plot. It runs from west to east (X). |
| Size in the file (X, Y, Z) | 0.8 × 0.4 × 0.15 |
| As drawn (X, Y, Z) | 0.34 × 0.17 × 0.06 tiles, scaled by 0.42 |
| Triangles | 40 |
| Materials | colormap, texture `commercial.png` |
| Colours in the file | `#36A076` 59%, `#747990` 22%, `#4EB882` 19% |
| Moving parts | None |

## bench

![bench](kenney-models/bench.webp)

| | |
|---|---|
| Kit and file | Holiday Kit 2.0, `bench.glb` |
| Used for | Beside the shelter of a taxi rank |
| Look | A bench with two orange-brown planks for a seat and two for a back, on pale legs. |
| Fit | Stands beside the shelter. |
| Size in the file (X, Y, Z) | 1.12 × 0.73 × 0.63 |
| As drawn (X, Y, Z) | 0.16 × 0.1 × 0.09 tiles, scaled by 0.14 |
| Triangles | 160 |
| Materials | colormap, texture `holiday.png` |
| Colours in the file | `#BE6C4B` 67%, `#A6ADD0` 21%, `#8B92AE` 11%, `#BDC5ED` 1% |
| Moving parts | None |

## lamp

![lamp](kenney-models/lamp.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `light-square.glb` |
| Used for | At a taxi rank |
| Look | A pale blue street lamp with one straight arm, on a thicker foot. |
| Fit | Stands beside the shelter. |
| Size in the file (X, Y, Z) | 0.05 × 0.6 × 0.24 |
| As drawn (X, Y, Z) | 0.02 × 0.25 × 0.1 tiles, scaled by 0.42 |
| Triangles | 60 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#9CA3C4` 52%, `#BDC5ED` 44%, `#FFFFFF` 4% |
| Moving parts | None |

## gate

![gate](kenney-models/gate.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `sign-highway-wide.glb` |
| Used for | Over the road where it enters a namespace |
| Look | One long green sign on a beam between two pale blue posts. |
| Fit | Spans the road, with a post on each pavement. It runs from north to south (Z). |
| Size in the file (X, Y, Z) | 0.13 × 0.71 × 1 |
| As drawn (X, Y, Z) | 0.11 × 0.57 × 0.8 tiles, scaled by 0.8 |
| Triangles | 144 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#666B80` 35%, `#339C75` 20%, `#9198B6` 18%, `#BDC5ED` 15%, `#A5ADD0` 8%, `#E5E5EE` 3%, `#7D829C` 2% |
| Moving parts | None |

## board

![board](kenney-models/board.webp)

| | |
|---|---|
| Kit and file | City Kit - Roads 2.2, `road-sign-street.glb` |
| Used for | At the kerb in the middle of a district |
| Look | A pale blue pole with two green street signs, one above the other, pointing different ways. |
| Fit | Stands on the pavement at the edge of a road tile. |
| Size in the file (X, Y, Z) | 0.2 × 0.47 × 0.2 |
| As drawn (X, Y, Z) | 0.16 × 0.39 × 0.16 tiles, scaled by 0.82 |
| Triangles | 154 |
| Materials | colormap, texture `roads.png` |
| Colours in the file | `#949BB9` 52%, `#47B07E` 28%, `#666B80` 10%, `#BDC6EE` 4%, `#A7AFD2` 3%, `#8086A0` 2% |
| Moving parts | None |
