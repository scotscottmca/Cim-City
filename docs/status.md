---
description: "Where CimCity stands as of December 16, 2026: what's shipped, what's open, and the recommended next steps."
---

# Project status

**December 16, 2026.** This repository started fresh on November 24 from the archive repository's main. The archive keeps the full history, the old issue numbers (#1 to #184) and the long status notes with every measurement.

**The owner's rule for now:** no performance or device testing until feature work is done. Functional suites (smoke, live, zoom, a11y, story) still run on every PR.

## Shipped

December 16:
- **What CimCity was meant to be** (`docs/intent/INTENT.md`): 66 numbered statements from an interview with the owner, each one checkable against the code.
- **Drift report** (`2026-12-16_DRIFT_REPORT.md`): 45 findings comparing the code with the intent. Every finding is settled. Some were settled by amending the intent: the Services desk is allowed behind its safeguards, the browser viewer stays until the rewrite can do everything it does, the renderer is chosen from the graphics adapter the app actually gets, and the app writes only to `%LOCALAPPDATA%\CimCity`. Four were accepted as they are. The rest go to the rewrite.
- **Where the code stands** (`docs/intent/STATUS.md`): each of the 66 statements rated done (18), partial (21), missing (12) or contradicted (15), with file references, the code no statement covers, and the five decisions the owner needs to make.
- **Rewrite issues #78 to #97:** one issue per gap, drafted in `docs/intent/TICKETS-DRAFT.md`.
- **Version 0.9.0** (#78): today's app is relabelled pre-1.0, because the engine rewrite will be v1 (statement 60). The csproj says `0.9.0`, and `v0.9.0` is released from the same commit as the old `v1.0.0`.
- **The rewrite:** the owner decided to rebuild CimCity on a C# game engine, with 3D on a hardware graphics adapter and 2D without one. Today's app gets fixes only, and the drift report is the rewrite's checklist. `docs/intent/engine-choice.md` recommends Godot 4 with C#, with MonoGame as the runner-up, pending a smoke test on Windows.

November 27 to 30:
- **Rail and port** (issues #70 and #71, closed; part of #64): three more kits from the pack.
  - **Rail:** three kinds of line, all on Kenney's track (a straight or a corner tile on each cell, bare rails across a road), and a train to suit each. A passenger line runs from the centre to the nearest suburb and ends in a quarter's square at each, where its station stands among the houses; its train is an electric set with a cab car at each end. A freight line from the port to the industrial zone has a goods yard with a crane at each end, and the same diesel at each end of its wagons. A loop round a town has one station and one engine in front: steam with coaches, a boxcab with its cars, or a tram. Lines keep off the roads but for a straight crossing, and off each other.
  - **Stations and yards from Kenney's pieces:** no kit has a station or a goods yard, so each is a baked scene. The station is the Building Kit's floor and columns, the Industrial kit's hall and the Retro Urban kit's bench. The yard is the Factory Kit's crane, crates and conveyor on the Building Kit's floor, with the Industrial kit's containers. Nothing in either is drawn in code now.
  - **Port:** piers on the shore south of a port town or a ConfigMgr port estate, boats and houseboats moored at them, cargo on the sand, buoys, and four to nine boats and ships at sea on every map. The Watercraft Pack has no dock, so a pier is its ramp and the Pirate Kit's platforms.
  - **Running:** with Life on and animation effects on, a train between two places runs there and back, led by the engine at that end and waiting at each; a loop's train goes round, stopping at its station; and the boats at sea sail a round. Nothing in the data drives them yet; that is for #61.
  - **Rules and checks:** nothing stands on a road, in a town, on a bridge or in the river mouth, and story checks hold that, the track and the boats' rounds on the sample city and on 20 generated regions. Far zoom is unchanged.
- **No walls round towns:** the raised edge and the pavement border round every town, and the wall round the ConfigMgr campus, are gone. Open ground runs up to the curb of a town's outer road.
- **Town edges from Kenney's pieces:** each town now has a broken line of trees, bushes and hedges round it, land to suit its kind (fenced fields round a suburb, stones, solar panels and tanks round an industrial town, sand and palms between a port and the beach, a fountain park by a city), and outskirts: houses in fenced gardens along the roads out of a city or a suburb, a signpost where a road leaves town, and camps in the woods. None of it is a class and none of it can be opened. The pieces come from the Nature, Suburban, Industrial, Pirate and Car kits, and two kits new to the map: Fantasy Town (hedges, fountain, cart) and Survival (camp, barrels, signpost). Mini Forest was checked and adds nothing.
- **Ideas for Kenney:** `tools/art/ideas/ideas.png` has mock-ups, built in code in Kenney's style, of the pieces no kit has (platforms, crossings, signals, buffer stops, rail bridges, a tunnel mouth, points, river and shore tiles, a wide road, a quay, a tower crane, and a barn, farmhouse and silo). They are for sending to Kenney, and are not on the map.
- **Branch line:** a second passenger line with three stations. On the sample city it runs from Standards Square in Downtown, straight through Financial District's square, and round to Vendor Heights' square, in place of the loop round Financial District whose station stood in a field. A region where no town's square can be run through still gets loops.
- **Crossings, signals and buffer stops:** the Train Kit has none, so other kits' pieces stand in: the Retro Urban kit's striped barricade and City Kit Roads' warning sign and traffic light at each side of a road crossing, a traffic light as a signal near each end of a line and before a loop's station, and the Retro Urban kit's concrete block as a buffer stop at each end of a line. #75 tracks replacing them.
- **Edge is always closed:** `tools/edge.mjs` starts Edge for the bake, the screenshots and any render check, and stops it when the script ends, fails or is killed. Before, a run that failed left a headless Edge behind.
- **Kenney only:** `CLAUDE.md` now says everything on the map comes from Kenney's kits, and that anything a kit lacks is raised with the owner before it is drawn in code.
  - **Site:** the screenshots and the share preview are re-rendered.
- **#69** (issues #59 and #60, closed; part of #58, #62 and #64): the art bakes from the owner's own Kenney zips, not a download.
  - **Trees and ground:** Nature Kit trees and bushes replace the drawn ones, and tufts, flowers, rocks and logs are scattered over open ground and parks.
  - **Water:** the river has banks, shallows and a mouth, the coast has a sand shore, and bridges have parapets and piers. All of it is drawn in code, because the kit's river tiles and bridge didn't fit.
  - **Industry:** industrial towns pick from at least eight models, and the kit's tanks, chimneys and containers stand in their park lots.
  - **Site:** the screenshots and the share preview are re-rendered.
- **#54, #57, #65** (issue #48, closed): towns are city blocks, not rows of dead-end streets. A flat namespace gets through rows, towns get blocks with crossings, and closes cluster in pockets off a collector street with wide bends.
- **#66** (issue #48): the site's screenshots and the map legend show the blocks, closes and wide bends.
- **#52** (issue #49, closed): the client notification control shows on device residents only.
- **#63:** the site credits Kenney in the footer and the terms.
- **#47:** a Markdown-only PR reports both required desktop checks. **#67:** Claude browses with the built-in browser; the Learn and context7 MCP servers are added.

November 26 and 27:
- **#45** (issue #4, closed): the City Gate in the Data dialog opens another machine by name over WinRM, falling back to DCOM. Windows sign-in first, the Windows credential box on a refusal, no passwords stored, eight recent names, and plain errors for a wrong name, TrustedHosts, WinRM off and access denied. Remote cities are read-only; the Services desk stays on this PC.
- **#44** (issue #17, closed): CI builds, self-tests and releases a win-arm64 zip on an arm64 runner.

November 25:
- **#27** (issue #14): day and night can follow the clock, 07:00 to 19:00, beside fixed Day and Night. Night stays the default.
- **#28** (issue #7): city services. Police = access denied, healthcare = failed reads, public transport = transit lines, garbage = deleted classes. A panel lists them; with Life on, vehicles drive out.
- **#29** (issue #19): CPU as the sky (clear, cloud, smog, storm) and memory as a water tower in the Traffic legend. `/api/traffic` gains memory `used` and `total`.
- **#30** (issue #13): hills, a river, bridges, a rail line and roads around towns in the way, all seeded from names.
- **#32** (issue #15, closed): the client's `root\ccm` namespaces as towns in the Windows CIM tab, with rides to their site objects when the ConfigMgr city is loaded.
- **#33** (issues #5 and #16, with #34): the Services desk. A session unlock and a native Yes/No box before every call, enforced by the host and logged to `invoke.log`. In ConfigMgr namespaces only four methods can be called: `RequestRefresh`, a one-device client notification (types 8 to 12), and two `CCM_ClientUtilities` methods.
- **#38, #42** (issue #13): a town added live keeps off the river and hills, its roads get bridges, and the river at night zoomed far out no longer reads as a road.
- **#39** (issue #19): the weather text is in the side panel too, and the exporter writes memory `used` and `total`.
- **#41** (issue #7): a count that times out is listed under healthcare as timed out; lists over 200 get **Show more**; the panel is in `tests/a11y.py`.
- **#26, #37:** a PR that changes only Markdown runs no tests. **#40:** the desktop selftest waits for a closing subscription instead of racing it. **#31, #35:** smoke runs on Windows; the stale-line check no longer races.

November 24: #21, #22 (security hardening), #23 (Kenney roads), and Dependabot (#1, #2, #3, #20).

The machine this is developed on is a ConfigMgr site server with the client installed, so #15 and #16 can be checked on real data there.

## Recommended next steps

The owner has decided on a rewrite on a C# game engine (`docs/intent/INTENT.md`, statement 42). Today's app gets fixes only. New features go into the rewrite, using the drift report as its checklist.

1. **Run the engine smoke test (#79)** in `docs/intent/engine-choice.md` on the test devices, including an RDP session to a server with no GPU. It decides between Godot and MonoGame.
2. **Start the rewrite** with the P1 issues everything else depends on: the app skeleton (#80), the renderer switch (#81), reading every namespace (#82) and the city layout (#83). The order and the five open decisions are in `docs/intent/STATUS.md`.
3. **Re-scope the older issues:** #55, #61, #10, #7, #74 and #75 are replaced in the rewrite by #86, #88, #90 and #96. #58, #62, #64 and #8 describe today's renderer. Decide which to close.

**Waiting on the owner:**
- **The smoke test results** on the test devices.
- **Re-scoping the open issues** for the rewrite.
- **#16 and #5:** the REMOTEUI visit, to fix the client and tick the client-side box.
- **#53:** a way into DevTools.
- **#6:** the signing choice and its secrets.

## Open issues

| # | Priority | Issue | Left |
|---|---|---|---|
| #79 | P1 | Engine smoke test on the test devices | All of it; blocks the rewrite. |
| #80 | P1 | Rewrite: app skeleton, portable and unelevated | Waits on #79. |
| #81 | P1 | Rewrite: choose 3D or 2D from the graphics adapter | Waits on #79. |
| #82 | P1 | Rewrite: read every namespace, fence what can't be read | Waits on #79. |
| #83 | P1 | Rewrite: city layout | Waits on #79 and the seed-key decision. |
| #78 | P2 | Relabel the current app as 0.9.0 | All of it; small. |
| #84 | P2 | Rewrite: buildings, size and names | Waits on #83 and the size-band decision. |
| #85 | P2 | Rewrite: building interiors and read-only queries | Waits on #80. |
| #86 | P2 | Rewrite: search, go direct, and the taxi tour | Replaces #55. |
| #87 | P2 | Rewrite: transit layers | What counts as connected namespaces. |
| #88 | P2 | Rewrite: real traffic | Replaces #61 and #10. |
| #90 | P2 | Rewrite: emergency services and garbage | Replaces #7. |
| #92 | P2 | Rewrite: resource budget and background pause | Related to #8 and #9. |
| #89 | P3 | Rewrite: construction for everything new | Waits on #83. |
| #91 | P3 | Rewrite: save and load a city | Waits on #83. |
| #93 | P3 | Rewrite: relaunch as admin | Waits on #82. |
| #94 | P3 | Rewrite: usage ping | Where it goes and who runs it. |
| #95 | P3 | Rewrite: carry over what's kept | When the sample city appears. |
| #96 | P3 | Rewrite: everything from Kenney | Replaces #74 and #75 for the rewrite. |
| #97 | P4 | Retire the browser viewer, export script and site | Blocked until the rewrite catches up. |
| #55 | P2 | Search: building first, then directions | All of it; small. |
| #58 | P2 | Map: river and coast from water tiles | Drawn in code in #69. Renders of `root\wmi`, then close. |
| #61 | P2 | Map: always-on traffic and congestion | All of it; the largest. The owner's call on base-class links. |
| #62 | P2 | Map: the whole Industrial kit | Done in #69. A schema-only `root\wmi` render, then close. |
| #64 | P2 | Art: the Kenney All-in-1 pack across the map | The optional kits ruled in or out. |
| #74 | P3 | Map: replace what is still drawn in code with Kenney pieces | All of it; stays drawn for now by the owner's call. |
| #75 | P3 | Rail: proper level crossings, signals and buffer stops | Stand-ins from other kits are on the map; real pieces, and gates that close, later. |
| #6 | P3 | Desktop: packaging and signing | The signing choice and secrets. |
| #8 | P3 | Map: rendering slow with hundreds of buildings | Performance phase. |
| #9 | P3 | WMI provider host grows to 1 GiB (bug) | Performance phase: read the watcher's CSV. |
| #10 | P3 | Live city from WMI events | Performance phase: the `WmiPrvSE` budget. |
| #50 | P3 | Desktop: themed confirmation dialogs | All of it; the dialogs stay host-owned. |
| #51 | P3 | Services desk: methods as buttons | All of it. |
| #56 | P3 | Desktop: the app icon | All of it; the `.ico` already exists. |
| #5 | P4 | Services desk | The owner's call on a test instance, at the REMOTEUI visit. |
| #7 | P4 | City services | Performance only. |
| #11 | P4 | ConfigMgr grouping reviewed by an expert | Needs an expert. |
| #12 | P4 | ConfigMgr live on a large site | Needs a larger lab. |
| #13 | P4 | Region terrain | Performance only. |
| #14 | P4 | Day/night cycle | Performance only. |
| #16 | P4 | ConfigMgr phase 3: actions | The client-side box, at the REMOTEUI visit. |
| #19 | P4 | CPU and memory in the city | Performance only. |
| #24 | P4 | Housekeeping after the test rounds | The second test machine and the Mac. |
| #53 | P4 | Services desk: hand-made request checks | A way into DevTools. |

44 open. Closed since the move: #70 (rail), #71 (port), #59 (tree sprites), #60 (ground props), #4 (remote machines), #15 (ConfigMgr client side), #17 (win-arm64 zip), #48 (town layout), #49 (client notification control), #18 (OpenStreetMap investigation, not planned).
