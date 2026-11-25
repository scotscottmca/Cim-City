---
description: "What the CimCity map is for, how it works today, what it has to keep doing, and what it has to get better at."
---

# CimCity map: context for a rebuild

This is the brief for anyone rebuilding the CimCity map. It covers what the map is for, how it works today, what it must keep doing, and the performance it has to reach. Read it with [DESIGN.md](../DESIGN.md) (tokens, components, map rules), [the live contract](live-contract.md) (the API the map talks to), and [the style guide](style-guide.md) (any user-facing copy).

## Goal

CimCity turns the Common Information Model (CIM, what most people call WMI) on a Windows computer into an isometric city you can explore. People use it to learn what's on a machine and how the classes relate, without writing a single query.

- **Districts are namespaces.** `root\cimv2` is Downtown, `root\wmi` is the Industrial Zone, the Microsoft Configuration Manager site is its own campus.
- **Buildings are classes.** A building's height is its instance count. Abstract classes are blueprints with no residents.
- **Residents are instances.** You enter a building to see them, one per floor.
- **Streets are inheritance.** Buildings on the same street share a base class. Searching a class gives directions along its inheritance chain.
- **Transit is relationships.** Subway lines are association classes; in Configuration Manager, highways and trains are ID properties that link classes.
- **Overlays:** **Traffic** (live CPU, process, disk, network, and memory load), **Zoning** (where a class comes from: `CIM_`, `Win32_`, `MSFT_`, vendor), and **Underground** (transit).

The audience is Windows and Configuration Manager administrators who are curious, not CIM experts. It should feel fun to explore and never feel slow.

## Where the map runs

One page, `web/index.html`, runs in three hosts. It must work in all three, offline, with no build step beyond `web/build.py`.

| Host | How the page gets data | Notes |
|---|---|---|
| Website (learn mode) | Built-in sample cities, or an export file the user opens from **Data** | Served from GitHub Pages at cimcity.app. Paths `/learn/cim/` and `/learn/configmgr/`. |
| **Desktop app (most important)** | `CimCity.Desktop.exe` (.NET 10, WinForms, one WebView2) answers the same contract over `chrome.webview.postMessage` | Self-contained single exe plus a `web` folder, served at `https://cimcity.example/`. MI .NET API, multithreaded. |

The desktop app is the primary product. Optimize for WebView2 on Windows 11 and Windows Server, including machines without a usable GPU.

## Scale and data

- A real machine has about 9,000 classes: `root\wmi` about 7,100, `root\cimv2` about 1,300, `root\StandardCimv2` about 230, then a long tail of small namespaces. A Configuration Manager site adds about 1,500.
- Buildings start with unknown height and grow as background counts arrive (`/api/count`), so the map changes while people look at it.
- Win32_Process alone can have 300+ residents; hosts cap a building's list at 200 and the page adds busy processes from the Traffic reading.
- Format: `cimcity/1` (see the import format section of [the guide](guide.md)). `web/dist/big.json` (after a build) or a generated export of similar size is the benchmark city.

## How the map works today

Everything is in `web/index.html` (about 2,500 lines). Key parts:

- **Model:** `normalize()` turns an export or live data into namespaces and classes. `buildModel()` lays out the region of towns (`makeTown`, `placeTowns`, `buildRoads`, `estatesOf`), then streets, lots, and buildings (`M.blds`, `M.rows`, `M.labels`, `M.trees`). `buildTransit()` adds subway, highway, and train lines. Layout is deterministic: it depends only on namespace and class names. Roads between towns are L-shaped where that crosses no third town; otherwise a Z with a jog between the gates or just past the town in the way (`buildRoads`). After the towns, roads and depots, `terrain()` lays out the scenery, seeded from the names and never moving anything: a rail line between the two biggest towns (`M.rail`, routed by `buildRoads` from gates 4 tiles along from the roads', not in `M.net`), a river (`M.river`) from the north edge to the sea (a cheapest path over the 2-tile cells, round towns and depots, crossing a road or the rail only straight across a straight piece), bridges where it does (`M.bridges`), and hills (`M.hills`). `renderWorld` turns them into points once: the river (two strokes) and hills (three rings each) go into the land at every zoom, the rail is one line far out and ballast, sleepers, rails and a platform at each end nearer, and the bridges' parapets show from mid zoom. A town added live keeps 3 tiles off the river and the rail (`placedTown`, `M.wet`), its road crosses the river only as at load (`fords`) and gets a bridge where it does, and nothing that stood moves. At night, zoomed far out, the river is a lighter blue (`riverFar`), so it does not read as a road.
- **Projection:** isometric, `P(i, j, z) = [(i - j) * 20, (i + j) * 10 - z]`; a floor is 6 units tall.
- **Rendering:** one 2D `<canvas id="city">` paints everything that stands still (land, streets, street names, buildings, trees, masts) for the window plus a 12.5 percent overhang, in painter's order, at every zoom (`paint()`, `draw()`); detail follows the zoom (far: flat blocks and tree dabs; windows, roof details and street names come in as there are pixels for them). The SVG `#map` on top holds only overlays: transit lines, route marks, signs, pins, hover and selection. There is no DOM node per building: `hitBld` finds the building under a point for clicks and hover.
- **Backdrop:** a second canvas, `#far`, under `#city` holds the whole region painted once, small and flat (`paintMip`, 4 megapixels at most), placed in map coordinates (`placeFar`). Mid-gesture, zoomed out or dragged past the overhang, it shows a blurred but right city instead of plain ground (`showFar`; hidden while `#city` covers the window, because a software compositor blits it even when covered). At the whole-region zoom it has the pixels and is the view: `#city` is hidden and a commit paints nothing. It refreshes in 12 bands, one a task (`refreshMip`), every 5 seconds at most while counts or traffic change it.
- **Camera:** a `vb` viewBox. During a drag, wheel, pinch, or `animateTo`, only a CSS transform on `#mapMove` changes (`moveVB`), which composites the canvas bitmaps and the overlays: no vector re-raster at any zoom. The view commits about 200 ms after input stops (120 ms at first: a slow wheel burst on a GPU-less machine committed twice) (`setVB`): viewBox, one canvas repaint, signs. Nothing repaints in a gesture's first 250 ms; after that, only as a last resort (zoomed in more than 3 times, or the middle of the window has left the drawing).
- **Updates:** traffic results call `dirty()`: one repaint of the canvas about 300 ms later, never while the map moves (the commit repaints). A background count repaints a second later, and only when its building is in the drawing (the view and its overhang); elsewhere, and at the whole-region zoom, it waits for the backdrop's next refresh, which goes in bands (every 5 s, every second while the backdrop is the view). A building someone entered grows in view over 200 ms (one repaint per frame). A city keeps its model while the other tab shows (`data.model`).
- **Interaction:** select a building (outline, brighter faces, pin), enter it (interior tower of floors), search and route, district and town list in the side panel, zoom buttons, `+ - 0` keys, pinch and Ctrl+wheel (map only, never page zoom).
- **Change on the map:** the layout reserves spare lots (15% more than the classes of an estate, at least 3, shown as parks), and the region has one construction yard on open ground apart from the towns, with a road of its own (`M.yard`, `M.yardRoad`, not in `M.roads`). A class that appears takes a spare lot (smaller buildings, four to a lot, when all are taken), a crew drives from the yard along the roads, the building goes up in six stages as a frame under a crane, people walk in and the crew drives back; a class that goes is boarded up, then demolished; a namespace that appears is a new town in free ground; a count that grows adds floors under a crane. Sprites live on the `#life` svg layer (aria-hidden, at most 8 people and 2 crews at once, none while the map moves), the glow on the canvas, and a building is added to the model in place (`growCity`, `spaceEvent`): nothing that stood moves. `demo.*` and `?demo=story` play it on the sample city; `tests/story.py` drives it, and `tests/perf.py` has rows for a drag with crews and walkers (reported like any drag: no task over 50 ms).
- **Live features:** background counts, interior polling and CIM events, live Traffic polling (`/api/traffic`), all paused while the map moves or the tab is hidden. An open interior is rendered again only when its HTML changed, so a poll or a reading that changes nothing costs no layout and moves no focus.

## Performance today

`tests/perf.py` (Chromium, GPU disabled, on an Apple-silicon Mac; a GPU-less Windows VM is roughly two to three times slower per frame) on an 8,900-class city shaped like a real machine, before and after the canvas renderer. Work per drawn frame in ms (median / p95), the longest main-thread task in the scenario (the commit after a gesture), and main-thread tasks over 50 ms:

| Scenario | Before (SVG mid and near, canvas far) | After (canvas at every zoom) |
|---|---|---|
| Far drag | 9.1 / 13.0, task 48 | 9.3 / 14.4, task 37 |
| Far wheel zoom | 18.2 / 48.3, task 42 | 18.5 / 39.4, task 44 |
| Far pinch | 7.8 / 12.3, task 27 | 7.6 / 13.5, task 21 |
| Far commit (half-screen pan) | 28 ms of frame work, task 23 | 17 ms, task 16 |
| Mid drag | 8.7 / 31.8, task 28 | 9.8 / 13.1, task 21 |
| Mid wheel zoom | 13.1 / 31.8 (max 85), task 36 | 21.2 / 31.7 (max 39), task 31 |
| Mid pinch | 23.2 / 28.5, task 30 | 7.9 / 13.3, task 11 |
| Mid commit | 57 ms of frame work, task 28 | 7 ms, task 8 |
| Near drag | 8.1 / 18.3, task 13 | 9.5 / 12.8, task 25 |
| Near wheel zoom | 20.0 / 34.2 (max 60), task 18 | 18.5 / 33.6 (max 38), task 31 |
| Near pinch | 10.6 / 14.6 (max 51), task 18 | 6.4 / 7.3 (max 17), task 12 |
| Near commit | 42 ms of frame work, task 17 | 11 ms, task 11 |
| Mid drag while counts arrive | 7.1 / 75.5 (max 173), task 100, 1 long task | 6.1 / 10.0 (max 42), task 37, none |
| Far drag while counts arrive | 6.4 / 10.2, task 48 | 6.3 / 9.0, task 47 |
| SVG nodes far / mid / near | 434 / 12,178 / 4,255 | 117 / 136 / 144 |
| Canvas repaint far / mid / near | about 25 ms far on the lab VM (mid and near were SVG) | 17 / 3 / 2 ms on the Mac (the first paint after a zoom change up to twice that, while the previous frame's canvas commands flush) |
| Renderer memory, sample page then counted city | 182 then 469 MB (Mac headless; about 230 MB on the lab VM) | 186 then 360 MB (Mac headless): the city's share fell from 287 to 174 MB |

The Windows numbers (a lab VM without a GPU, a GPU machine with an RTX 2060 SUPER) are to be taken with the checklist under How to measure. Heights still load in about 20 seconds (six counts at a time in the desktop app); each landed batch costs one canvas repaint (2 to 20 ms by zoom) instead of per-building DOM work.

After the follow-up (backdrop, 12.5 percent overhang, no redraw at gesture start), same Mac and `tests/perf.py`, longest main-thread task in ms:

| Scenario | Before | After |
|---|---|---|
| Far drag / wheel / pinch | 32 / 34 / 20 | 7 / 5 / 4 |
| Far drag settle, far commit | 20, 17 | 3, 3 |
| Three Ctrl+wheel notches, first frames (far / mid / near) | 19 / 24 / 11, each with a repaint | 4 / 4 / 7, no repaint |
| Settle after those notches (far / mid / near) | 13 / 10 / 6 | 10 / 8 / 6 |
| Mid drag, near drag (500 px, past the overhang) | 18, 23 | 11, 11 |
| Mid drag settle, near drag settle | 9, 9 | 8, 8 |
| Settle after two notches out from mid | 16 | 11 |
| Far drag while counts arrive | 38 | 4 |
| Two notches out from mid, before the settle | 14 percent of the window plain ground where the city belongs | 0 percent |

Known weak spots:

- Between the whole-region zoom and `FAR_W` (a view 3,200 to about 20,000 wide on the big city) the commit still paints flat blocks as vectors: 13 to 24 ms on the Mac at 16,000 wide, the heaviest commit left. Painting it in bands behind the backdrop is the next step if the lab VM needs it.
- The settle after a zoom at town and street level repaints the whole canvas: about 30 percent cheaper with the smaller overhang, no more.
- Past the overhang at street level the backdrop is a smear (one of its pixels is 20 px), and plain ground beyond 32 times (`FAR_MAG`). While it shows, a software compositor blits two scaled layers a frame.
- Labels outside the overhang appear at the settle: the svg is 125 percent of the window.
- Wheel and pinch frames are pure compositing of a 125 percent bitmap: on a machine without a GPU the software compositor's scaled blit, not the page, sets the frame cost (about 18 ms on the Mac).
- Hover and tooltips: there are no DOM buildings any more, so the hovered building is found by hit test and named by an svg caption; screen readers reach buildings through the side panel, as before.
- The first `/api/traffic` read takes 1 to 4 seconds; Traffic updates every 3 to 4 seconds in practice.

## What must keep working

- Every feature above, in all three hosts, with the same live contract.
- The `vb`, `setVB`, `zoomAt`, `fitWorld`, `lookAt`, `M.blds`, `hitBld`, `paint`, `M.painted`, `M.paints`, and `routeTo` hooks the tests and the desktop self-test use, or updated tests that cover the same behavior.
- Accessibility: the side panel is the keyboard and screen-reader route to every building: its list of towns opens a town's neighborhoods, a neighborhood opens its buildings (200 at a time, then **Show more**), and a building button opens the same panel a click on the map does (`tests/smoke.py` counts the buttons against `M.blds`). A level's list is built when it is shown, never on a pan, a zoom or a paint, and a live count changes one button's text in place; selection is not shown by color alone; map captions are not tap targets (WCAG 2.5.8); reduced motion is respected; 0 axe violations.
- Deterministic layout; live counts never move a town or building.
- The sample cities look good, not only big live machines.
- No new runtime dependencies, nothing loaded from the network (the desktop app runs offline), no WebGL as the only path (Chromium is removing its software WebGL fallback, and VMs often have no GPU).

## Performance targets

- **Desktop app, GPU-less VM (the lab VM):** every pan, zoom, and pinch frame at the display floor (31 ms), including wheel zoom at near zoom; no long task over 50 ms during a gesture; the commit after a gesture under 50 ms.
- **Desktop app, machine with a GPU:** no frame target of its own (60 fps outside RDP was dropped on November 19, 2026: no device in the rounds can show it).
- **All heights loaded:** under 20 seconds in the desktop app, without hurting frame rate while they load.
- **Memory:** renderer under 300 MB with the big city loaded.
- **Website:** the same targets in desktop Chrome and Edge; usable on a phone.

## How to measure

- `tests/perf.py` (Chromium with the GPU disabled): an 8,900-class city served live; drag, wheel zoom, pinch and the commit after a gesture at far, mid and near zoom, drags and idle while counts arrive, a gesture's first frames (no repaint allowed) and its settle redraw as separate rows, a screenshot two Ctrl+wheel notches out before the settle (`tests/out/zoomout-*.png`), renderer memory, svg node counts. Frame cost from a trace per scenario, `--why` for a breakdown, `--strict` for the targets above, `--dist <web/dist>` to benchmark another build (before and after).
- `tests/smoke.py`, `tests/live.py`, `tests/zoom.py`, `tests/a11y.py` (axe at `/tmp/axe`), `python3 web/build.py --self-check`.
- On Windows, a lab VM with no GPU and a GPU machine (RTX 2060 SUPER), the desktop app with the real machine's classes:
  1. `dotnet publish` the app, run `selftest.cmd`, then start `CimCity.Desktop.exe` and let the counts finish (the home sheet's buildings stop growing; about 20 s). Task Manager, Details: the `msedgewebview2.exe` renderer for CimCity should sit under 300 MB (the lab VM was 230 MB before this change) and under 20 percent of a core while counting, near 0 idle.
  2. Start the app with `--remote-debugging-port=9222` in `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` (the variable WebView2 itself reads) and record a Performance trace from `edge://inspect` (or the frame script over CDP) while you: drag for 3 s at the whole-region view, at a town (viewBox about 3,000 wide) and at street level (about 1,200); Ctrl+wheel in and out 6 notches at each; pinch on a touch screen or trackpad at each; release and wait for the commit. Expect every frame at the 31 ms display floor on the lab VM (the compositor blits one bitmap; no RasterTask bursts), no main-thread task over 50 ms, and the commit after a gesture (the `paint` call inside `setVB`) under 50 ms at every zoom; on the RTX machine 60 fps throughout.
  3. In the DevTools console (a Debug build, or over the debugging port of step 2: a Release build has no F12): `paint(); M.paintMs` at each zoom gives the repaint alone. Expect about 25 to 30 ms far (9,000 blocks), under 10 ms mid and near on the lab VM; a few ms on the RTX machine.
  4. Turn Traffic on and drag while readings land; open Win32_Process and watch its floors update; switch theme, Zoning and Underground; select, route, enter and leave a building: each should repaint once and stay at the floor.
  5. If the lab VM is still short of the floor, try `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--disable-gpu-compositing` (skips WARP for a plain software compositor) and compare the same trace; report both.
