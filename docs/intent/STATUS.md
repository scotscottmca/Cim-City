# CIM City: where the code stands against the intent

Written 16 December 2026 from `docs/intent/INTENT.md` (66 statements, as amended that day), `2026-12-16_DRIFT_REPORT.md` and the code at 51917d1. No code has changed since. Paths are from the repository root. `index.html` means `web/index.html`, and `Program.cs` means `desktop/CimCity.Desktop/Program.cs`.

**Done** means the code does what the statement says. **Partial** means some of it is there. **Missing** means nothing in the code does it. **Contradicted** means the code does something the statement rules out, or something different in its place.

Most of what is missing or contradicted goes to the engine rewrite (statement 42); the drift report's "Settled" lines say which.

## Summary

| Status | Count | Statements |
|---|---|---|
| Done | 18 | 1, 2, 3, 5, 11, 19, 28, 29, 39, 41, 43, 46, 48, 50, 55, 61, 63, 64 |
| Partial | 21 | 4, 7, 8, 10, 12, 13, 14, 15, 18, 20, 21, 23, 38, 40, 44, 47, 49, 52, 53, 54, 66 |
| Missing | 12 | 6, 16, 22, 27, 30, 31, 34, 37, 45, 51, 57, 58 |
| Contradicted | 15 | 9, 17, 24, 25, 26, 32, 33, 35, 36, 42, 56, 59, 60, 62, 65 |

Statement 59 (the ping fails silently) is counted as contradicted only because the ping it describes doesn't exist yet. Strictly, it has nothing to check. See statement 57.

## Statement by statement

### Goal and audience

| # | Statement | Status | Evidence |
|---|---|---|---|
| 1 | A live, explorable model of the device's WMI, played like a city builder | Done | `Program.cs:838` (`LiveHost`) reads CIM; `index.html:1020` onwards builds the city |
| 2 | Replaces WMI Explorer, and is enjoyable | Done | `README.md:3` |
| 3 | 70% explorer, 30% tool | Done | The tool side is thin (see 40), but exploring clearly leads |
| 4 | Free and open source | Partial | `LICENSE` is MIT, but the GitHub repository is private |
| 5 | Serves WMI experts and newcomers equally | Done | `README.md:3`, intro and zoning text. Newcomers still miss friendly names (6) |
| 6 | Friendly name first, raw name underneath | Missing | Raw names only: `index.html:3643`, `4754`, `1068-1070` |

### The city

| # | Statement | Status | Evidence |
|---|---|---|---|
| 7 | Generated from the device's live WMI; no sample presented as the device | Partial | Live, but only eight fixed namespaces: `Program.cs:846`. The sample is labelled: `index.html:344`, `4063` |
| 8 | Each namespace a city, town or village, sized by class count | Partial | Towns sized by count (`index.html:1306`), but the type comes from the name (`510`) and Downtown is hard-coded (`1316`) |
| 9 | Districts by subject | Contradicted | Alphabetical slices of name families: `index.html:1196-1270` |
| 10 | Looks like a real city, not a grid of boxes | Partial | Blocks, closes and bends on a lattice: `index.html:1078-1188`. Accepted in the drift report |
| 11 | Every building reachable by road | Done | `index.html:1205`, `1440`, `2088`, `4746-4747` |
| 12 | Building size follows instance count | Partial | `floorsOf` with family overrides: `index.html:2073-2079`; sprites stretched: `2541-2550` |
| 13 | Size changes live, with a crew when it crosses a band | Partial | Floors change live (`index.html:4117-4141`, `5110-5118`); no bands, no crew, `crane()` is empty (`5024`) |
| 14 | Different devices give visibly different cities | Partial | Seeds are name hashes only (`index.html:1322`, `1907-1916`), so same-build machines share a layout |
| 15 | Same device gives the same city on every launch | Partial | Deterministic (`index.html:1192-1194`), but no machine key, and live growth is laid out differently after a relaunch (`4741-4756`) |
| 16 | Save and load a city | Missing | Only theme and counts persist: `index.html:3512`, `4164-4171` |
| 17 | Unreadable areas fenced off; failed reads as roadworks; emergency services not used for read errors | Contradicted | Denied namespaces dropped (`Program.cs:974-986`, `index.html:3996-4011`); read errors go to police and ambulances (`index.html:5072`) |

### Making it feel alive

| # | Statement | Status | Evidence |
|---|---|---|---|
| 18 | Changes detected as close to real time as possible | Partial | WMI events at `WITHIN 2/5/10` (`Program.cs:1498`, `1736-1746`), but activity only while Traffic is on (`index.html:4563-4576`) |
| 19 | Animations paced to be watchable | Done | `index.html:4808`, `5028-5046` |
| 20 | Everything has vehicles; the city feels alive | Partial | Crews, vans, service cars, cab, trains and boats; roads otherwise empty (`index.html:4884-4890`, issue #61) |
| 21 | Traffic volume from load, inter-process traffic and WMI queries | Partial | CPU, disk, network and memory snapshot only (`Program.cs:2016-2054`), shown as a tint (`index.html:5304-5316`) |
| 22 | Traffic lights, watchable speed | Missing | Signals only at rail crossings: `index.html:1814-1821` |
| 23 | Construction site and yard crew for new processes, classes and instances | Partial | Classes yes (`index.html:4804-4806`, `5028-5046`); instances get walkers or a van (`4621-4622`, `5047-5058`) |
| 24 | Three services: stuck, sick software, hardware | Contradicted | Police = access denied, ambulance = failed read, plus garbage: `index.html:5059-5085` |
| 25 | Police for hung processes and stuck services | Contradicted | Police only on `denied`: `index.html:5072` |
| 26 | Ambulance and hospital for sick software | Contradicted | Ambulance on any other failed read; no hospital: `index.html:5064-5072` |
| 27 | Fire crews for hardware trouble | Missing | No fire service anywhere in `index.html` or `Program.cs` |
| 28 | Services never change the device | Done | `dispatch` only animates: `index.html:5064-5070` |

### Finding your way around

| # | Statement | Status | Evidence |
|---|---|---|---|
| 29 | Search for a class | Done | `index.html:3433-3452` |
| 30 | Every result offers "go direct" and "take the tour" | Missing | Search goes straight to a route: `index.html:3441-3452` |
| 31 | Tour first, then the last choice remembered | Missing | No stored search mode in the `store('cimcity-*')` keys |
| 32 | Several taxi ranks, the nearest to the camera | Contradicted | One rank for the region: `index.html:1505-1509`, `4959` |
| 33 | Taxi stops along the namespace path | Contradicted | Stops follow the inheritance chain: `index.html:3370`, `3413` |
| 34 | "Go direct" skips the taxi and animation | Missing | No such option: `index.html:3398`, `3441-3452` |
| 35 | Underground metro shows WMI providers | Contradicted | Shows association classes: `index.html:2036-2042` |
| 36 | Overground rail links namespaces | Contradicted | Lines chosen by geography: `index.html:1583-1594` |
| 37 | Tram network shows inheritance | Missing | Trams only as decorative engines: `index.html:1755`, `1829` |

### Inside a building

| # | Statement | Status | Evidence |
|---|---|---|---|
| 38 | Enter the building of any class | Partial | Association classes have no building: `index.html:1290`, `3475` |
| 39 | Instances shown as residents | Done | `index.html:3565-3611` |
| 40 | Run read-only queries from inside | Partial | Residents list and one-by-key reads (`index.html:4107`, `4348`, `4361`); a query is only offered as PowerShell to copy (`3632`) |

### How it's built

| # | Statement | Status | Evidence |
|---|---|---|---|
| 41 | One native Windows app; reading and drawing in the same app | Done | `Program.cs:673` (`MainForm`) hosts the page; drawing runs in WebView2's own processes |
| 42 | C# / .NET on a game engine | Contradicted | WinForms + WebView2 + a 2D canvas page: `desktop/CimCity.Desktop/CimCity.Desktop.csproj`, `Program.cs:1`. The rewrite is decided; `docs/intent/engine-choice.md` recommends Godot |
| 43 | Browser viewer and export kept until the rewrite can replace them | Done | As amended. `web/site/index.html:117-118`, `202-207`; `.github/workflows/site.yml:128-152` |

### Rights and rendering

| # | Statement | Status | Evidence |
|---|---|---|---|
| 44 | Standard user, with an offer to relaunch as admin | Partial | Runs unelevated (`Program.cs:52`); no relaunch, only a hint (`index.html:4089`) |
| 45 | 3D on a hardware graphics adapter | Missing | No 3D renderer: `DESIGN.md:434` |
| 46 | 2D top-down on a software adapter, same features | Done | The 2D canvas is today's only renderer and is tuned for no-GPU VMs: `docs/map-context.md:31`, `111` |
| 47 | Renderer chosen from the adapter, user override, works over RDP | Partial | Works over RDP; nothing to choose between. `graphics()` only labels it: `index.html:3711-3724` |

### What it must never do

| # | Statement | Status | Evidence |
|---|---|---|---|
| 48 | Changes the device only through the guarded Services desk | Done | As amended. `Program.cs:714-719`, `1049`, `1057`, `1277-1370`, `1391` |
| 49 | Everything on the map from Kenney | Partial | Code-drawn items in issue #74 (accepted), plus a facade kit, the yard and the Zoning view not in #74: `index.html:2577-2636`, `2862-2879`, `2959-2975` |
| 50 | No WMI data leaves the device | Done | Navigation locked to the app's origin: `Program.cs:790-805`. No outbound calls of its own |
| 51 | CPU and memory targets and ceilings | Missing | Not measured. `tests/perf.py` checks frame cost and renderer memory only |
| 52 | Stops drawing when minimised | Partial | The page pauses on `document.hidden` (`index.html:4198`, `4564`); the host never tells WebView2 it's hidden |
| 53 | Events where possible; poll no faster than 1 s | Partial | Within limits (`index.html:4561`, `Program.cs:1746`), but traffic is a polled snapshot (issue #10) |
| 54 | No installer; writes only to `%LOCALAPPDATA%\CimCity` | Partial | Writes there only (`Program.cs:690`, `888`), but needs the WebView2 Runtime installed (`Program.cs:773-778`) |
| 55 | Doesn't require admin | Done | No manifest asks for elevation |
| 56 | Remote connections out of scope for now | Contradicted | City Gate is built: `Program.cs:937-967`, `index.html:3798-3820`. Accepted in the drift report |

### Usage statistics

| # | Statement | Status | Evidence |
|---|---|---|---|
| 57 | Opt-out usage ping with a first-run notice | Missing | No ping, notice or setting. `docs/privacy.md` says no analytics |
| 58 | Ping contains only version, Windows, renderer and install ID | Missing | No ping |
| 59 | Ping fails silently | Contradicted | Counted here only because there is no ping to check. See 57 |

### What "done" means

| # | Statement | Status | Evidence |
|---|---|---|---|
| 60 | v1 is done when statements 1 to 65 are true | Contradicted | The csproj says `1.0.0` and there's a `v1.0.0` tag and release; the relabel to pre-1.0 is still to do |

### Also in version 1

| # | Statement | Status | Evidence |
|---|---|---|---|
| 61 | CPU as the sky, memory as a water tower | Done | `index.html:99-106`, `329`; issue #19 |
| 62 | Day and night follow the clock by default | Contradicted | Night is the default; following the clock is a Settings option: `index.html:3526`, `3743` |
| 63 | Deleted classes boarded up and taken away by a garbage truck | Done | `index.html:5084`, `5121` |
| 64 | Sample city as a labelled demo | Done | `index.html:344`, `3862`, `4063` |
| 65 | Busy buildings shown by real traffic, not a heat tint | Contradicted | The heat tint is the traffic display: `index.html:5304-5316` |

### After version 1

| # | Statement | Status | Evidence |
|---|---|---|---|
| 66 | ConfigMgr city in version 1.5 | Partial | Already in today's app as its own tab (`index.html:348`, `819-960`, `1023-1060`; `Program.cs:845`, `1001`). The rewrite plans it for v1.5 |

## Significant code that serves no statement

- **Accessibility drill-down panel and screen-reader announcements:** `index.html:3930-3940`; `DESIGN.md:299`; checked by `tests/a11y.py`. Nothing in the intent asks for accessibility.
- **Settings "Graphics" diagnostics** with a Copy button: `index.html:3709-3745`. It labels the renderer but chooses nothing (see 47).
- **The host self-test:** `Program.cs:56` to about `670`, roughly a quarter of the host. It's test code, not a feature.
- **Public transport as a city service:** the services panel lists transit lines as a service (`index.html:5083`). Statement 24 names three emergency services and 63 adds garbage, so public transport has no statement.
- **ConfigMgr Site Traffic overlay and the client's `root\ccm` towns:** `README.md:27`, `Program.cs:845`. Covered only by 66, which plans it for after v1.
- **Code served only by a statement that's being retired or that rules it out:** the export script and import path (`web/Export-CimCity.ps1`, `web/CimShared.ps1`, `index.html:963-1017`) and the landing site (`web/site/`) are kept only until the rewrite (43). City Gate (56) and the Traffic advisor tint (65) are kept only because the drift report accepted them or the rewrite replaces them.

## The five decisions you need to make

1. **The engine.** Run the smoke test in `docs/intent/engine-choice.md` on the test devices, including an RDP session to a server with no GPU, then confirm Godot or switch to MonoGame. Every rewrite item waits on this.
2. **What the first rewrite milestone is.** Version 1 is 65 statements. Pick the first playable slice. A sensible one: every namespace read (7, 17), districts by subject (9), the 2D and 3D renderers with the adapter switch (45-47), buildings with residents and queries (38-40), and search with go direct (29-34). Everything else layers on top.
3. **What happens to the 24 open issues.** Most map and navigation issues (#8, #55, #58, #61, #62, #64, #74, #75) describe today's renderer. Decide which carry into the rewrite and which close, now that today's app gets fixes only.
4. **Going public, and where the usage ping goes.** Statement 4 says open source, but the repository is private. Statements 57-58 need an endpoint, someone to run it, and a new privacy page before any code is written. Decide both together, since the ping only makes sense once people outside can get the app.
5. **The small gaps the intent leaves open.** These should be settled before the rewrite designs them:
   - when the sample city appears (64)
   - where the size bands fall (13)
   - what machine-stable key seeds the layout without identifying the device (15)
   - whether day and night should really follow the clock by default, since today's default is night (62)
