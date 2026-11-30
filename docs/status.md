---
description: "Where CimCity stands as of November 30, 2026: what's shipped, what's open, and the recommended next steps."
---

# Project status

**November 30, 2026.** This repository started fresh on November 24 from the archive repository's main. The archive keeps the full history, the old issue numbers (#1 to #184) and the long status notes with every measurement.

**The owner's rule for now:** no performance or device testing until feature work is done. Functional suites (smoke, live, zoom, a11y, story) still run on every PR.

## Shipped

November 27 to 30:
- **Rail and port** (branch `feat/rail-and-port`, issues #70 and #71; part of #64): three more kits from the pack.
  - **Rail:** a station at each end of the line and a train standing on it (an engine and two to four wagons, picked by seed), from the Train Kit. The track stays drawn: the kit's pieces fit the lattice at the train's scale, but they are half a tile of sleepers with no bed, and the kit has no level crossing for where the line shares or crosses a road. The kit has no station, so the station is a baked scene of the Industrial kit's hall, a platform and a canopy.
  - **Port:** piers on the shore south of a port town or a ConfigMgr port estate, boats and houseboats moored at them, cargo on the sand, buoys, and four to nine boats and ships at sea on every map. The Watercraft Pack has no dock, so a pier is its ramp and the Pirate Kit's platforms.
  - **Rules and checks:** nothing stands on a road, in a town, on a bridge or in the river mouth, and ten story checks hold that on the sample city and on 20 generated regions. Far zoom is unchanged.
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

The pack bake, the trees, the ground, the water, the rail and the port are in. What's left of the map work is traffic, and the last boxes on #58, #62, #64, #70 and #71.

1. **Always-on traffic (#61):** cars between linked classes, congestion on busy links, and no Traffic toggle. Associations and references only, unless the owner adds base-class links.
2. **Search shows the building first (#55):** small and independent of the art work, so it fits anywhere.
3. **Close #58 and #62:** each asks for renders of a schema-only `root\wmi` city, which needs an export of that namespace.
4. **Close #70 and #71** after the owner's look at the stations, the train, the piers and the boats. Three follow-ups, if wanted: a train that moves when Life is on; the kit's sleepers and rails laid over the drawn ballast; and a rail line that keeps off the roads. On big regions it shares cells with them, so an end can have no room for a station (it then has none, where a drawn platform stood before) and the line no clear straight for a train: of 20 generated 14-town regions, 5 had both stations, 8 one and 7 none, and 5 had no train.
5. **The rest of the pack (#64):** rule the optional kits in or out on the issue.
6. **Polish in the gaps:** the app icon (#56), methods as buttons (#51), themed host dialogs (#50).
7. **Then the performance phase:** #8, #9, #10, and the performance boxes left on #7, #13, #14 and #19. It includes the cost of drawing the new ground props (about 10,900 on the sample city, and 40,000 to 65,000 on a large region) and the size of the rail and port sheets (2.6 MB of PNG, 18 MB decoded for both themes).

**Waiting on the owner:**
- **#16 and #5:** the REMOTEUI visit in the week of November 30, to fix the client (inactive since July) and tick the client-side box.
- **#53:** a way into DevTools; the remote-debugging port on the issue needs no keys.
- **#6:** the signing choice (Azure Trusted Signing or a Key Vault signer) and its secrets.
- **#61:** whether base-class links count as traffic.
- **#70 and #71:** a look at the stations, the train, the piers and the boats, and whether the train should move.
- **#64:** which of the optional kits are in.

## Open issues

| # | Priority | Issue | Left |
|---|---|---|---|
| #55 | P2 | Search: building first, then directions | All of it; small. |
| #58 | P2 | Map: river and coast from water tiles | Drawn in code in #69. Renders of `root\wmi`, then close. |
| #61 | P2 | Map: always-on traffic and congestion | All of it; the largest. The owner's call on base-class links. |
| #62 | P2 | Map: the whole Industrial kit | Done in #69. A schema-only `root\wmi` render, then close. |
| #64 | P2 | Art: the Kenney All-in-1 pack across the map | The optional kits ruled in or out. |
| #70 | P2 | Map: the rail line from the Train Kit | Stations and a train are in; the track stays drawn. The owner's look, then close. |
| #71 | P2 | Map: the port from the Watercraft Pack | Piers, moored boats and boats at sea are in. The owner's look, then close. |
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

24 open (`gh issue list` shows 26 until #69 merges and closes #59 and #60). Closed since the move: #59 (tree sprites), #60 (ground props), #4 (remote machines), #15 (ConfigMgr client side), #17 (win-arm64 zip), #48 (town layout), #49 (client notification control), #18 (OpenStreetMap investigation, not planned).
