# Drift report, 16 December 2026

Design compared: `docs/intent/INTENT.md` (60 statements, approved 16 December 2026), against `main` at 51917d1.

How deviations are classified: INTENT.md is the newest design. An older issue, design doc or code comment that records a choice INTENT.md now overrules doesn't make that difference intentional any more. Those findings are marked `Unexplained deviation`, and the older record is named in the Code line so it can be retired. A finding is `Intentional deviation` only where its record still fits INTENT.md.

Decisions on 16 December 2026: statements 43 and 48 were amended, so those findings are settled. Every other High finding was sent to the engine rewrite (statement 42); each carries a "Settled" line saying so. Medium and Low findings were triaged the same day; each carries a "Settled" line. INTENT.md was amended again on 26 December 2026 (among others, statements 49 on art and 54 on folders), so where a "Settled" line disagrees with it, go by INTENT.md.

Line numbers for `web/index.html` and `desktop/CimCity.Desktop/Program.cs` were read at 51917d1.

## INTENT.md

*   **[High] Unexplained deviation**: The Services desk calls CIM methods on the device, including ConfigMgr client and collection actions.
    *   Design: docs/intent/INTENT.md:87-94 (48): it never changes the device. No WMI method calls, no exceptions.
    *   Code: `POST /api/invoke` reaches `session.InvokeMethod` (desktop/CimCity.Desktop/Program.cs:1277-1370, call at 1356). The unlock and confirm dialogs are at Program.cs:714-719, and the allowed ConfigMgr actions at Program.cs:288-296. The desk UI is web/index.html:4367-4430, with "Send a client notification" at index.html:4405. Older records, overruled: issues #5 and #16 (both open) and commit d762926.
    *   Priority: The one "never, no exceptions" rule in the intent is broken by a shipped feature that can stop services.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner kept the Services desk. INTENT.md statement 48 was amended to allow method calls from the desk behind its safeguards (locked at launch, unlocked and confirmed in the app's own dialog, logged, this PC only, ConfigMgr allow-list). The code already meets the amended statement, so this is no longer drift.

*   **[High] Unexplained deviation**: Police respond to CimCity's own failed reads (access denied), not to hung processes or stuck services.
    *   Design: docs/intent/INTENT.md:41-42 (24, 25): police are for things that are stuck: hung processes, and services stuck in "starting" or "stopping".
    *   Code: `svcErr` dispatches police only on `err.code === 'denied'` (web/index.html:5072), as described at index.html:5059. Searching `Responding|Start Pending|Stop Pending` in Program.cs and index.html found nothing. Older records, overruled: issue #7, commit cb1a946, docs/guide.md:55.
    *   Priority: The service reports the app's own errors instead of the device's health, which is the opposite of what it's for.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose to build the emergency services only in the engine rewrite (statement 42). The current app keeps its read-error police and ambulances, and this finding stays open until the rewrite lands.

*   **[High] Unexplained deviation**: Ambulances respond to reads that failed for reasons other than access denied, there is no hospital, and none of the sick-software triggers exist.
    *   Design: docs/intent/INTENT.md:43-47 (26): an ambulance attends, and the patient goes to hospital, for an automatic service that isn't running, Service Control Manager stop or start failures, Application Error or WER crashes, and crash-looping.
    *   Code: `svcErr` with `police=false` (web/index.html:5072). The ambulance makes a plain out-and-back trip (index.html:5064-5070). Searching `hospital` in index.html found nothing, and searching `Service Control Manager|Application Error|Windows Error Reporting|EventLog|crash` in the host and page found nothing. Older record, overruled: issue #7, commit cb1a946.
    *   Priority: None of the required triggers exist, so the healthcare service shows nothing about the device.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose to build the emergency services only in the engine rewrite (statement 42). The current app keeps its read-error police and ambulances, and this finding stays open until the rewrite lands.

*   **[High] Missing implementation**: There is no fire service.
    *   Design: docs/intent/INTENT.md:48-51 (27): fire crews attend PnP problem codes, bad SMART health, and heat or battery problems.
    *   Code: searching `fire ?(crew|engine|station|truck)|firefight` and `ConfigManagerErrorCode|FailurePredict|ThermalZone|BatteryStatus` in Program.cs and web/index.html found nothing. DESIGN.md:359 lists no fire vehicle among the baked sprites.
    *   Priority: A whole emergency service is absent.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose to build the emergency services only in the engine rewrite (statement 42). The current app keeps its read-error police and ambulances, and this finding stays open until the rewrite lands.

*   **[High] Unexplained deviation**: The city reads a fixed list of eight namespaces, not the device's whole repository.
    *   Design: docs/intent/INTENT.md:21 (7): the city is generated from the live WMI data of the device it runs on.
    *   Code: the namespaces are hard-coded at desktop/CimCity.Desktop/Program.cs:846. `Probe` keeps only the ones that answer (Program.cs:970-988). Older record, overruled: docs/live-contract.md:9 and :15 ("default namespaces").
    *   Priority: Most of the device's namespaces never become towns, which undercuts statements 8, 14 and 17.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose to fix this only in the engine rewrite (statement 42). The current app keeps its eight namespaces, and this finding stays open until the rewrite lands.

*   **[High] Unexplained deviation**: Namespaces the user can't read are dropped from the city instead of shown fenced off. Denied classes stand as ordinary buildings.
    *   Design: docs/intent/INTENT.md:31 (17): namespaces and classes the user can't read appear as locked or fenced-off areas, not silently left out.
    *   Code: `Probe` drops a namespace that doesn't answer, denied included (Program.cs:974-986). The page marks a failed class list `skip` and leaves it out (web/index.html:3996-4001, 4009-4011). A denied class only gets "access denied" text (index.html:4087-4089). Older records, overruled: docs/live-contract.md:9 and docs/guide.md:148.
    *   Priority: A standard user can't see what admin would unlock, so statement 44's offer has nothing to point at.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose to fix this only in the engine rewrite (statement 42). The current app keeps its eight namespaces, and this finding stays open until the rewrite lands.

*   **[High] Unexplained deviation**: Districts are alphabetical slices of class-name families, not subjects.
    *   Design: docs/intent/INTENT.md:23 (9): classes are grouped into districts by subject, such as hardware, networking, processes, services, security and storage.
    *   Code: `estatesOf` groups by vendor prefix plus the first CamelCase word, then cuts groups into alphabetical pieces named from `LOTS` (web/index.html:1196-1270, especially 1217, 1222 and 1261). A namespace under 60 classes is a single district (index.html:1196, 1239-1240). Only the ConfigMgr site groups by feature area (`AREAS`, index.html:1036-1053). Older records, overruled: DESIGN.md:438, and the town-blocks spec's Non-goals (docs/superpowers/specs/2026-11-27-town-blocks-design.md).
    *   Priority: Districts are a core concept and the taxi's district stop (33) depends on them.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[High] Missing implementation**: The roads are empty. No ambient traffic runs between buildings and towns.
    *   Design: docs/intent/INTENT.md:37 (20): everything has its own vehicles and animations; the city should feel alive.
    *   Code: the only vehicles are crew trucks, delivery vans, service cars, the cab, and trains and boats that follow no data (web/index.html:4884-4890). Issue #61 (open) says "Otherwise the roads are empty".
    *   Priority: It is the core "alive" promise, and statements 21 and 22 depend on it.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[High] Missing implementation**: Traffic is a heat tint from a performance snapshot. Two of the three required sources don't exist.
    *   Design: docs/intent/INTENT.md:38 (21): traffic volume comes from resident load (CPU, IO, state changes), real inter-process traffic (network connections, pipes, RPC) and WMI query activity.
    *   Code: `/api/traffic` reads processor CPU, per-process CPU for the top 50, disk time, NIC bandwidth and memory (Program.cs:2016-2054). `applyTraffic` tints buildings (web/index.html:5304-5316). Searching `WMI-Activity|MSFT_NetTCPConnection|named pipe|RPC` found nothing.
    *   Priority: Traffic isn't shown as volume at all, and inter-process and WMI query activity are absent.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[High] Missing implementation**: Search goes straight to a directions route. A result offers neither "go direct" nor "take the tour".
    *   Design: docs/intent/INTENT.md:57 and :61 (30, 34): every search result offers "go direct", which arrives with no animation, and "take the tour" by taxi. Both are always shown.
    *   Code: the `#searchForm` handler calls `showRoute(b)` (web/index.html:3441-3452). The route animates (`animateMotion`, index.html:3398). "Call a cab" is a separate button inside Directions (index.html:3427, `cabPanel` at 5016). Open issue #55 plans a different flow ("centred first, then offer directions").
    *   Priority: It is the main navigation flow, and #55 would take it further from the intent.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[High] Unexplained deviation**: There is no game engine. The city is a single HTML file drawn on a 2D canvas inside WebView2, and C# is only the host.
    *   Design: docs/intent/INTENT.md:75 (42): written in C# / .NET on a game engine.
    *   Code: desktop/CimCity.Desktop/CimCity.Desktop.csproj references only `Microsoft.Management.Infrastructure` and `Microsoft.Web.WebView2`. Program.cs:1 says "the learn-mode page in a WebView2 window". DESIGN.md:434 and docs/map-context.md:25-31 describe the canvas renderer. Searching `godot|unity|monogame|stride` found nothing.
    *   Priority: It is the foundation that statements 45 to 47 rest on, and closing it means a rewrite.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose a rewrite on a C# game engine. Statements 42, 45 and 47 stand as written, and this finding stays open as a code change.

*   **[High] Unexplained deviation**: The export-and-browser viewer is still a main, publicly hosted product.
    *   Design: docs/intent/INTENT.md:76 (43): the export-to-browser path is to be deprecated; the target has no browser-based viewer.
    *   Code: the landing page links to the `/learn/` viewer (web/site/index.html:117-118) and walks through downloading `Export-CimCity.ps1` and importing the file (web/site/index.html:202-207). It says "Desktop app in development" (web/site/index.html:213). .github/workflows/site.yml:128-152 deploys it. The Data dialog still offers import and export (web/index.html:419-446). Searching `deprecat` found no plan.
    *   Priority: It's the first thing users see, and it contradicts the target architecture.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose to keep the viewer, export script and site until the engine-based app can do everything the viewer does, then retire all three together. Statement 43 was amended to say so. The code meets the amended statement for now, so this is no longer drift until that point.

*   **[High] Missing implementation**: There is no 3D renderer.
    *   Design: docs/intent/INTENT.md:81 (45): with a GPU, the city is drawn in 3D.
    *   Code: the only renderer is 2D canvas (DESIGN.md:434). WebGL is touched only to name the renderer for Settings (web/index.html:3709-3724). docs/map-context.md:111 sets "no WebGL as the only path".
    *   Priority: Half of the rendering requirement is absent.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose a rewrite on a C# game engine. Statements 42, 45 and 47 stand as written, and this finding stays open as a code change.

*   **[High] Missing implementation**: Nothing chooses between renderers, automatically or by the user.
    *   Design: docs/intent/INTENT.md:83 (47): the renderer is chosen automatically from the hardware, and the user can override it.
    *   Code: `graphics()` only labels the renderer Software or Hardware in Settings (web/index.html:3711-3724; DESIGN.md:462). Searching for a renderer switch found nothing. The RDP / no-GPU part of 47 does match (docs/map-context.md:31, 111).
    *   Priority: The choice can't exist until 45 does, and the override is user-facing.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner chose a rewrite on a C# game engine. Statements 42, 45 and 47 stand as written, and this finding stays open as a code change.

*   **[Medium] Missing implementation**: There are no friendly class names. Every surface shows the raw WMI name only.
    *   Design: docs/intent/INTENT.md:17 (6): a friendly name first, with the raw WMI name underneath.
    *   Code: the interior address is `esc(c.n)` (web/index.html:3643). Search suggestions are `c.n + ' (' + ns.name + ')'` (index.html:4754). Street signs use base-class names (index.html:1068-1070). Searching `friendlyName|niceName|displayName|humanize` found no class-name map.
    *   Priority: Half the audience (statement 5) relies on it, but nothing else breaks without it.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: Building size isn't purely instance count. Whole families have fixed or capped heights, and models are stretched instead of chosen by size band.
    *   Design: docs/intent/INTENT.md:26 (12): a building's size follows its class's instance count; more instances get a bigger Kenney model.
    *   Code: `floorsOf` fixes `CIM_` classes at 4 floors, gives vendor classes in a city at least 14, and caps suburbs at 3 and industrial and port at 5 (web/index.html:2073-2079). `artFor` and `stamp` stretch a sprite to the exact height (index.html:2502-2512, 2541-2550). Older records, overruled: DESIGN.md:347 and :364.
    *   Priority: The overrides break "size means residents" for whole families of classes.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: Live resizing has no size bands and no construction crew, and the crane is an empty stub.
    *   Design: docs/intent/INTENT.md:27 (13): when a class crosses a size band, a construction crew upgrades or downsizes the building.
    *   Code: `mergeResidents` sets new floors or eases them over 200 ms (web/index.html:4117-4141). `craneUp` steps floors up (index.html:5110-5118). `crane()` is empty (index.html:5024). A shrinking count snaps down. docs/map-context.md:51 claims a crane that doesn't draw.
    *   Priority: The change is visible, but not as the scene the intent describes, and one doc overstates it.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: The layout is seeded only from namespace and class names, so machines on the same Windows build get the same city.
    *   Design: docs/intent/INTENT.md:28 (14): two devices with different WMI contents produce visibly different cities; no two cities should look alike.
    *   Code: the seeds are name hashes (`hsh(t.ns.name)` at web/index.html:1322; terrain, coast and rail at 1907-1916; "same machine, same map" at 1192-1194). Older records, overruled: DESIGN.md:436 and docs/map-context.md:44.
    *   Priority: Fleets on one build, which are common, all get the same map.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: There is no save or load of a city, and live growth is thrown away on the next load.
    *   Design: docs/intent/INTENT.md:30 (16): the user can save the city and load it again, keeping what changed or grew.
    *   Code: only the theme (web/index.html:3512) and a cache of counts (`keepCount` and `lastCounts`, index.html:4164-4171) persist. Comments say a marker stands "until the city next loads" (index.html:4669) and "The lot stays empty until the city loads again" (index.html:5119). Searching `save.*city|load.*city` found nothing.
    *   Priority: It is a whole feature with nothing behind it.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: Activity changes are only watched while the Traffic overlay is on, so by default most changes go unseen.
    *   Design: docs/intent/INTENT.md:35 (18): changes on the device are detected as close to real time as possible.
    *   Code: `activityTick` runs from `trafficTick`, which is gated by `trafficOn()` (web/index.html:4563-4576). Older record, overruled: docs/live-contract.md:65. Issue #61 proposes removing the toggle.
    *   Priority: Detection depends on a UI toggle, not on what's possible.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: There are no traffic lights on roads.
    *   Design: docs/intent/INTENT.md:39 (22): traffic stops at traffic lights and moves at a watchable speed.
    *   Code: the only signals are rail furniture at level crossings (web/index.html:1814-1821; DESIGN.md:379). Searching `traffic.?light` in index.html found nothing for roads.
    *   Priority: It depends on the ambient traffic in statement 20 landing first.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: New processes and instances get walkers or a delivery van from the town gate, not a construction site and a crew from the yard.
    *   Design: docs/intent/INTENT.md:40 (23): a new process, class or instance gets a construction site, with a crew driving from the yard and back.
    *   Code: new classes match (`construct`, crew from `M.yard`, web/index.html:4804-4806 and 5028-5046). Instances get walkers (index.html:4621-4622), and bursts of 6 or more get a van from the north gate (index.html:5047-5058). Older record, overruled: the code comment at index.html:5047-5049. Its churn concern for `Win32_Process` still applies.
    *   Priority: New processes are the most frequent live change, and the intent names them.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: The search default isn't remembered.
    *   Design: docs/intent/INTENT.md:58 (31): the tour is the default the first time, then whichever option was chosen last.
    *   Code: the `store('cimcity-*')` keys cover only animations, intro, theme, weather and welcome (web/index.html). There's no key for a search mode.
    *   Priority: It depends on statement 30.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: There is one taxi rank for the whole region.
    *   Design: docs/intent/INTENT.md:59 (32): several ranks dotted around the city; a trip leaves from the rank nearest the camera.
    *   Code: `placeYard` sets a single `m.rank` (web/index.html:1505-1509). The cab always starts at `M.rank` (index.html:4959). Older record, overruled: DESIGN.md:451.
    *   Priority: In a big region the tour starts far from where the user is looking.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: The taxi follows the class's inheritance chain, not the namespace path.
    *   Design: docs/intent/INTENT.md:60 (33): the tour stops at `root`, the namespace, the district, then the class.
    *   Code: `routeStops` is `b.c.chain` (web/index.html:3370). The panel says "The route follows the class's inheritance" (index.html:3413). There's no `root` stop. Older records, overruled: README.md:18, docs/guide.md:54, DESIGN.md:451.
    *   Priority: The intent gives inheritance to the tram (37), so the taxi currently tells the wrong story.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: The underground shows association classes, not WMI providers.
    *   Design: docs/intent/INTENT.md:62 (35): the metro shows providers. Stations are provider DLLs or `WmiPrvSE.exe` hosts, and lines show which buildings each serves.
    *   Code: `buildTransit` makes subway lines from association classes (web/index.html:2036-2042). Searching `__Win32Provider|MSFT_WmiProvider` found nothing. Older records, overruled: README.md:15, docs/guide.md:51, the "Public transport" card at index.html:5083.
    *   Priority: The whole layer shows a different concept.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: The railway's lines come from geography, not from links between namespaces. A separate "train" line type means ConfigMgr link classes.
    *   Design: docs/intent/INTENT.md:63 (36): an overground railway links settlements, showing connections between namespaces.
    *   Code: `railLines` joins the centre to a suburb, the port to industry, plus a branch and a loop (web/index.html:1583-1594). Trains don't follow the data (index.html:4888). The underground's `train` type is ConfigMgr links (index.html:2065; README.md:27). Older records, overruled: issue #13, DESIGN.md:372-388.
    *   Priority: The railway is scenery rather than information.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: There's no tram network for inheritance.
    *   Design: docs/intent/INTENT.md:64 (37): tram routes run from `CIM_*` ancestors to their descendants, and the lines stay visible.
    *   Code: inheritance is shown as streets (docs/guide.md:45) and the directions route. Tram sprites appear only as decorative engines (`TRAMS`, web/index.html:1755, 1829). Searching `tram` found nothing else.
    *   Priority: It's a whole layer, though streets already hint at inheritance.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: Inside a building the user can't run a query. They can only copy a PowerShell line.
    *   Design: docs/intent/INTENT.md:70 (40): from inside, the user can run read-only queries against the class.
    *   Code: the interior lists residents (`/api/instances`, web/index.html:4107, 4348) and reads one by key (index.html:4361). It shows a `Get-CimInstance -Filter` line to copy (index.html:3632). The host's `filter` capability (Program.cs:1037) is used only for rides.
    *   Priority: It's the tool half of the 70/30, and it exists only as text to paste elsewhere.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: There's no offer to relaunch as admin.
    *   Design: docs/intent/INTENT.md:80 (44): it runs as a standard user and offers to relaunch as admin.
    *   Code: searching `runas|Verb|relaunch` in Program.cs and web/index.html found nothing. A denied building says "Run CimCity as administrator" (index.html:4089).
    *   Priority: Users are told what to do but given no way to do it.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: Large amounts of art are drawn in code beyond what issue #74 lists: a full building facade kit, the construction yard, and every building in the Zoning view and before sprites load.
    *   Design: docs/intent/INTENT.md:95 (49): everything on the map comes from Kenney; code-drawn art only when no Kenney model exists.
    *   Code: `kit()` and `FACADE` (web/index.html:2577-2632) are drawn through index.html:2959-2975. `yardFence` is at index.html:2636, and the yard's cabins, containers and trucks at 2862-2879. The page fetches sheets only over http(s) (index.html:2491).
    *   Priority: A large body of drawn art has no owner go-ahead on record, which CLAUDE.md requires.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: The resource budget isn't measured.
    *   Design: docs/intent/INTENT.md:97-104 (51): CPU targets and ceilings for collection, in view and in the background, and memory of 1 GB target and 2 GB ceiling.
    *   Code: tests/perf.py measures frame cost and renderer memory against its own targets (300 MB, 31 ms; docs/map-context.md:115-118). Nothing measures CPU percentages or the warn/fail split. docs/status.md:9 defers device testing. Issue #9 (open) reports `WmiPrvSE` growing to 1 GiB.
    *   Priority: There's no gate, and #9 shows a real risk.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: The host never tells WebView2 it is minimised, so whether drawing stops depends on the page seeing `document.hidden`.
    *   Design: docs/intent/INTENT.md:106 (52): when minimised or in the background, it stops drawing.
    *   Code: the page pauses work on `document.hidden` (web/index.html:4198, 4248, 4564, 4642, 5343). Searching `IsVisible|TrySuspendAsync|Minimized|Resize` in Program.cs found no handling.
    *   Priority: The background CPU budget depends on it, and it's unverified on Windows.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Missing implementation**: There's no usage ping, first-run notice or setting to turn it off.
    *   Design: docs/intent/INTENT.md:114-116 (57-59): an opt-out anonymous ping with exactly app version, Windows version, renderer and install ID, which fails silently.
    *   Code: searching `telemetry|install ?id|analytics|beacon|HttpClient|WebRequest` across .cs, .html, .js, .ps1 and .py found nothing. The Settings dialog has no switch (web/index.html:3705-3745). docs/privacy.md says it "uses no analytics".
    *   Priority: It's a v1 requirement, and the privacy and terms pages must change with it.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Medium] Unexplained deviation**: Version 1.0.0 is released while many statements are unmet.
    *   Design: docs/intent/INTENT.md:120 (60): v1 is done when every statement is true.
    *   Code: `<Version>1.0.0</Version>` in desktop/CimCity.Desktop/CimCity.Desktop.csproj. Tag `v1.0.0` is the latest GitHub release, built by .github/workflows/desktop.yml:8, 85.
    *   Priority: The version number claims a completeness the intent doesn't grant.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The repository is private, so nothing has been released to users. Statement 60 stands: the engine rewrite will be v1.0. The current app's `1.0.0` version in the csproj and its `v1.0.0` tag and GitHub release should be relabelled as pre-1.0 (for example `0.9.0`). That's a small code and release change, not yet done.

*   **[Low] Unexplained deviation**: Settlement type comes from the namespace name, not its size. `root\cimv2` is hard-coded as Downtown, there's no village tier, and the page's meta text says "namespaces are districts".
    *   Design: docs/intent/INTENT.md:22 (8): each namespace is a city, town or village, sized by its class count.
    *   Code: `kindOf` picks the type by name (web/index.html:510). `isDT` and `DISTRICTS` hard-code Downtown (index.html:502-509, 1316). "Villages" appears only in a comment (index.html:1313). The meta copy is at index.html:19 and :23.
    *   Priority: The main mapping holds; only the tiers and the wording differ.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Low] Intentional deviation**: Towns sit on a rectangular 2-tile lattice of blocks rather than freeform streets.
    *   Design: docs/intent/INTENT.md:24 (10): the layout looks as much like a real city and suburbs as possible, not a grid of boxes.
    *   Code: `makeParcel` builds blocks, cross streets, closes and curved corners on a lattice (web/index.html:1078-1188).
    *   Record: docs/superpowers/specs/2026-11-27-town-blocks-design.md (Non-goals: freeform streets rejected); issue #18 closed ("won't go ahead"); issue #48 fixed rows into blocks.
    *   Priority: The result is close to the intent; what's left is aesthetic.
    *   Proposed action: Accept deviation
    *   Settled: 16 December 2026. The owner accepted this deviation as recorded.

*   **[Low] Unexplained deviation**: The seed has no machine-stable key, and live-added classes are placed in arrival order but by name after a relaunch.
    *   Design: docs/intent/INTENT.md:29 (15): the same device gives the same city on every launch, worked out from its contents plus something about the machine that doesn't change.
    *   Code: name-hash seeds (web/index.html:1907, 1915-1916). `growCity` takes spare lots in arrival order (index.html:4741-4756). Older record, overruled: DESIGN.md:436.
    *   Priority: Determinism holds; only the seed's input differs.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Low] Unexplained deviation**: Association classes have no building to enter.
    *   Design: docs/intent/INTENT.md:68 (38): the user can enter the building of any class.
    *   Code: `makeTown` filters `!c.as` (web/index.html:1290). An association "has no building of its own" (index.html:3475). Older record, overruled: DESIGN.md:299. That record tied associations to the underground, which INTENT.md gives to providers.
    *   Priority: Their instances are still reachable from the line panel.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Low] Intentional deviation**: Roads, river, sea and shore, bridges, lamps, hills, squares, the crane, masts and flags, and far-zoom stand-ins are drawn in code.
    *   Design: docs/intent/INTENT.md:95 (49): code-drawn art only when no Kenney model exists.
    *   Code: for example, `crown` draws masts and flags (web/index.html:2566-2573); lamps (DESIGN.md:369).
    *   Record: issue #74 (open): "the owner has agreed they stay for now". Also #58, #64, #75.
    *   Priority: A tracked backlog with the owner's agreement.
    *   Proposed action: Accept deviation
    *   Settled: 16 December 2026. The owner accepted this deviation as recorded.

*   **[Low] Intentional deviation**: WMI events poll at `WITHIN 2`, `5` and `10` seconds over a budget of six classes and two namespaces, so changes outside view or budget aren't seen.
    *   Design: docs/intent/INTENT.md:35 (18): detection as close to real time as possible.
    *   Code: desktop/CimCity.Desktop/Program.cs:1498, 1613, 1736-1746, 1863.
    *   Record: issue #10 (quota and CPU limits); the comment at Program.cs:1741 ("two polls of one class are what failed with Quota violation").
    *   Priority: "As possible" allows for WMI's real quotas.
    *   Proposed action: Accept deviation
    *   Settled: 16 December 2026. The owner accepted this deviation as recorded.

*   **[Low] Missing implementation**: Traffic is still a polled performance snapshot rather than driven by events.
    *   Design: docs/intent/INTENT.md:107 (53): use WMI event subscriptions where possible.
    *   Code: traffic polls every 2 s (web/index.html:4561). The poll rates are within the limits in statement 53. Issue #10 (open) tracks the move to events.
    *   Priority: Within budget; tracked.
    *   Proposed action: Code change
    *   Settled: 16 December 2026. The owner sent this to the engine rewrite (statement 42). It stays open until the rewrite lands.

*   **[Low] Intentional deviation**: The app writes to `%LOCALAPPDATA%\CimCity` and needs the WebView2 Runtime installed.
    *   Design: docs/intent/INTENT.md:108 (54): no installer, service, driver or registry changes; runs portably from a folder.
    *   Code: the WebView2 profile goes to `%LOCALAPPDATA%\CimCity\WebView2` (Program.cs:690). `invoke.log` is written at Program.cs:888. The runtime check is at Program.cs:773-778.
    *   Record: the comment at Program.cs:689; issue #6.
    *   Priority: Servers without the runtime need an install first, which matters for the RDP case.
    *   Proposed action: Accept deviation
    *   Settled: 16 December 2026. Statement 54 was amended to allow a per-user data folder, `%LOCALAPPDATA%\CimCity`, as the only place the app writes. The WebView2 Runtime dependency goes away with the engine rewrite (statement 42).

*   **[Low] Intentional deviation**: Connecting to remote machines (City Gate, WinRM then DCOM) is built.
    *   Design: docs/intent/INTENT.md:110 (56): remote connections are out of scope for now, planned for later.
    *   Code: `Connect` (Program.cs:937-967, dialogs at 722-756), with UI at web/index.html:3798-3820.
    *   Record: issue #4 (closed, done); commit 9db595d.
    *   Priority: It's extra scope, read-only, and doesn't rule out the later plan.
    *   Proposed action: Accept deviation
    *   Settled: 16 December 2026. The owner accepted this deviation as recorded. The rewrite doesn't need to carry it over.

*   **[Low] Unexplained deviation**: Features no intent statement covers: the ConfigMgr city tab, weather (CPU as sky, memory as a water tower), day and night following the clock, a fourth service (garbage collection for deleted classes), the Traffic advisor overlay and built-in sample cities.
    *   Design: docs/intent/INTENT.md has no statement for any of these. Statement 24 (line 41) names exactly three emergency services.
    *   Code: ConfigMgr tab and sample (web/index.html:348, 819-960, 1023-1060; Program.cs:845, 1001). Weather (index.html:99-106, 329). Day and night (index.html:320, 3509-3524). Garbage collection (index.html:5084, 5121). Traffic advisor (index.html:3332, 3533, 4556-4567). Samples (index.html:512-960).
    *   Priority: Uncovered logic can't be checked, but none of it contradicts the intent except perhaps the sample city in the desktop app.
    *   Proposed action: Design correction
    *   Settled: 16 December 2026. INTENT.md gained statements 61 to 66: weather, day and night, garbage collection and the labelled sample city are in version 1; the Traffic advisor's heat tint is replaced by real traffic; the ConfigMgr city moves to version 1.5.
