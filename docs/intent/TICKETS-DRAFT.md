# Issues drafted from STATUS.md

These were drafted from every gap in `docs/intent/STATUS.md` and created on 16 December 2026 as #78 to #97. The issue number is after each title. GitHub is now the record, so edit the issues there, not here.

- **Labels:** only labels the repository already has (`Feature`, `Improvement`, `bug`, `P1` to `P4`). A `rewrite` label would make the board far easier to read, but it doesn't exist yet. Say if you want it created.
- **Statement numbers:** they refer to `docs/intent/INTENT.md`.
- **"Done when":** each one is the check against the intent.

Two tickets are for today's app (1 and 2). The rest are for the engine rewrite. They're ordered roughly by what depends on what.

---

## 1. chore: relabel the current app as 0.9.0 (#78)

**Labels:** Improvement, P2

**Why:** Statement 60 says v1 is done when statements 1 to 65 are true, and the engine rewrite will be v1. Today's app says `1.0.0` in `desktop/CimCity.Desktop/CimCity.Desktop.csproj` and has a `v1.0.0` tag and GitHub release.

**What:**
- Set `<Version>` to `0.9.0`.
- Mark the `v1.0.0` release as a pre-release, or replace it with `v0.9.0`.

**Done when:** no tag, release or csproj in the repository says 1.0 for today's app.

---

## 2. Engine smoke test on the test devices (#79)

**Labels:** Feature, P1

**Why:** `docs/intent/engine-choice.md` recommends Godot 4 with C#, but its RDP, WARP and CPU claims haven't been run on Windows. Every rewrite ticket below waits on this.

**What:** build the throwaway test app the doc specifies and run its tests A to E. One of the runs is an RDP session to a server with no GPU.

**Done when:** the doc records the results and names the engine, Godot or MonoGame.

---

## 3. Rewrite: app skeleton, portable and unelevated (#80)

**Labels:** Feature, P1

**Statements:** 41, 42, 54, 55

**What:**
- A C# / .NET app on the chosen engine that reads WMI through `Microsoft.Management.Infrastructure` in-process.
- It ships as a folder, runs from a read-only location, and writes only to `%LOCALAPPDATA%\CimCity`.

**Done when:**
- it starts as a standard user from a read-only folder on a clean Windows 11 machine and on a Server VM with nothing installed first;
- it lists `root\cimv2` classes;
- it writes nothing outside `%LOCALAPPDATA%\CimCity`.

---

## 4. Rewrite: choose 3D or 2D from the graphics adapter (#81)

**Labels:** Feature, P1

**Statements:** 45, 46, 47

**What:**
- A hardware adapter draws 3D. A software adapter (Basic Render Driver) or none draws 2D top-down with the same layout and features.
- If 3D starts on a software adapter, the app switches to 2D.
- The user can override the choice in Settings.

**Done when:**
- a GPU machine draws 3D;
- an RDP session to a GPU-less server draws 2D;
- an RD Session Host session on a server with a GPU also draws 2D;
- the override works in each case.

---

## 5. Rewrite: read every namespace, fence what can't be read (#82)

**Labels:** Feature, P1

**Statements:** 7, 17

**Replaces:** the eight-namespace list at `Program.cs:846`

**What:**
- Walk every namespace under `root`.
- A namespace or class the user can't read appears fenced off, not dropped.
- A class that fails to read for any other reason is cordoned off as roadworks with Kenney cones and a sign giving the reason, with the full reason on hover.

**Done when:**
- every namespace that `Get-CimInstance -Namespace root -ClassName __NAMESPACE`, followed recursively, finds is a town or a fenced area;
- no read error sends police or an ambulance.

---

## 6. Rewrite: city layout (#83)

**Labels:** Feature, P1

**Statements:** 8, 9, 10, 11, 14, 15

**What:**
- Each namespace is a city, town or village by class count.
- Districts are grouped by subject: hardware, networking, processes, services, security, storage and so on.
- The layout looks like a real city and suburbs, and every building is reachable by road.
- The layout is seeded from the device's contents plus a machine-stable key, so the same device always gives the same city and same-build machines differ.

**Done when:**
- the settlement type follows class count, not name;
- `root\cimv2`'s `Win32_*` classes fall into subject districts;
- two launches on one device give identical cities;
- two machines on the same Windows build give visibly different ones.

**Needs:** the decision on what machine key to use without identifying the device (STATUS.md, decision 5).

---

## 7. Rewrite: buildings, size and names (#84)

**Labels:** Feature, P2

**Statements:** 6, 12, 13, 38

**What:**
- Every class, association classes included, has a building to enter.
- A building's size comes only from its instance count, in size bands, each band a different Kenney model.
- When the count crosses a band, a crew upgrades or downsizes the building.
- Signs, interiors, search results and taxi stops show a friendly name with the raw WMI name underneath.

**Done when:**
- no family of classes has a fixed or capped size;
- a class whose count crosses a band gets a crew visit;
- every surface that names a class shows both names.

**Needs:** where the size bands fall (STATUS.md, decision 5).

---

## 8. Rewrite: building interiors and read-only queries (#85)

**Labels:** Feature, P2

**Statements:** 39, 40

**What:** inside a building, list its instances as residents and let the user run a read-only query (a filter on properties) against the class, with results shown in place.

**Done when:** a user can filter `Win32_Process` by name inside its building without leaving the app.

---

## 9. Rewrite: search, go direct, and the taxi tour (#86)

**Labels:** Feature, P2

**Statements:** 29, 30, 31, 32, 33, 34

**Supersedes:** #55

**What:**
- Every search result offers "go direct" and "take the tour". The tour is the default the first time, then the default is the last choice.
- There are several taxi ranks, and a trip leaves from the one nearest the camera.
- The taxi stops at `root`, the namespace, the district, then the class, with the camera following.

**Done when:**
- "go direct" arrives at the building with no animation;
- the tour stops at those four points;
- the remembered default survives a restart.

---

## 10. Rewrite: transit layers (#87)

**Labels:** Feature, P2

**Statements:** 35, 36, 37

**What:**
- An underground metro of WMI providers: stations are provider DLLs or `WmiPrvSE.exe` hosts, and lines go to the buildings each serves.
- An overground railway between namespaces that are connected.
- Tram lines from `CIM_*` ancestors to their descendants, visible even with no tram running.

**Done when:** each layer is built from the device's data. None of the three is laid out by geography alone.

**Needs:** a definition of what makes two namespaces "connected" for the railway.

---

## 11. Rewrite: real traffic (#88)

**Labels:** Feature, P2

**Statements:** 18, 20, 21, 22, 53, 65

**Supersedes:** #61, #10

**What:**
- Ambient traffic on the roads, with volume from three sources: residents' load (CPU, IO, state changes), real inter-process traffic (network connections, pipes, RPC) and WMI query activity.
- Traffic lights, and a watchable speed.
- Driven by WMI events where possible, never polling faster than once a second.
- Activity is watched all the time, not only while an overlay is on.
- No heat tint.

**Done when:**
- a busy process visibly fills its roads;
- the cars stop at lights;
- there's no traffic toggle and no tint.

---

## 12. Rewrite: construction for everything new (#89)

**Labels:** Feature, P3

**Statements:** 19, 23

**What:**
- New processes, classes and instances each get a construction scene, with a crew from the yard and back.
- Paced to be watchable, and batched for busy classes such as `Win32_Process` so the yard isn't swamped.

**Done when:** starting a process produces a visible construction scene (batched, if needed) within a few seconds.

---

## 13. Rewrite: emergency services and garbage (#90)

**Labels:** Feature, P2

**Statements:** 24, 25, 26, 27, 28, 63

**Supersedes:** #7

**What:**
- Police for hung processes and services stuck starting or stopping.
- An ambulance and a hospital for an automatic service that isn't running, Service Control Manager stop or start failures, Application Error or WER crashes, and crash loops.
- Fire crews for PnP problem codes, bad SMART health, and heat or battery problems.
- Garbage trucks for deleted classes.
- None of them changes the device.

**Done when:** each trigger listed in statements 25 to 27 produces its service on a test device, and no read error produces one.

---

## 14. Rewrite: save and load a city (#91)

**Labels:** Feature, P3

**Statements:** 16

**What:** save the city, including what grew or changed while watching, to `%LOCALAPPDATA%\CimCity`, and load it again.

**Done when:** a city saved after live growth reloads with the same layout.

---

## 15. Rewrite: resource budget and background pause (#92)

**Labels:** Feature, P2

**Statements:** 51, 52

**What:**
- Measure WMI collection CPU, whole-app CPU in view and minimised, and memory against statement 51's targets and ceilings, in CI where possible and on the test devices otherwise.
- Stop drawing when minimised or in the background.

**Done when:** a test fails above any ceiling, and the minimised figure is under 2% CPU.

**Related:** #8, #9

---

## 16. Rewrite: relaunch as admin (#93)

**Labels:** Feature, P3

**Statements:** 44

**What:** fenced-off areas and the Settings dialog offer "relaunch as admin". It restarts elevated and reopens the same place.

**Done when:** a standard user can unlock a fenced namespace in two clicks and a UAC prompt.

---

## 17. Rewrite: usage ping (#94)

**Labels:** Feature, P3

**Statements:** 57, 58, 59

**What:**
- An opt-out ping with a first-run notice and a Settings switch.
- It carries only the app version, the Windows version, the renderer and a random install ID.
- It fails silently, with no retry loop.

**Done when:** a packet capture shows exactly those four fields, and nothing is sent when it's off or offline.

**Needs:** STATUS.md decision 4: where it's sent, who runs the endpoint, and an updated `docs/privacy.md`.

---

## 18. Rewrite: carry over what's kept (#95)

**Labels:** Feature, P3

**Statements:** 48, 61, 62, 64

**What:**
- Port the Services desk with every safeguard in statement 48.
- Weather (CPU as sky, memory as water tower).
- Day and night following the clock by default.
- The labelled sample city.

**Done when:**
- each statement checks out in the new app;
- the Services desk's self-test cases (`Program.cs:237-309`) pass against the new host.

**Needs:** when the sample city appears (STATUS.md, decision 5).

---

## 19. Rewrite: everything from Kenney (#96)

**Labels:** Improvement, P3

**Statements:** 49

**Supersedes:** #74 and #75 for the rewrite

**What:** every building, road, vehicle, prop and piece of water comes from Kenney's kits. Anything a kit lacks is raised with the owner before it's drawn in code.

**Done when:** a review of the rewrite's art finds nothing drawn in code without a recorded go-ahead.

---

## 20. Retire the browser viewer, export script and site (#97)

**Labels:** Improvement, P4

**Statements:** 43

**Blocked by:** the rewrite reaching parity with the browser viewer

**What:**
- Retire `/learn/`, `web/Export-CimCity.ps1` and the import path together.
- Turn cimcity.app into a download page.

**Done when:** no page or script offers export-and-view in a browser.

---

## Not drafted

- **Statement 4, going public:** this is a decision, not a ticket (STATUS.md, decision 4).
- **Statement 56, remote connections:** accepted, and out of scope for the rewrite.
- **Statement 66, the ConfigMgr city:** this is v1.5, so draft it when v1 is close.
- **Open issues the rewrite makes moot** (#58, #62, #64, #50, #51, #53, #56): that's STATUS.md decision 3, and better done on each issue than here.
