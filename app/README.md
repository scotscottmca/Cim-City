# CIM City, the rewrite

The rewrite on Godot 4 with C# (`docs/intent/INTENT.md`, `docs/intent/engine-choice.md`). Read `docs/godot-notes.md` before changing the code. Today's app is in `desktop/`. For now it's one window with the device as a city, a building for every class (#83, #84), beside a list of every WMI namespace and its classes (#80, #82). It chooses 3D or 2D (#81). There are no interiors, search or vehicles yet.

| Path | What it is |
|---|---|
| `CimCity/` | The Godot project. `Main.cs` is the window, `Wmi.cs` reads WMI, `Region.cs` walks every namespace, `Unreadable.cs` says why something can't be read, `Drawing.cs` chooses 3D or 2D, `Settings.cs` keeps the user's choice, `CityMap.cs` lays the city out with `Streets.cs`, `Subjects.cs` and `Dice.cs`, `CityView.cs` draws it, `Scenery.cs` says which model stands where, `Art.cs` knows the models, `Census.cs` counts the instances, `AppLog.cs` writes the log, `Caches.cs` removes the renderer caches that Godot leaves in `%APPDATA%\CimCity` (#109) |
| `CimCity/art/` | The Kenney models and what's recorded about each in `models.json` (#103). `docs/kenney-models.md` is the same record with pictures |
| `CimCity.Tests/` | The tests, run by GdUnit4Net |
| `check-app.ps1` | Checks the exported app from outside |
| `walk-namespaces.ps1` | Finds every namespace with PowerShell, for `check-app.ps1` to compare the app with |

What can't be read stays in the list, and hovering over it shows the full reason:

- **Fenced off:** you don't have permission. As a standard user that's about a dozen namespaces.
- **Roadworks:** anything else, such as a timeout or a provider that failed.

Double-click a class, or press Enter, to check whether it can be read. Counting tries the classes by itself too (see below), but a class it couldn't count is only marked on the map's sign, not in the list. It never reads a Windows Installer class such as `Win32_Product`, because that makes Windows check, and perhaps repair, every installed program.

It writes `%LOCALAPPDATA%\CimCity\app.log`, which holds the last launch only, and, once you change something in Settings, `%APPDATA%\CimCity\settings.json`.

## 3D or 2D

The app always starts in Godot's 3D renderer (Forward+) and looks at the graphics adapter it got. With a graphics card it stays there. With a software adapter, such as Microsoft Basic Render Driver, or none, it starts itself again once in Godot's Compatibility renderer and draws in 2D. It needs a new start because Godot can only change renderer at start. The line at the bottom of the window says which it is and why.

**Settings** offers Automatic, 3D and 2D, and restarts the app when you change it. 3D without a graphics card works, but it's slow, and the window stands still for about 10 seconds before the city first appears. It uses the Compatibility renderer too: it's more than twice as fast there as Forward+, which also crashes on Windows on Arm without a graphics card.

## The layout

Once every namespace has been read, `CityMap.Lay` places all of it on a grid of tiles. It's plain C#, with no Godot in it, and it takes under a second for 8,500 classes.

- **Settlements:** a namespace with 500 classes or more is a city, one with 50 or more is a town, and any other is a village. The name doesn't matter. The biggest is in the middle, and each of the others is placed near the namespace it's inside.
- **Districts:** each class goes to a district by subject, worked out from its name: hardware, networking, processes, services, security, storage, printing, software, system, events and performance. What fits none of them is in the Civic Centre, and so are subjects with fewer than four classes.
- **Streets:** they grow out from the centre one at a time. Each leaves an existing street and runs until it meets another, turns a corner or ends. Every plot is next to a street, and roads join all the settlements.
- **Room to grow:** each district has a few spare plots, which are parks. A new class takes one, and almost nothing else moves. A district that outgrows its room is laid out again.
- **The same city every time:** everything comes from the namespaces, the classes and a seed made from Windows' `MachineGuid`. The ID is hashed with a salt before it's used, and only a fingerprint of the whole plan goes in the log. Reinstalling Windows changes the ID, and cloned machines that skipped sysprep share it.

## The city

- **Moving around:** drag, or use the arrow keys. Zoom with the wheel or with + and -. Choosing a row in the list goes to that namespace or class.
- **Pointing at a building** shows its class, namespace, district and number of instances.
- **Size:** a class's number of instances gives its building one of eight sizes: 0, 1, 2 to 4, 5 to 19, 20 to 99, 100 to 499, 500 to 1,999, and 2,000 or more. Its name chooses between the two models of that size.
- **Counting** goes on in the background, the classes nearest the middle of the view first, and stops while the window is minimised. After each read it rests long enough to keep reading to 2% of the processor's time, so a device with 8,500 classes takes about 8 minutes on an 8-core PC. It stops at 2,000 instances and gives up on a class after 5 seconds. Until a class is counted, its building has the smallest size.
- **Never counted:** abstract classes, associations, Windows Installer's classes, and the slow ones that today's app also leaves out, such as `CIM_DataFile`, the event log and the performance counters. They keep the smallest size.
- **Drawing:** the city is drawn into a picture of its own, only when something in it changes. In 3D each model is one `MultiMesh` in each block of 16 by 16 tiles. In 2D the same models are pictures from straight above, at half resolution on a software adapter.

### The models

Every model comes from Kenney's kits, and version 1 replaces them all (#104), so each needs a complete record. To add or change one:

1. Edit its entry in `CimCity/art/models.json`: the kit, the file, how wide it is on its plot, what it's used for and what it looks like.
2. Run `node tools/art/bake-app.mjs` with `KENNEY_PACK` set to the path of Kenney Game Assets All-in-1 3.9.0. It copies the models, measures them, draws the 2D pictures and writes `docs/kenney-models.md`.
3. Look at the new pictures and check the description against them.

A test fails when a model has no complete record.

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
