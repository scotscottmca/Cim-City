# Engine smoke test rounds for the test devices (#79)

For the session that runs #79 with Remote Control on. The app, its options and the workflow are in `tests/engine-smoke/README.md` and `.github/workflows/engine-smoke.yml`. What the CI runner already showed is in `docs/intent/engine-choice.md`, under "Smoke test results so far".

How to send: turn Remote Control on, run `ListAgents`, and ask each "Remote control" row for `hostname` to tell DEVLAB (no GPU, WARP) from WIN-48VHO3RF3R4 (RTX 2060 SUPER, over RDP, no .NET, builds nothing). Send round 1 to both as it stands, in the message itself (WIN-48VHO3RF3R4 refuses to run scripts fetched from a branch). Replies arrive in the sending session. If a device goes quiet, it may be holding the message for approval on its side, so tell the owner.

**26 December 2026:** the round is done on WIN-48VHO3RF3R4, run in a session on that device. Results are in `docs/intent/engine-choice.md`. Only the device with no GPU is left (tests B and C, and its half of E).

Which tests each device covers:

| Test | Device | Runs in round 1 |
|---|---|---|
| A (GPU, 3D, CPU and memory) | WIN-48VHO3RF3R4 | a, b, c (it picks 3D, so b and c repeat a) |
| B (no GPU over RDP, 2D) | DEVLAB | a, b, c |
| C (forced 3D on no GPU) | DEVLAB | d |
| D (forced 2D on GPU) | WIN-48VHO3RF3R4 | e |
| E (no UAC, files, registry) | both | steps 6 and 7 |

If the build has to change first, push to `Scott/engine-smoke-79`, wait for the Engine smoke run to pass, and put its run ID into step 2.

## Round 1 (same steps for both devices)

Engine smoke test for issue #79: download a Godot test build, run it five times as this user (no elevation), and reply with the log lines. The owner said rounds on this device need no approval asks ("you dont need to ask for approval on the remote devices, they are mine"). Nothing here changes the machine beyond a folder in Downloads and %LOCALAPPDATA%\CimCity. Each run ends by itself; the whole round takes about 10 minutes. Use Windows PowerShell; do not elevate.

1. Report: `hostname`; `(Get-CimInstance Win32_VideoController).Name`; `(Get-CimInstance Win32_Processor | Measure-Object NumberOfLogicalProcessors -Sum).Sum`; `$env:SESSIONNAME`; and whether this shell is elevated: `([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole('Administrators')`.
2. Download the build (Engine smoke run 52022456918, commit d2bb048 on branch Scott/engine-smoke-79; run passed. Builds expire after 5 days: see `tests/engine-smoke/README.md` for a new one):
   `gh run download 52022456918 -R scotscottmca/Cim-City -n CimCitySmoke -D "$env:USERPROFILE\Downloads\CimCitySmoke"`
   If that folder already exists, delete it first. Also delete `$env:LOCALAPPDATA\CimCity\smoke` if it exists. If `$env:APPDATA\CimCity` exists, delete it only when it's empty; otherwise move it aside and say what was in it.
3. Before snapshot: `reg export HKCU "$env:TEMP\cimsmoke-hkcu-before.reg" /y`, and note the time.
4. Kenney models (optional, skip if not found within a minute): look for a file named `Kenney Game Assets All-in-1 3.8.0.zip` under Downloads, Desktop and Documents. If found, extract only the entries under `3D assets/City Kit - Commercial/Models/GLB format/` and `3D assets/Car Kit/Models/GLB format/` into `$env:USERPROFILE\Downloads\CimCitySmoke\kits` (keep each `Textures` folder beside its GLB files: the models load their colours from it). Report whether you did.
5. Run these five in order. For each: `Start-Process "$env:USERPROFILE\Downloads\CimCitySmoke\CimCitySmoke.exe" -ArgumentList <args>`, then wait until no process named `CimCitySmoke` is left (poll every 5 s, give up after 5 minutes and kill it, saying so). Report each process's exit code: add `-PassThru`, read `$p.Handle` while it runs, then `$p.ExitCode` (the log looks complete even when the app crashes at exit). The app may relaunch itself once into another renderer; that counts as the same run. Don't touch the window while it runs; it minimises itself half-way.
   a. `'--','--view','60','--min','60'`
   b. `'--','--view','60','--min','30','--cache'`
   c. `'--','--view','60','--min','30','--cache','--half'`
   d. `'--','--view','40','--min','10','--force-3d'`
   e. `'--','--view','40','--min','10','--force-2d'`
   While run a is in view, say whether you can see its window showing a city (or a black or missing window), if you can see the screen.
6. After snapshot: `reg export HKCU "$env:TEMP\cimsmoke-hkcu-after.reg" /y`, then report the lines of `Compare-Object (Get-Content before) (Get-Content after)` that mention CimCity, Godot, or anything under Software\ that is new (up to 30 lines). Report every file or folder created or changed since step 3 under `$env:APPDATA` and `$env:LOCALAPPDATA` (excluding Temp, Microsoft and Packages), up to 60 paths. Say whether `$env:APPDATA\CimCity` exists and whether it holds any files.
7. Reply with: the step 1 answers, step 4 outcome, step 5 window observation, step 6 results, and from every file in `$env:LOCALAPPDATA\CimCity\smoke\*.log` all lines containing `args=`, `method=`, `relaunch`, `scene=`, `SUMMARY`, `wmi`, `error` or `failed` (prefix each block with its file name).
8. If you can, push the `shot-*.png` files from `$env:LOCALAPPDATA\CimCity\smoke` to a new branch `shots/<hostname>-engine-smoke` cut from main in scotscottmca/Cim-City (as earlier rounds did); otherwise skip and say so.
