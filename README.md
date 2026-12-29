# CimCity

A city-builder view of Windows CIM/WMI. Explore the Common Information Model as a city instead of a phone book: namespaces are towns, classes are buildings, instances are the people inside. For Windows and Configuration Manager admins, and anyone learning WMI.

Try it in your browser at **[cimcity.app](https://cimcity.app)**, or run the [desktop app](#desktop-app) to see your own machine live.

![CimCity at night: towns of class buildings with live traffic](web/site/img/hero-night.webp)

| City | CIM |
|------|-----|
| District / neighborhood | Namespace (`root\cimv2` is Downtown) |
| Street / block | Base class (`CIM_LogicalDevice Ave.`) |
| Building | Class (height = number of instances) |
| Rooms / residents | Instances |
| Underground | Association classes, drawn as subway lines |
| Zoning | `CIM_*` standard, `Win32_*`, `MSFT_*`, vendor |
| Traffic | Performance snapshot (CPU, processes, disks, network, memory) |
| Directions | Search a class; the route visits every base class it inherits from |

Learn mode has two tabs:

- **Windows CIM**: root\cimv2 and friends.
- **ConfigMgr**: the SMS Provider (`root\SMS\site_<code>`). The site namespace is one district split into
  neighborhoods by feature area (App Quarter, Device Heights, Inventory Archive, Collection Square, Update Docks,
  Task Sequence Rail Yard, Deployment Exchange, Package Wharf, Compliance Court, Defender Watch, Status Tower,
  Cloud Gate and more; Site Hall keeps site administration). **Highways** are properties that hold
  another object's ID (`TargetCollectionID` → `SMS_Collection`); **trains** are link classes holding two IDs
  (`SMS_CollectionMember` between collections and resources). Both are inferred from key names, so imports work too.

## Layout

```
web/        The cimcity.app site
  site/                landing page (/) and its images; `node web/site/make_shots.mjs` re-renders them and brand/og-image.png
  index.html           learn-mode app (/learn/), one HTML file; PS_SCRIPT placeholder is filled by build.py
  CimShared.ps1        CIM reads, skip list and error mapping shared by the exporter and the desktop app (build.py inlines it; it checks the skip lists match Program.cs)
  Export-CimCity.ps1   exports a machine's CIM schema to JSON for import
  build.py             builds dist/: page with exporter inlined, the exporter standalone
app/        The rewrite on Godot 4 with C#, its tests and the check of the exported app (app/README.md)
desktop/    CimCity.Desktop: .NET 10 WinForms + WebView2 window, live data in-process through the MI .NET API
tests/      smoke.py: Playwright run-through of the built page; live.py: live mode against a stubbed API; zoom.py: zoom input;
            a11y.py: axe audit; perf.py: frame cost from a Chromium trace; story.py: live changes on the sample city;
            desktop.mjs: the real desktop app over CDP
tools/      art/bake.mjs: bakes the map's sprite sheets (web/brand/art) from Kenney's CC0 kits
            art/bake-app.mjs: takes the rewrite's free models (app/CimCity/art) from the same kits and writes docs/kenney-models.md
docs/       guide, live-contract.md (the live API), test plan, map brief, privacy and terms (built into the site)
```

## Learn mode

```bash
python3 web/build.py            # writes web/dist/ (page at web/dist/learn/index.html)
python3 tests/smoke.py          # needs: pip install playwright && playwright install chromium
python3 tests/live.py           # live mode against a stubbed API
python3 tests/story.py          # live changes on the sample city
python3 tests/zoom.py           # buttons, Ctrl+wheel, pinch and keys zoom the map
python3 tests/a11y.py           # axe audit; needs axe-core at /tmp/axe (docs/test-plan.md)
python3 tests/perf.py           # frame cost; --strict checks the targets
```

Serve `web/dist/` (e.g. `python3 -m http.server -d web/dist`) and open `/` for the landing page or `/learn/` for the city. The city starts with a sample; **Data** imports an export. `/learn/?route=Win32_Process` opens directions to a class.

### Controls

| | Desktop | Phone / tablet |
|---|---|---|
| Pan | drag | one-finger drag |
| Zoom | scroll wheel, double-click | pinch, double-tap |
| Zoom control | bottom right: + / − / whole city | same, stacked above the panel |
| Select | click a building: it opens in the panel and is centered | tap a building |

## Live mode

Live mode is the [desktop app](#desktop-app): your own machine, right now, with real counts on the landmark buildings and live residents in every building you enter. There is no script and no browser tab for it. In a browser, use [the exporter](#export-a-real-machine) and open the file from **Data**.

## Desktop app

The same page in a Windows window, live from the start: no script, no browser, no token. Needs Windows 11 (or 10) with the [WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (preinstalled on Windows 11; the app links to the installer if it's missing). Nothing else to install: the exe is self-contained. x64 or ARM64, one zip each: `CimCity-win-x64.zip` for most PCs, `CimCity-win-arm64.zip` for ARM PCs (Snapdragon, Surface Pro X). Settings > System > About > System type says which you have. Works offline.

The desktop app isn't released yet, so there is no download. Build it yourself, and keep the `web` folder next to `CimCity.Desktop.exe`:

```powershell
python web/build.py                       # the app ships web/dist/ as web\ next to the exe
dotnet publish desktop/CimCity.Desktop -c Release -r win-x64 -o out   # or win-arm64
.\out\CimCity.Desktop.exe                  # .\out\selftest.cmd reads this machine headless: one line per check, exit 0/1
```

`dotnet build` also works on macOS and Linux; the app only runs on Windows. The page is served from `https://cimcity.example/` (a WebView2 virtual host mapped to the `web` folder) and its live calls go over `chrome.webview.postMessage` to an in-process handler that answers the [live contract](docs/live-contract.md) with the shapes, skip list and error codes it describes. Read-only; this machine, or another one opened at the City Gate over WinRM or DCOM.

**Releases and signing.** `.github/workflows/desktop.yml` builds both zips on every PR, each on a runner of its own architecture (`windows-latest`, `windows-11-arm`) that runs the self-test on it. Pushing a `v*` tag also attaches both to a GitHub Release. The version is written once, in `<Version>` in `desktop/CimCity.Desktop/CimCity.Desktop.csproj`; a tag build takes the tag instead (`v1.1.0` gives 1.1.0). The app reports it as `hostVersion`, with the short commit after a `+` when GitHub Actions builds them (`1.0.0+abc1234`). A tag build Authenticode-signs the exe with `signtool` when these repository secrets exist; every other build is unsigned:

| Secret | Value |
|---|---|
| `WINDOWS_CERT_PFX` | Code-signing certificate (.pfx), base64: `[Convert]::ToBase64String([IO.File]::ReadAllBytes('cert.pfx'))` |
| `WINDOWS_CERT_PASSWORD` | The .pfx password |

Zip, not MSIX, for now: MSIX needs a signed package before it installs anywhere (no unsigned path for PR builds) and adds a manifest and packaging project. Revisit once a certificate exists.

## Export a real machine

On Windows 10/11 (Windows PowerShell 5.1 or PowerShell 7), as administrator for every namespace:

```powershell
powershell -ExecutionPolicy Bypass -File .\web\Export-CimCity.ps1
```

Writes `cimcity-<COMPUTERNAME>.json`. Options: `-Namespace`, `-MaxInstances` (default 3), `-NoInstances` (schema only), `-TimeoutSec`, `-CountCap` (default 5000).

For ConfigMgr, run on the site server or SMS Provider machine:

```powershell
powershell -ExecutionPolicy Bypass -File .\web\Export-CimCity.ps1 -ConfigMgr
```

The import lands in the ConfigMgr tab automatically.
Sample instances can contain user names, serial numbers and paths, so review the file before sharing.

## Docs

- [docs/guide.md](docs/guide.md): the user guide (also at cimcity.app/docs/).
- [docs/test-plan.md](docs/test-plan.md): local suites and CI.
- [docs/map-context.md](docs/map-context.md): the map brief, with performance targets.
- [DESIGN.md](DESIGN.md), [docs/live-contract.md](docs/live-contract.md), [docs/style-guide.md](docs/style-guide.md).

## Roadmap

Tracked as [GitHub issues](../../issues): signed releases, a Services desk for CIM methods, the ConfigMgr client side and more.

## License

[MIT](LICENSE).
