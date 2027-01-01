# CIM City: what it was meant to be

This is the original intent for CIM City, captured in an interview on 16 December 2026, before anyone compared it with the code. It's written so each statement can be checked against what got built. Every item left open in the first draft was settled the same day. The gaps found later were settled on 26 December 2026.

Where this file and the code disagree, the disagreement is the finding. Don't quietly edit this file to match the code.

## Goal

1. CIM City is a live, explorable model of the Windows CIM/WMI repository on the device it runs on. It looks and plays like a city-building game in the style of SimCity.
2. It exists because WMI Explorer is widely used but unmaintained and no fun to use. CIM City should do its job and be enjoyable while doing it.
3. It is roughly 70% explorer and 30% tool. When understanding and exploring the device conflicts with getting a task done fast, exploring wins, except for the "go direct" route in statement 34.
4. It is a free, open-source community tool. The repository has been public since 28 December 2026, after a check of its history for secrets and machine names.

## Who it's for

5. It serves two audiences equally: admins and developers who already know WMI, and curious technical people (help desk staff, students, hobbyists) who don't.
6. Wherever a class is named (signs, building interiors, search results, taxi stops), a friendly name is shown first with the raw WMI name underneath, for example "Signed Drivers Depot" over `Win32_PnPSignedDriver`.

## The city

7. The city is generated from the live WMI data of the device it runs on. No bundled or sample data is ever presented as if it were the device.
8. Each WMI namespace is a settlement: a city, town or village. The settlement's size follows how many classes the namespace holds, so `root\cimv2` is the big city.
9. Inside each settlement, classes are grouped into districts by subject, such as hardware, networking, processes, services, security and storage.
10. The layout looks as much like a real city and suburbs as possible, not a grid of boxes.
11. Every building is reachable by road. No building stands without a road to it. Associations may shape the road layout, but don't have to.
12. Buildings are mostly decorative, but a building's size follows its class's instance count (residents): more instances get a bigger building model, fewer get a smaller one. Association classes are never counted, because reading one can take minutes, so their buildings keep the smallest size. One other building is an exception, because its size means importance: a skyscraper for the computer itself (`Win32_ComputerSystem`), in the centre of its city. No other class has one.
13. Building size changes live. When a class's instance count crosses a size band, a construction crew upgrades or downsizes the building. The bands are 0, 1, 2 to 4, 5 to 19, 20 to 99, 100 to 499, 500 to 1,999, and 2,000 or more.
14. Two devices with different WMI contents produce visibly different cities. No two cities should look alike.
15. The same device produces the same city on every launch. The layout is worked out from the device itself (its namespaces and classes, plus Windows' own machine ID, `MachineGuid`), not at random. The machine ID is hashed with a CimCity salt before it's used. Only the hash is ever saved, and neither leaves the device.
16. The user can save their city and load it again later, to keep what has changed or grown since the city was first laid out.
17. Namespaces and classes the current user can't read (for example when not running as admin) appear as locked or fenced-off areas. They are not silently left out. A class that can't be read for any other reason (a timeout, a failed provider, an error) is cordoned off as roadworks, with barriers and cones and a sign naming the reason, such as "Couldn't read: timed out". Hovering over it shows the full reason. The emergency services never respond to CimCity's own failed reads.

## Making it feel alive

18. Changes on the device are detected as close to real time as possible.
19. Animations of those changes play at a pace a person can watch. Accuracy of timing gives way to the show: a process that starts in milliseconds can still get a full construction scene.
20. Everything has its own vehicles and animations. The city should feel alive.
21. Traffic volume reflects real device activity, drawn from three sources: how busy each class's residents are (process CPU and IO, state changes, events), real traffic between processes (network connections, pipes, RPC), and WMI query activity.
22. Traffic behaves realistically: it stops at traffic lights and moves at a watchable speed.
23. When a new process, class or instance appears, a construction site opens for it. A crew drives from the construction yard to the site and back to the yard once the work is done.
24. The three emergency services each cover one kind of problem: police for things that are stuck, ambulances for software that's sick, fire crews for hardware trouble.
25. Police attend hung (not responding) processes, and services stuck in "starting" or "stopping".
26. An ambulance attends, and the patient goes to hospital, when:
    - a service set to start automatically isn't running
    - a service stopped unexpectedly or failed to start (Service Control Manager events)
    - a process crashed or faulted (Application Error or Windows Error Reporting events)
    - a process keeps restarting (crash-looping)
27. Fire crews attend:
    - devices with a problem code (`Win32_PnPEntity` where `ConfigManagerErrorCode` isn't 0)
    - disks reporting bad SMART health
    - heat or battery problems, where WMI exposes them (for example thermal zones and battery health)
28. Police, ambulances and fire crews only flag a problem and may tell the user how to fix it themselves. They never change the device (see statement 48).

## Finding your way around

29. The user can search for a class.
30. Every search result offers two ways there: "go direct", which arrives at the building or its query panel at once with no animation to sit through, and "take the tour", which goes by taxi. Both options are always shown.
31. The first time someone uses search, "take the tour" is the default. After that, the default is whichever of the two they chose last.
32. There are several taxi ranks dotted around the city. A trip leaves from the rank nearest the camera.
33. On the tour, the camera follows the taxi from the rank to the destination. It stops at each step of the namespace path: `root`, then the namespace, then the district, then the class.
34. "Go direct" skips the taxi and the animation entirely.
35. An underground metro shows WMI providers. Stations are provider DLLs or the `WmiPrvSE.exe` hosts, and each line shows which buildings that provider serves.
36. An overground railway links settlements, showing connections between namespaces. A main line follows parent and child namespaces, so every settlement has a station. Extra lines join namespaces served by the same WMI provider.
37. A tram network shows inheritance. Each tram route runs from a `CIM_*` ancestor through to the `Win32_*` (and other) classes that descend from it, and the tram lines stay visible on the streets even when no tram is running.

## Inside a building

38. The user can enter the building of any class.
39. Inside, the class's instances are shown as residents. The inside matches the outside, with every resident in view: a house for 1 to 4 has a room for each, a block of flats for 5 to 99 has a flat for each, and a shop for 100 or more, or a warehouse for 2,000 or more, has a product or box for each, on shelves grouped by a property. The house of a class with no instances stays shut, and the panel lists the properties an instance would have. The building of a class that's never counted or can't be read also stays shut. The panel says why, and lists the properties from the class's definition when that can be read. What's inside is what was read on the way in. When the class's number of instances changes, nothing moves: the panel says so and offers to read it again. Past what the warehouse holds, a box stands for 10 or 100. The skyscraper of statement 12 has no inside: what's in the computer is the city around it.
40. From inside, the user can run read-only queries against the class.

## How it's built

41. CIM City is one native Windows desktop application. Reading WMI and drawing the city happen in the same app.
42. It is written in C# / .NET on a game engine. Any engine will do if it meets statements 47 and 51 to 55, and its licence suits an open-source community tool.
43. The current path of exporting from the device and viewing the export in a browser is to be retired, and the target has no browser-based viewer. Until the engine-based desktop app (statement 42) can do everything the browser viewer does, the viewer, the export script and the hosted site stay as they are. Once it can, all three are retired together, and cimcity.app becomes a download page for the desktop app.

## Rights and rendering

44. It runs as a standard user and offers to relaunch as admin to unlock more of the city.
45. When the app gets a hardware graphics adapter, the city is drawn in 3D.
46. When the app gets only a software adapter (such as the Microsoft Basic Render Driver), or none, the city is drawn as a 2D top-down map, made from the art in statement 49 (2D kits, or the 3D models rendered top-down ahead of time). It has the same layout and features: vehicles, crews and the taxi still move, and the user can still enter buildings and query.
47. The renderer is chosen automatically from the graphics adapter the app actually gets at start-up, not from whether the machine has a GPU or whether the session is Remote Desktop. A Remote Desktop session can get a software adapter even on a server with a GPU. If the 3D renderer starts on a software adapter, the app switches to 2D. The user can override the choice. It must run over Remote Desktop on a server with no GPU.

## What it must never do

48. It changes the device only by calling a WMI method from the Services desk, and only when all of these hold:
    - The desk is locked at every launch. Unlocking it takes a Yes in the app's own dialog, not in the page, and lasts until the app closes.
    - Every call asks again in the app's own dialog. The dialog names the method, its parameters and the same call in PowerShell, and No is the default.
    - Every call, whether made or declined, is written to a log on the device.
    - Calls go only to the PC it runs on, never to a remote machine.
    - In ConfigMgr namespaces, only methods on a fixed allow-list can be called.

    Nothing else ever changes the device: no property writes and no creating or deleting instances. Police, ambulances and fire crews never act on the device.
49. Every building, vehicle, person and prop on the map is a real model, in the beta (every release of the rewrite before version 1) and in version 1. The models are ANIMPIC Studio's (https://animpic.store/). What none of its packs has is CIM City's own, written as a script and modelled in Blender through Blender MCP. Kenney's models (https://kenney.nl/) aren't mixed in: they only stand in for the whole set in a build without access to the licensed one, and no release is built that way. Shapes or images drawn in code fill a gap only when there's no model for the thing, and only when absolutely necessary. The engine's own lighting, shaders, particles, water and terrain don't count as drawn in code.
50. Nothing about the device's WMI contents ever leaves the device. The usage ping in statements 57 to 59 is the only network traffic it starts on its own.
51. It is not resource intensive. Measured on an ordinary 4-core office machine, each figure has a target and a hard ceiling. Going over the target is a warning; going over the ceiling fails.

    | Measure | Target | Hard ceiling |
    |---|---|---|
    | Collecting WMI data (the part that reads the device) | 2% CPU on average | 4% CPU |
    | Whole app with the city in view | 10% CPU on average | 20% CPU |
    | Whole app minimised or in the background | 1% CPU | 2% CPU |
    | Memory | 1 GB | 2 GB |

52. When the app is minimised or in the background, it stops drawing.
53. It uses WMI event subscriptions where possible. Where it has to poll, it polls no class more often than once every 2 seconds as a target, and never more often than once a second.
54. It needs no installer, service, driver or registry changes, and runs from any folder, including a read-only one. It writes to two per-user folders and nowhere else. `%LOCALAPPDATA%\CimCity` holds the Services desk log (statement 48) and saved cities (statement 16), and never roams. `%APPDATA%\CimCity` holds settings only, so they can follow the user to another PC. Settings never contain anything read from WMI (statement 50).
55. It doesn't require admin rights.
56. Connecting to remote devices is out of scope for now. It is planned for later, so the design shouldn't rule it out.

## Usage statistics

57. It sends an anonymous usage ping to a small Cloudflare Worker that the owner runs on a cimcity.app subdomain. The Worker stores the fields in statement 58 and the date, and no IP addresses. It is on by default, with a notice on first run and a setting to turn it off.
58. The ping contains only the app version, the Windows version, the renderer in use (3D or 2D) and a random install ID. It never contains anything about the city or the device's WMI contents.
59. If the ping fails or there is no network, it does nothing. No error shown, no retry loop.

## What "done" means

60. Version 1 is done when statements 1 to 65, 67 and 68 are all true. Every release of the rewrite before that is a beta. Only two things are deferred: remote connections (statement 56) and the ConfigMgr city (statement 66), which is planned for version 1.5.

## Also in version 1

These were in the app before this file was written, and were kept when it was checked against the code.

61. The device's CPU load shows as the sky over the city, and its memory use shows as the water level in a water tower.
62. Day and night follow the device's clock by default. The user can fix it to day or to night instead.
63. When a class is deleted, its building is boarded up and a garbage truck takes it away. Garbage collection is a city service of its own, apart from the three emergency services (statement 24), and like them it never changes the device.
64. A hand-made sample city is available as a demo. It appears only when the user chooses it: from the menu, or from the error screen when WMI can't be read at all. The app always opens on the real device. The sample is always labelled as a sample and never presented as the device (statement 7).
65. Busy buildings are shown by real traffic (statement 21), not by a heat tint on the buildings.

## After version 1

66. Version 1.5 adds a ConfigMgr city: the SMS Provider's site namespace and the client's `root\ccm` namespaces, with neighbourhoods grouped by feature area. It is not part of version 1.

## How the rewrite is made

Added on 26 December 2026. Both are part of version 1 (statement 60).

67. The rewrite is test driven. Work on each issue starts with failing tests for its "done when" list, and nothing merges until they pass in CI, including a run of the real app. The only manual checks are on a short written list with a reason for each, such as frame rate on a real GPU and how the city looks.
68. Every model the rewrite uses is recorded: its pack and file, or the script that makes it, where it's used, its size and footprint, its colours, and a picture. For ANIMPIC's models the record is in the private repository with them.
