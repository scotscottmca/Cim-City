---
description: "Where CimCity stands as of January 2, 2027: what's shipped, what's open, and the recommended next steps."
---

# Project status

**January 2, 2027.** This repository started fresh on November 24, 2026 from the archive repository's main. The archive keeps the full history, the old issue numbers (#1 to #184) and the long status notes with every measurement.

**The owner's rule for now:** no performance or device testing until feature work is done. It was lifted for the validation of phase 1 on January 1, 2027 (`docs/intent/phase-1.md`). Functional suites (smoke, live, zoom, a11y, story) still run on every PR.

## Shipped

January 2:
- **The railway, the trams and the metro in the rewrite** (#87, closed): the main line follows the namespaces, and extra lines join those that have a provider in common. Tram lines run from a `CIM_*` class to the classes that inherit from it. Each provider has a metro station, and **Metro** (Ctrl+M) shows its line under the city. Cars don't wait at level crossings yet.
- **Emergency services and garbage in the rewrite** (#90, closed): police come for what's stuck, ambulances for services and programs that failed, and fire crews for hardware. A button counts them, and its list says what's wrong, since when, and what you could do. They only show it: nothing changes the device. A deleted class's building is boarded up, and a garbage truck takes it away. In CI, six real troubles made on the runner were all noticed. Hardware trouble is only tested with made-up readings.
- **Real traffic in the rewrite** (#88, closed): what the device does is cars and trucks on the roads, between the buildings it's about: processor time, disk and network use, TCP connections, pipes, and what WMI's own log tells. They keep right, keep their distance, wait at the traffic lights and park at the kerb. The sign of a busy building says why it's busy. In CI, with the cars driving and no graphics card, the app takes 7.0% of the processor in view. Where Windows shows no animations, as on Windows Server, the cars stand still. Crews and the taxi don't obey the lights yet.
- **Weather in the rewrite** (#143, closed): the processor's load is the sky over the city: clear, cloudy from 20%, smog from 50% and a storm from 90%. Free memory is the water in a tower near the centre, and it runs dry as memory fills up. A line at the bottom of the window says the same in words, and pointing at the tower gives the numbers. The sky can be turned off in Settings. Inside a building there's no weather.
- **Day and night in the rewrite** (#144, closed): the city is light from 07:00 to 19:00 by the device's clock, and dark the rest of the time, with a bluish light from the moon. It changes while the app is open, also after the PC slept or the clock jumped. Settings has **Day and night**: follow the clock, always day or always night, and it applies at once. Inside a building it's always as light as by day, because dark rooms mean something else there.
- **The rewrite pauses in the background, and has a resource budget** (#92, closed): while the window is minimised, or another program is in use, nothing is drawn, counted or moved. `app/measure.ps1` holds the exported app to statement 51's limits, and CI fails above a ceiling. On CI's machine, with four cores and no graphics card: 3.4% of the processor in view, 0.1% in the background, 0.0% minimised, 1.0% for reading WMI, and 488 MB of memory. In 3D on the development machine: 1.5%, 0.0%, 0.1%, 1.0% and 865 MB. The measurement found that the 2D view drew its whole window in every frame, 27% of the processor, which is fixed. In the same change, the plots for the city's own services and what traffic, emergencies and building sites share.
- **The models for traffic, transit, emergency services, construction and the water tower** (#96): 34 new ones in both sets, all of them from ANIMPIC's packs in the real set. The features that use them follow.

January 1:
- **Phase 1 of the rewrite is finished and validated** (`docs/intent/phase-1.md`): a table with every promise of the milestone "Explore the city" and what proves it, and a first baseline of processor use and memory for #92. One check is for later: a Session Host session (#140). Phase 2 is version 1, and starts with #92.
- **The interiors in the rewrite are finished** (#85, closed): a class that's never counted, or that can't be read, can now be chosen like an empty one. Its building stays shut, and the panel says why and lists the properties an instance would have. When the number of instances of a class changes while the user is in its building, nothing moves: a line in the panel says so, and **Refresh** reads the class again and keeps the filters. Both are the owner's decisions, and statement 39 of the intent has them.
- **The rewrite adds nothing to the registry** (#110, closed): Godot asked DirectInput for game controllers at every start, and Windows then wrote registry keys for each device that looks like one. A small native extension, `no-controllers.dll`, now turns that off before Godot looks. CI fails when the app adds such keys, and every run proves that by checking an export without the extension.
- **Buildings, size and names in the rewrite are finished** (#84, closed): the owner decided that associations stay uncounted, because reading one can take minutes, so their buildings keep the smallest size. Statement 12 of the intent now says so. The app already worked that way.

December 31:
- **Search, "go direct" and the taxi tour in the rewrite** (#86): Ctrl+F, or the box over the list, finds a class by its friendly or its raw name and says which namespace each result is in. Every result has both ways to get there. **Go direct** arrives at once, inside the building when it opens. **Take the tour** leaves in a yellow taxi from the rank nearest the camera and drives along the roads to `root`, the namespace, the district and the class, with a sign at each stop. It takes 25 seconds at most on any device, because the taxi is faster, and seen from higher up, where it's far. The tour is what Enter does the first time, and after that it's the way chosen last. Escape, the button on the trip's panel, moving the map or another search ends a tour at any time. The map has new pieces for it: a rank in every town and in every district of a city, a gate over each road into a namespace, and a board in each district. They're ANIMPIC's models, with Kenney's under the same names in the free set.

December 30:
- **Filters in the house and the flats, and something to see for a class with no instances, in the rewrite** (#85): **Show only** now works in every building that opens. The rooms of what matches stay as they were, every other room goes dark, and nothing moves. A class with no instances can now be chosen too: the view moves to its house, which stays shut because nobody lives there, and the panel lists the properties an instance would have, with the kind of value in each.
- **The computer's tower in the rewrite** (#85): the city that has `Win32_ComputerSystem` has a glass skyscraper with a spire in its centre, on a square of its own, 1.7 times as high as the tallest block of flats. A label with the computer's name makes it easy to find, in 3D and in 2D. Choosing it moves the view there and opens a panel with the computer's properties and linked buildings. It has no inside: what's in the computer is the city around it. No other class gets a skyscraper, and neither does a town or a village. The tower and the square's pieces are ANIMPIC's, laid out by hand.
- **Go inside a shop, a supermarket or a warehouse in the rewrite** (#85): a class with 100 instances or more now has a building that fits it, with a product or box for each instance on shelves grouped by a property. **Shelved by** changes the property, and **Show only** filters: what matches keeps its colour, everything else goes dark. The panel has totals, the biggest groups and a list of the instances. Six classes also have empty boxes for what's off and boxes on the floor for what's worth a look. A warehouse holds 5,040 boxes, and beyond that a box stands for 10 or 100. The app reads at most 50,000 instances.
- **Go inside a block of flats in the rewrite** (#85): a class with 5 to 99 instances is now a block with a flat for each of them, one to four entrances wide and 3 to 13 storeys high. The front lifts off to show them. For network adapters, disk partitions and load order groups, furnished flats with lit windows are in use, and dark ones aren't. Spare flats are laundries. The biggest blocks have a sign for each floor, and choosing a flat moves the view in to it. The block is ANIMPIC's own from their New York pack, and its rooms were furnished by hand.

December 29:
- **Go inside a house in the rewrite** (#85): click the building of a class with one to four instances, or press Enter on its row. The view glides down to the house, the roof lifts off, and each instance has a furnished room with a sign. A panel beside it has totals, a row for each instance, all the properties of the chosen one and the buildings of linked classes. For disks, each cardboard box is a tenth of the disk that's in use. The house is ANIMPIC's own, with every piece placed by hand. With no graphics card there's no flight, and in 2D the house opens in 3D.
- **The rewrite's city uses ANIMPIC Studio's models** (#96): warmer colours, roads with crossings, leafy trees and taller towers. They're licensed and may not be in a public repository, so they're in the private `cim-city-art`, and CI fetches them with a read-only key and encrypts what it uploads. Builds without access, such as a fork's, get Kenney's as a stand-in. These models are for good: CIM City's own, from Blender, now only fill the gaps (#104), and Kenney's aren't mixed in. Each model has simpler versions for far away: without a graphics card, forced 3D takes 116 to 343 ms a frame against 122 to 463 with Kenney's, and 2D takes the same as before. On the development machine, processor use (1.5%) and memory (about 750 to 830 MB) are about the same too. Also fixed: the first truck, cone or barrier to appear was missing for one frame.
- **The app's CI check takes about 10 minutes, not 25:** its export step waited 15 minutes for .NET's idle build helpers.
- **Friendly names, fences, roadworks and crews in the rewrite** (#84): every class shows a friendly name with the raw one underneath, in the list and on the signs. What the user isn't allowed to read has a fence round it on the map, and what fails for another reason has barriers, lights and cones, with the full reason under the pointer. The app keeps counting while it's open, and when a class changes size a truck drives over, closes half the road while the building changes, and drives back. On the development machine the app takes about 1% of an 8-core processor and 750 MB with the city in view, and WMI's providers took 0.7% on average during the first count.
- **The rewrite draws the city** (#84): roads, ground, parks and a building for every class, in 3D or as a 2D map from above, with the same layout and controls. Each class is counted slowly in the background, and its building gets one of eight sizes from its number of instances. Pointing at a building shows its class, namespace, district and count, and choosing a row in the list goes there. On the development machine, 8,491 classes take about 8 minutes to count, with WMI's providers at 0.9% of an 8-core processor on average and 11% for a few seconds. On CI's software adapter, a moving 2D view takes 34 to 63 ms a frame, short of 30 frames a second, on a shared 4-core runner. Forced 3D takes about 265 ms there. It uses Godot's Compatibility renderer without a graphics card, because Forward+ took 577 ms and crashed on Windows on Arm.
- **Every Kenney model in the rewrite is recorded** (#103): 32 so far, from four kits, in `docs/kenney-models.md`, with its file, size, fit, materials, colours and a picture. A test fails if the app has a model with no complete record. CIM City's own models (#104) are designed from it.
- **The rewrite lays the device out as a region** (#83): every namespace is a city, town or village by its class count, with districts by subject, streets that grow out from a centre, and roads that reach every building. The development machine's 101 namespaces and 8,491 classes take under a second. The same device gives the same city on every launch, and another device gives a different one, from a hash of Windows' machine ID. The layout is plain C#.

December 28:
- **The repository is public** (#106), so its CI runs are free. The full history, issues, pull requests, CI logs and stored test results were checked first: no secrets, and nothing personal beyond the commit authors' email addresses and two test machines' names. Secret scanning, push protection and private vulnerability reporting are on, and an outside contributor's CI run needs approval.
- **The v0.9.0 release is deleted.** Its tag stays. Until the next release, today's app comes from the zips of a Desktop run.
- **The rewrite chooses 3D or 2D by itself** (#81, closed): it starts in the 3D renderer, and on a software adapter it starts itself again once in the 2D one. Settings can override that, and keeps the choice in `%APPDATA%\CimCity\settings.json`. Checked on a PC with a graphics card and, over Remote Desktop, on a server without one (`docs/intent/smoke-rounds.md`).
- **Test B passes, so the city layout can start** (#79, closed). On a Hyper-V virtual machine with no GPU, over Remote Desktop, the 2D city runs at 30 frames per second on 9.2% CPU, against a target of 10% and a ceiling of 20%. That needs buildings drawn once and kept, and half resolution. Forced 3D works there too, at 60.5% CPU. The registry keys (#110) are what's left of test E. Results are in `docs/intent/engine-choice.md`.
- **The rewrite reads every namespace** (#82): `root` and everything under it, 101 namespaces in about 10 seconds on the development machine as a standard user. The 13 that user can't open are fenced off, any other failure is roadworks with its reason, and hovering shows the reason in full. Opening a class reads it and marks it the same way. Windows Installer classes are never read. It's still a list: the fences and cones are drawn with the city. CI compares every namespace with PowerShell's own walk, as a new standard user.
- **The rewrite has started: the app skeleton** (#80), in `app/`. One window on Godot 4 with C# lists every class of `root\cimv2`, read in the app itself. CI runs the exported app as a new standard user from a read-only folder on Windows Server 2025 and Windows 11: it uses nothing that isn't in its folder or part of Windows, and writes only `%LOCALAPPDATA%\CimCity\app.log`. It also ran on the RTX 2060 SUPER over Remote Desktop.
- **The real rewritten app is tested in CI** (#100), as part of the required check `desktop-windows`: GdUnit4Net's tests and `app/check-app.ps1`. The check now also needs today's app to pass on both architectures.
- **No renderer caches left behind** (#109): the app removes what Godot leaves in `%APPDATA%\CimCity` when it starts and when it closes. Checked on a GPU and on a software adapter, both with the 2D-capable renderer the skeleton uses. The registry keys (#110) are still added.
- **The site is published again** (#113), from `main`, now that the flaky check is fixed.

December 26:
- **The gaps in the intent are settled** (`docs/intent/INTENT.md`, now 68 statements). The rewrite's beta uses Kenney's models and version 1 uses CIM City's own, scripted and modelled in Blender. The rewrite is test driven. Settings go in `%APPDATA%\CimCity`, and the log and saved cities stay in `%LOCALAPPDATA%\CimCity`. The size bands, the layout seed, the railway, the sample city and the usage ping are settled too.
- **The real desktop app is tested in CI** (#98, #99): `tests/desktop.mjs` now drives it on both hosted runners and counts as part of the required checks. It opens the debugging port with one policy value and removes it again. With `--input` it also checks F12, right-click, an external link and Save with real keys and clicks, and then that the window closes cleanly.
- **Milestones:** the rewrite issues have a `rewrite` label and three GitHub milestones: "Explore the city", "v1" and "v1.5".
- **Issues:** nine older ones closed, with their unfinished checks moved to #92, #95, #101 and #105. #98 to #101 opened for testing, and #102 to #106 for the new decisions.
- **Engine smoke test on the GPU machine** (#79): tests A and D pass over Remote Desktop on an RTX 2060 SUPER, and this device's half of E passes in part (#109, #110). Results are in `docs/intent/engine-choice.md`.
- **The engine is Godot 4 with C#** (#79, decided December 27), on one condition: test B, the 2D city over Remote Desktop on a server with no GPU, had to pass before the city layout (#83) starts. It passed on December 28.
- **How the rewrite is tested** (#100, decided December 27): GdUnit4Net, the engine's own test runner, plus a small check that starts and closes the exported app from outside. Both were tried on the smoke app in CI, with Godot 4.8 and .NET 10. The plan, the results and the manual checks are in `docs/test-plan.md`.
- **Two flaky checks fixed:** the live suite's poll overlap check (#113) and the desktop self-test's count of open subscriptions. Both were races in the tests, not in the app.

December 16:
- **What CimCity was meant to be** (`docs/intent/INTENT.md`): 66 numbered statements from an interview with the owner, each one checkable against the code.
- **Drift report** (`2026-12-16_DRIFT_REPORT.md`): 45 findings comparing the code with the intent. Every finding is settled. Some were settled by amending the intent: the Services desk is allowed behind its safeguards, the browser viewer stays until the rewrite can do everything it does, the renderer is chosen from the graphics adapter the app actually gets, and the app writes only to `%LOCALAPPDATA%\CimCity`. Four were accepted as they are. The rest go to the rewrite.
- **Where the code stands** (`docs/intent/STATUS.md`): each of the 66 statements rated done (18), partial (21), missing (12) or contradicted (15), with file references, the code no statement covers, and the five decisions the owner needs to make.
- **Rewrite issues #78 to #97:** one issue per gap, drafted in `docs/intent/TICKETS-DRAFT.md`.
- **Version 0.9.0** (#78): today's app is relabelled pre-1.0, because the engine rewrite will be v1 (statement 60). The csproj says `0.9.0`, `v0.9.0` tags the same commit as the old `v1.0.0`, and the `v1.0.0` tag and release are deleted.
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

1. **Finish phase 2's features:** construction (#89), and save and load (#91) are built, and land one after another.
2. **Polish the city's new look (#96):** the smallest size, which most classes have, has only two houses, so streets repeat. From far away the crossings look busy, and trees, fences and roadworks are hard to see.
3. **On today's app:** decide on the browser opening after a script navigation (#111). Fixes only.
4. **Before version 1 ships:** check 3D or 2D in a session that gets no graphics card on a server that has one (#140). The steps are in `docs/intent/smoke-rounds.md`.

**Waiting on the owner:**
- **A building that follows its class while the user is inside,** in real time: that's where the owner wants the interiors to end up (1 January 2027). The issue is #141.
- **#6:** the signing choice and its secrets.

## Open issues

| # | Priority | Milestone | Issue | Left |
|---|---|---|---|---|
| #6 | P3 | v1 | Desktop: packaging and signing for Windows 11 | The signing choice and its secrets. No installer. |
| #89 | P3 | v1 | Rewrite: construction for everything new | Being built. |
| #91 | P3 | v1 | Rewrite: save and load a city | Being built. |
| #93 | P3 | v1 | Rewrite: relaunch as admin | Can start. |
| #94 | P3 | v1 | Rewrite: usage ping | The Worker, the ping and the privacy page. |
| #95 | P3 | v1 | Rewrite: carry over what's kept | Can start. |
| #96 | P3 | v1 | Rewrite: ANIMPIC's art for the whole city | The city is done. Left: more houses and a clearer view from far away. |
| #104 | P3 | v1 | Rewrite: Blender models for what ANIMPIC's packs lack | People. |
| #141 | P3 | v1 | Rewrite: an open building follows its class in real time | Can start. |
| #142 | P3 | v1 | Rewrite: the Services desk | Can start. |
| #145 | P3 | v1 | Rewrite: the sample city | After save and load (#91). |
| #140 | P4 | v1 | Rewrite: check 3D or 2D in a Session Host session before version 1 ships | Round 2 in `docs/intent/smoke-rounds.md`, with the build that's going to ship. |
| #97 | P4 | v1 | Retire the browser viewer, export script and site | Blocked until the rewrite catches up. |
| #105 | P3 | v1.5 | Rewrite: ConfigMgr city | After version 1. |
| #11 | P4 | v1.5 | ConfigMgr: review of the neighborhood grouping by a product expert | Needs an expert. |
| #12 | P4 | v1.5 | ConfigMgr live: test on a large site, more Site Traffic cases, non-ASCII site data and a remote SMS Provider | Needs a larger lab. |
| #9 | P3 |  | WMI provider host grows to 1 GiB over days, perf classes vanish and the self-test fails | Watch the provider host over days and record the result. |
| #56 | P3 |  | Desktop: give CimCity.exe its app icon (file, taskbar, window) | All of it; the `.ico` already exists. |
| #111 | P3 |  | Desktop: a script navigation within 5 s of a click opens the browser | Decide: a fixed list of links, or correct the comment. |
| #112 | P4 |  | Desktop: saving the export script asks whether to keep a harmful file | A line beside the button, or leave it to #97. |
| #101 | P4 |  | Device testing: run rounds unattended when device testing starts again | Parked until device testing starts again. |
| #102 | P4 |  | Usage ping: consider a hosted analytics service | An idea for later. |

22 open. Closed since the move: #87 (transit), #90 (emergency services and garbage), #88 (real traffic), #143 (the weather), #144 (day and night), #92 (the resource budget and the pause in the background), #81 (3D or 2D from the graphics adapter), #110 (the registry keys for controllers), #85 (the interiors), #84 (buildings, size and names), #86 (search, go direct and the taxi tour), #103 (the record of Kenney models), #83 (the city layout), #106 (going public), #79 (engine smoke test), #82 (every namespace), #80 (the app skeleton), #100 (the real app tested in CI), #109 (renderer caches) and #113 (the flaky check and the site deploy), #98 and #99 (the desktop app tested in CI, with real input), #5, #13, #14, #16, #19, #24, #50, #51 and #53 (built, or carried into the rewrite by #92, #95, #101 and #105), #78 (relabel as 0.9.0), #55, #61, #10, #7, #74, #75, #58, #62, #64 and #8 (replaced by rewrite issues #86, #88, #90, #92 and #96), #70 (rail), #71 (port), #59 (tree sprites), #60 (ground props), #4 (remote machines), #15 (ConfigMgr client side), #17 (win-arm64 zip), #48 (town layout), #49 (client notification control), #18 (OpenStreetMap investigation, not planned).
