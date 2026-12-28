# CIM City engine smoke test (issue #79)

A throwaway Godot 4.8 C# app that checks the claims in `docs/intent/engine-choice.md` on real Windows machines. It is not the rewrite and nothing here ships.

What it does:

1. Logs which renderer, rendering driver and graphics adapter Godot came up on.
2. Picks the scene from the adapter alone. A software adapter (Microsoft Basic Render Driver, WARP) gets the 2D scene in the Compatibility renderer, relaunching itself into it if Forward+ came up first. Anything else gets the 3D scene.
3. Reads WMI with `Microsoft.Management.Infrastructure`: one `Win32_Process` query and a process-creation event subscription (it starts a hidden `ping.exe` for the subscription to see).
4. Draws about 200 Kenney buildings and 50 moving Kenney vehicles. The 2D scene uses the baked sheets from `web/brand/art`. The 3D scene loads the kits' GLB files at runtime if a `kits` folder sits beside the exe (or `--kits <dir>`), otherwise it shows the same baked sheets as billboards.
5. Measures its own CPU and memory, in view for `--view` seconds, then minimises itself for `--min` seconds, writes a `SUMMARY` and quits.

Everything is written to `%LOCALAPPDATA%\CimCity\smoke\` (a log per process and a screenshot taken at 10 seconds).

## Running it

Get the build from the Engine smoke workflow, then run it from any folder as a standard user:

```
gh run download <run-id> -R scotscottmca/Cim-City -n CimCitySmoke -D C:\CimCitySmoke
C:\CimCitySmoke\CimCitySmoke.exe -- --view 60 --min 60
C:\CimCitySmoke\CimCitySmoke.exe -- --view 60 --min 60 --force-2d
C:\CimCitySmoke\CimCitySmoke.exe -- --view 60 --min 60 --force-3d
```

Arguments for the app go after `--`. `Main.cs` lists them all.

## Trial test mode (#100)

Tried, but not chosen: the rewrite uses GdUnit4Net and a small check from outside (`docs/test-plan.md`). It stays here to test the smoke app itself. The chosen pair:

```
$env:GODOT_BIN = '<Godot_v4.8-stable_mono_win64.exe>'
dotnet test tests/engine-smoke-tests/CimCitySmoke.Tests.csproj --settings tests/engine-smoke-tests/2d.runsettings
pwsh tests/engine-smoke/check-app.ps1 -Exe <CimCitySmoke.exe> -Out <dir>
```

For 3D, use `3d.runsettings` with `$env:SMOKE_3D = '1'`, and `-AppArgs '-- --force-3d'` for the check.

`--test <dir>` makes the app run its own checks: the scene fits the adapter, the window is open, `root\cimv2` is listed, the city is drawn, and a click selects the building under it. It writes `result.json` and `screen.png`, and exits 0 or 1. `drive.ps1` starts it and adds what only an outside process can see: Windows shows the window, one real mouse click arrives (`-OsClick`), and the app closes with exit code 0.

```
pwsh tests/engine-smoke/drive.ps1 -Exe <CimCitySmoke.exe> -Out <dir> -OsClick
pwsh tests/engine-smoke/drive.ps1 -Exe <CimCitySmoke.exe> -Out <dir> -AppArgs '--keep-templates'
```

The second one has to fail on a machine with a `kits` folder beside the exe: it brings back the crash at exit that the first build had.

No build to download? Artifacts expire, and runs can be deleted. Until the workflow is on `main`, GitHub refuses to start it by hand ("workflow not found on the default branch"), so push a change to a file in this folder: that starts it. Then use the new run ID.
