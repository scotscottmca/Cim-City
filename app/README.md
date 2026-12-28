# CIM City, the rewrite

The rewrite on Godot 4 with C# (`docs/intent/INTENT.md`, `docs/intent/engine-choice.md`). Today's app is in `desktop/`. For now this is the skeleton (#80): one window that lists the classes of `root\cimv2` on the device it runs on.

| Path | What it is |
|---|---|
| `CimCity/` | The Godot project. `Main.cs` is the window, `Wmi.cs` reads WMI, `AppLog.cs` writes the log, `Caches.cs` removes the renderer caches that Godot leaves in `%APPDATA%\CimCity` (#109) |
| `CimCity.Tests/` | The tests, run by GdUnit4Net |
| `check-app.ps1` | Checks the exported app from outside |

It writes `%LOCALAPPDATA%\CimCity\app.log`, which holds the last launch only, and nothing else. There are no settings yet.

## Build and test

You need the .NET 10 SDK, Godot 4.8 .NET (with `GODOT_BIN` set to its `Godot_v4.8-stable_mono_win64.exe`) and, for the export, its export templates.

```
dotnet test app/CimCity.Tests/CimCity.Tests.csproj --settings app/CimCity.Tests/tests.runsettings
& $env:GODOT_BIN --headless --path app/CimCity --import
& $env:GODOT_BIN --headless --path app/CimCity --export-release "Windows Desktop" <folder>\CimCity.exe
pwsh app/check-app.ps1 -Exe <folder>\CimCity.exe
```

Without them, take the export from CI: the `CimCity-beta-win-x64` artifact of any Desktop run. `docs/test-plan.md` says what each layer checks.
