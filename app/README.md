# CIM City, the rewrite

The rewrite on Godot 4 with C# (`docs/intent/INTENT.md`, `docs/intent/engine-choice.md`). Read `docs/godot-notes.md` before changing the code. Today's app is in `desktop/`. For now it's one window that lists every WMI namespace on the device it runs on, with its classes (#80, #82). It chooses 3D or 2D (#81) and works out where everything in the city goes (#83), but nothing draws the city yet.

| Path | What it is |
|---|---|
| `CimCity/` | The Godot project. `Main.cs` is the window, `Wmi.cs` reads WMI, `Region.cs` walks every namespace, `Unreadable.cs` says why something can't be read, `Drawing.cs` chooses 3D or 2D, `Settings.cs` keeps the user's choice, `CityMap.cs` lays the city out with `Streets.cs`, `Subjects.cs` and `Dice.cs`, `AppLog.cs` writes the log, `Caches.cs` removes the renderer caches that Godot leaves in `%APPDATA%\CimCity` (#109) |
| `CimCity.Tests/` | The tests, run by GdUnit4Net |
| `check-app.ps1` | Checks the exported app from outside |
| `walk-namespaces.ps1` | Finds every namespace with PowerShell, for `check-app.ps1` to compare the app with |

What can't be read stays in the list, and hovering over it shows the full reason:

- **Fenced off:** you don't have permission. As a standard user that's about a dozen namespaces.
- **Roadworks:** anything else, such as a timeout or a provider that failed.

Double-click a class, or press Enter, to check whether it can be read. The app doesn't try every class by itself: there are thousands, and each read starts a provider. It never reads a Windows Installer class such as `Win32_Product`, because that makes Windows check, and perhaps repair, every installed program.

It writes `%LOCALAPPDATA%\CimCity\app.log`, which holds the last launch only, and, once you change something in Settings, `%APPDATA%\CimCity\settings.json`.

## 3D or 2D

The app always starts in Godot's 3D renderer (Forward+) and looks at the graphics adapter it got. With a graphics card it stays there. With a software adapter, such as Microsoft Basic Render Driver, or none, it starts itself again once in the 2D renderer (Compatibility), because Godot can only change renderer at start. The line at the bottom of the window says which it is and why.

**Settings** offers Automatic, 3D and 2D, and restarts the app when you change it. 3D without a graphics card works, but it's slow.

## The layout

Once every namespace has been read, `CityMap.Lay` places all of it on a grid of tiles. It's plain C#, with no Godot in it, and it takes under a second for 8,500 classes.

- **Settlements:** a namespace with 500 classes or more is a city, one with 50 or more is a town, and any other is a village. The name doesn't matter. The biggest is in the middle, and each of the others is placed near the namespace it's inside.
- **Districts:** each class goes to a district by subject, worked out from its name: hardware, networking, processes, services, security, storage, printing, software, system, events and performance. What fits none of them is in the Civic Centre, and so are subjects with fewer than four classes.
- **Streets:** they grow out from the centre one at a time. Each leaves an existing street and runs until it meets another, turns a corner or ends. Every plot is next to a street, and roads join all the settlements.
- **Room to grow:** each district has a few spare plots, which are parks. A new class takes one, and almost nothing else moves. A district that outgrows its room is laid out again.
- **The same city every time:** everything comes from the namespaces, the classes and a seed made from Windows' `MachineGuid`. The ID is hashed with a salt before it's used, and only a fingerprint of the whole plan goes in the log. Reinstalling Windows changes the ID, and cloned machines that skipped sysprep share it.

## Build and test

You need the .NET 10 SDK, Godot 4.8 .NET (with `GODOT_BIN` set to its `Godot_v4.8-stable_mono_win64.exe`) and, for the export, its export templates.

```
dotnet test app/CimCity.Tests/CimCity.Tests.csproj --settings app/CimCity.Tests/tests.runsettings
dotnet test app/CimCity.Tests/CimCity.Tests.csproj --settings app/CimCity.Tests/tests-3d.runsettings --filter FullyQualifiedName~SceneTest
& $env:GODOT_BIN --headless --path app/CimCity --import
& $env:GODOT_BIN --headless --path app/CimCity --export-release "Windows Desktop" <folder>\CimCity.exe
pwsh app/check-app.ps1 -Exe <folder>\CimCity.exe
```

Without them, take the export from CI: the `CimCity-beta-win-x64` artifact of any Desktop run. `docs/test-plan.md` says what each layer checks.
