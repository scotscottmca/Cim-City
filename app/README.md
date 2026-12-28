# CIM City, the rewrite

The rewrite on Godot 4 with C# (`docs/intent/INTENT.md`, `docs/intent/engine-choice.md`). Today's app is in `desktop/`. For now it's one window that lists every WMI namespace on the device it runs on, with its classes (#80, #82). Nothing is drawn as a city yet.

| Path | What it is |
|---|---|
| `CimCity/` | The Godot project. `Main.cs` is the window, `Wmi.cs` reads WMI, `Region.cs` walks every namespace, `Unreadable.cs` says why something can't be read, `AppLog.cs` writes the log, `Caches.cs` removes the renderer caches that Godot leaves in `%APPDATA%\CimCity` (#109) |
| `CimCity.Tests/` | The tests, run by GdUnit4Net |
| `check-app.ps1` | Checks the exported app from outside |
| `walk-namespaces.ps1` | Finds every namespace with PowerShell, for `check-app.ps1` to compare the app with |

What can't be read stays in the list, and hovering over it shows the full reason:

- **Fenced off:** you don't have permission. As a standard user that's about a dozen namespaces.
- **Roadworks:** anything else, such as a timeout or a provider that failed.

Double-click a class, or press Enter, to check whether it can be read. The app doesn't try every class by itself: there are thousands, and each read starts a provider. It never reads a Windows Installer class such as `Win32_Product`, because that makes Windows check, and perhaps repair, every installed program.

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
