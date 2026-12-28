# Engine choice for the CIM City rewrite

Written 16 December 2026, after the owner approved `docs/intent/INTENT.md` and chose to rewrite CIM City on a C# game engine (drift report, finding on statement 42). This file picks the engine. It doesn't start the rewrite.

## Decision

**Godot 4 with C#, chosen by the owner on 27 December 2026 (#79), on one condition: test B has to pass before work on the city layout (#83) starts.** The app skeleton (#80), the renderer switch (#81) and reading the namespaces (#82) can start now.

Tests B and C and half of E are still open, because no server without a GPU was available. If B fails and starting directly in the 2D renderer doesn't fix it, the engine is open again and MonoGame gets the same test. The risks are under "Choosing Godot without tests B and C".

## Recommendation

Use Godot 4 with C# (Godot 4.5 or later, .NET 8 minimum, .NET 10 to match the current host).

It's the only candidate that has, out of the box, all of these: an MIT licence, a real 3D renderer and a real 2D renderer in the same engine, documented automatic fallback from Vulkan/Direct3D 12 down to an OpenGL path that runs over Direct3D 11 (ANGLE), runtime loading of GLB and FBX, a bundled .NET runtime in exports, and a documented low-CPU mode for idle frames.

Runner-up: MonoGame (WindowsDX). It has the most predictable no-GPU story (plain Direct3D 11, with an explicit WARP switch), but it's a framework, not an engine. We'd write the 3D scene, camera, lighting, UI and asset handling ourselves, so it's a much bigger rewrite.

Switch to the runner-up if the Windows smoke test below fails for Godot in a way that settings can't fix: the exported app shows no window or a black window over RDP on the no-GPU Server VM, or the 2D city stays above the 20% CPU ceiling (statement 51) on WARP with the frame rate capped at 30.

Stride and Unity are rejected, for reasons given below.

## The constraints

From `INTENT.md`:

| # | Constraint |
|---|---|
| 42 | C# / .NET on a game engine, with a licence that suits an open-source community tool. The repo is MIT. |
| 44, 55 | Runs as a standard user. No admin needed. |
| 45, 46 | 3D on a hardware graphics adapter. 2D top-down on a software adapter or none, same layout and features. |
| 47 | Renderer chosen automatically from the graphics adapter the app actually gets, user can override. If 3D starts on a software adapter, switch to 2D. Must run over Remote Desktop on a server with no GPU. |
| 49 | Everything on the map is a real model: Kenney's in the beta (GLB/OBJ/FBX, 2D sprites), CIM City's own from Blender in version 1. |
| 51 | 4-core office machine: city in view 10% CPU target / 20% ceiling, minimised 1% / 2%, memory 1 GB / 2 GB, WMI collection 2% / 4%. |
| 52 | Stops drawing when minimised or in the background. |
| 53 | WMI event subscriptions where possible (the engine has to host `Microsoft.Management.Infrastructure`). |
| 54 | No installer, service, driver or registry changes. Runs from any folder, including a read-only one, and writes only its log and saved cities to `%LOCALAPPDATA%\CimCity`, and settings to `%APPDATA%\CimCity`. |

## What "no GPU over RDP" actually means on Windows

This decides most of the comparison, so it comes first.

- With no usable GPU, Windows gives every app the Microsoft Basic Render Driver, which is WARP, a software rasteriser. It shows up in DXGI adapter enumeration and supports Direct3D 11 up to feature level 11_1, and Direct3D 12 at 12_0 and 12_1 since Windows 10 1709. ([WARP guide](https://learn.microsoft.com/windows/win32/direct3darticles/directx-warp), [Direct3D 11.1 features](https://learn.microsoft.com/windows/win32/direct3d11/direct3d-11-1-features#extended-support-for-warp-devices), [DXGI adapters](https://learn.microsoft.com/windows/win32/direct3ddxgi/d3d10-graphics-programming-guide-dxgi#enumerating-adapters))
- There is no Vulkan on WARP, and no OpenGL above the old GDI 1.1 implementation unless a vendor driver is present. *Inferred: Microsoft documents WARP as a Direct3D rasteriser only.*
- On an RD Session Host, sessions use the Basic Render Driver by default even when the server has a GPU, unless the "Use hardware graphics adapters for all Remote Desktop Services sessions" policy is on. Other RDP sessions use the hardware GPU by default. ([Policy CSP TS_DX_USE_FULL_HWGPU](https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-terminalserver#ts%5C_dx%5C_use%5C_full%5C_hwgpu), [consoles vs terminals](https://learn.microsoft.com/windows/win32/termserv/consoles-vs-terminals#what-happens-when-i-remote-into-a-machine))

So for statement 47:

1. Any engine that can render through Direct3D 11 will get a device on a no-GPU server. Vulkan-only or OpenGL-only engines won't.
2. "Is there a GPU?" means checking the adapter the app actually got, not whether one is installed or whether the session is RDP. If the adapter is the Basic Render Driver (or DXGI flags it as software), use 2D. Otherwise use 3D.

## Comparison

Key: **Doc** = stated in current documentation (linked). **Inferred** = follows from documented facts but isn't stated. **Test** = needs proof on Windows (see the smoke test). **From memory** = my own knowledge, not checked against current docs this time.

### Godot 4 (C#)

| Question | Answer | Basis |
|---|---|---|
| Licence | MIT. Ship the licence text, plus `COPYRIGHT.txt` for third-party parts. | Doc: [complying with licences](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html) |
| Portable folder, standard user | Export gives `CimCity.exe`, a `.pck` (or embedded in the exe) and a `data_CimCity_windows_x86_64` folder. "Godot bundles the parts of .NET needed to run already-compiled games", so there's no runtime install, which fixes the server problem in the drift report. x86_64 and arm64 exports exist. Settings go to `user://` (under `%APPDATA%`) by default, and from memory a project setting can redirect it. No registry, no admin. | Doc: [C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html), [compiling with .NET, data directory](https://docs.godotengine.org/en/stable/engine_details/development/compiling/compiling_with_dotnet.html), [exporting for Windows](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_windows.html). `user://` redirect is from memory. Arm64 with C# is Test. |
| RDP on a no-GPU server | Since 4.4, Forward+ tries Vulkan, then Direct3D 12, then falls back to the Compatibility renderer if `fallback_to_opengl3` is on. Compatibility on Windows tries native OpenGL 3.3 and falls back to ANGLE over Direct3D 11 (`fallback_to_angle`, on by default). ANGLE on D3D11 lands on WARP. The chain is documented. Whether each link holds on the Basic Render Driver isn't, and Godot's D3D12 driver may skip software adapters. | Doc: [renderers](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html), [ProjectSettings `gl_compatibility/*`, `rendering_device/*`](https://docs.godotengine.org/en/stable/classes/class_projectsettings.html). End-to-end is Test. |
| 3D with GPU, 2D without, auto with override | The rendering method is fixed at launch, by project setting or `--rendering-method` / `--rendering-driver`. The 3D city and the 2D city are two scenes in one app. At startup the C# code reads `RenderingServer.GetVideoAdapterName()` and loads the 2D scene only if the adapter is software (the Basic Render Driver). An old real GPU that ended up on the Compatibility renderer still gets 3D (statement 45). WARP also does Direct3D 12, so Forward+ may come up on WARP rather than fall back. In that case the app relaunches itself into Compatibility before drawing the 2D city. The user override relaunches the exe with `--rendering-method gl_compatibility --rendering-driver opengl3_angle` (2D) or `forward_plus` (3D), or writes the choice to settings for next launch. Godot's own 2D (CanvasItem) is first-class, not a 3D camera looking down. | Doc: [command line](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html), [RenderingServer](https://docs.godotengine.org/en/stable/classes/class_renderingserver.html). Adapter name on WARP is Test. |
| Kenney art | GLB/glTF are first-class, in the editor and at runtime (`GLTFDocument`). FBX at runtime since 4.3 (`FBXDocument`). OBJ imports in the editor (from memory). PNG sprites and atlases are native. The kits `tools/art/bake.mjs` already unpacks into `tools/art/kits` are the GLB versions, so there's nothing to convert. The 2D top-down sprites can keep coming from `tools/art/bake.mjs`, or be baked in Godot with an orthographic camera in a SubViewport. | Doc: [runtime file loading](https://docs.godotengine.org/en/stable/tutorials/io/runtime_file_loading_and_saving.html) |
| WMI via MMI | Godot C# projects are ordinary SDK-style `.csproj` files on .NET 8+, and NuGet `PackageReference` is supported. `Microsoft.Management.Infrastructure` 3.0.0 targets .NET Standard 1.6 and pulls in `Microsoft.Management.Infrastructure.Runtime.Win`. It runs on net10.0 today in `desktop/CimCity.Desktop`. Most of `Program.cs`'s WMI code should move across as-is. Whether Godot's export copies the runtime-specific assets of `Runtime.Win` into `data_*` isn't documented. | Doc: [C# basics, NuGet](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html), [nuget.org MMI 3.0.0](https://www.nuget.org/packages/Microsoft.Management.Infrastructure/3.0.0). Export is Test. |
| Idle CPU, memory | `low_processor_mode` only redraws when something changed, with a frame-time floor set by `low_processor_mode_sleep_usec`. `Engine.MaxFps` caps the frame rate (from memory). Godot doesn't draw while minimised (from memory, Test). Low-processor mode won't help while traffic is animating, so the levers for "city in view" are a 30 fps cap and keeping the scene cheap. No documented numbers for CPU or memory. | Doc: [creating applications, performance](https://docs.godotengine.org/en/stable/tutorials/ui/creating_applications.html), [OS](https://docs.godotengine.org/en/stable/classes/class_os.html). Numbers are Test. |
| Other | The editor runs on macOS, Windows and Linux. Assumption the owner can strike: building on the owner's Mac matters. Exporting a Windows C# build from macOS is Test. Running the app needs Windows either way. Large community and active releases. | From memory |

### Stride

| Question | Answer | Basis |
|---|---|---|
| Licence | MIT (.NET Foundation). | Doc: [LICENSE.md](https://github.com/stride3d/stride/blob/master/LICENSE.md) |
| Portable folder | A plain .NET app, so a self-contained `dotnet publish` folder should work. Whether a built game needs a prerequisites installer or redistributable couldn't be confirmed (the docs page for Windows publishing returned 404). | Inferred / Test |
| RDP on a no-GPU server | Direct3D 11 is the default on Windows and is the stable backend, which is the right API for WARP. The graphics API is chosen at build time (`<StrideGraphicsApi>` in the `.csproj`), and there's no documented runtime WARP or software-adapter option. | Doc: [graphics API](https://github.com/stride3d/stride-docs/blob/master/en/manual/graphics/graphics-api.md). WARP is Test. |
| 3D and 2D | 3D-first. 2D is sprites in a 3D scene. Both could live in one app, but there's no separate 2D renderer. | From memory |
| Kenney art | FBX, OBJ, DAE and more through Assimp at build time. The docs disagree about GLB (one page lists `.glb`/`.gltf`, the Unity and Godot comparison pages don't). Runtime glTF needs a community snippet. | Doc: [import animations](https://github.com/stride3d/stride-docs/blob/master/en/manual/animation/import-animations.md) |
| WMI via MMI | Plain .NET 8+, so it should work as it does today. | Inferred |
| Idle CPU | The game loop runs every frame. The manual documents `IsFixedTimeStep`, `TargetElapsedTime` and `Window.IsMinimized`, so the app can throttle itself. I didn't find built-in minimised or unfocused throttling in the manual. The API reference may have it. | Doc: [window configuration](https://github.com/stride3d/stride-docs/blob/master/en/manual/graphics/window-configuration.md). The rest is Test. |
| Why not | Game Studio, the editor, is Windows-only (from memory), so it doesn't run on a Mac, if that matters. Smallest community of the four. No real 2D path. No documented WARP story. Nothing it does beats Godot for this app. |  |

### MonoGame (and FNA)

| Question | Answer | Basis |
|---|---|---|
| Licence | MonoGame: Ms-PL, with portions under MIT. FNA: Ms-PL, with FNA3D under zlib. Ms-PL is permissive and fine to ship beside MIT code. The catch is that redistributed source of the Ms-PL parts stays Ms-PL. | Doc: [MonoGame LICENSE](https://github.com/MonoGame/MonoGame/blob/develop/LICENSE.txt), [FNA LICENSE](https://github.com/FNA-XNA/FNA/blob/master/licenses/LICENSE), [FNA3D README](https://github.com/FNA-XNA/FNA3D) |
| Portable folder | Self-contained `dotnet publish`. No installer. | Inferred |
| RDP on a no-GPU server | WindowsDX is Direct3D 11, and `GraphicsAdapter.UseDriverType = FastSoftware` asks for WARP explicitly. That's the clearest no-GPU story of any candidate. DesktopGL is OpenGL and will fail over RDP without a GPU, so it's out. FNA3D picks a backend at runtime (SDL_GPU, OpenGL or Direct3D). | Doc: [GraphicsAdapter.UseDriverType](https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.GraphicsAdapter.html). Runtime is Test. |
| 3D and 2D | `SpriteBatch` for 2D, and `BasicEffect` plus your own shaders for 3D. No scene graph, lighting, UI or picking. We write all of it. | From memory |
| Kenney art | Build-time content pipeline. FBX through Assimp (`OpenAssetImporter` covers OBJ and other Assimp formats). No runtime model loading out of the box. | Doc: [standard importers](https://docs.monogame.net/articles/getting_to_know/whatis/content_pipeline/CP_StdImpsProcs.html) |
| WMI via MMI | Plain .NET, works as today. | Inferred |
| Idle CPU | You own the loop (`IsFixedTimeStep`, `SuppressDraw`, inactive sleep), so you can hit any budget. You also have to write it. | From memory |
| Why runner-up | Lowest risk on RDP, lowest floor on CPU and memory. Arguably not "a game engine" (statement 42), and it's months more work to reach what Godot gives on day one. |  |

### Unity

| Question | Answer | Basis |
|---|---|---|
| Licence | Proprietary. The editor is licensed "solely for internal use" to Authorized Users, and Unity Personal is free only under $200,000 USD in the last 12 months. Runtime distribution is royalty-free for Unity 6 and earlier. Anyone who wants to build CIM City from source would have to accept Unity's terms and run its closed editor, which is a poor fit for a free MIT community tool. | Doc: [Unity Editor Software Terms](https://unity.com/legal/editor-terms-of-service/software) (updated 16 November 2026) |
| Portable folder | Not assessed, the licence disqualifies it. From memory, a Windows player is a folder with no installer. | From memory |
| RDP on a no-GPU server | Not assessed. Direct3D 11 is available, so WARP is likely to work. | From memory |
| WMI via MMI | Scripting is Mono or IL2CPP against .NET Standard 2.1 or .NET Framework 4.8, not modern .NET. MMI would have to run there, and IL2CPP adds interop risk. | Doc: [.NET profile support](https://docs.unity.com/en-us/engine/6000.6/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support) |
| Why not | Licence and runtime. Rejected. |  |

### Others looked at (from memory, not checked against current docs)

- **Flax Engine**: C# scripting, but under a source-available licence with royalties. Not open source. Rejected.
- **Evergine**: free but closed. Rejected for the same reason as Unity.
- **Raylib-cs**: zlib, but raylib is OpenGL only. It would need Mesa's software OpenGL dropped in the folder to run over RDP. Rejected.
- **Silk.NET, Veldrid**: graphics bindings, not engines. Same trade-off as MonoGame, with less built.

## Summary table

| | Godot 4 C# | Stride | MonoGame WindowsDX | Unity |
|---|---|---|---|---|
| Licence fits MIT community tool | Yes (MIT) | Yes (MIT) | Yes (Ms-PL + MIT) | No |
| Portable, standard user, no runtime install | Yes (Doc) | Probably (Test) | Yes (Inferred) | Not assessed |
| Gets a device over RDP with no GPU | Probably, via ANGLE/D3D11 (Test) | Probably, via D3D11 (Test) | Yes, D3D11 + explicit WARP (Test) | Not assessed |
| Real 3D and real 2D in one app | Yes | 3D only | Build both yourself | Yes |
| Kenney GLB/FBX/OBJ | Runtime GLB and FBX, editor OBJ | Build-time FBX/OBJ (GLB unclear) | Build-time FBX/OBJ via Assimp | Not assessed |
| MMI on the engine's .NET | .NET 8+ (export Test) | .NET 8+ | .NET 8+ | Mono, risky |
| Idle-CPU controls built in | Yes | Not found | Do it yourself | Not assessed |
| Editor on a Mac (if it matters) | Yes | No | No editor | Yes |
| Work to reach today's features | Medium | High | Highest | Medium |

## The smoke test (do this before any rewrite work)

The doubts that matter can only be settled on Windows. They are the RDP chain, the adapter name on WARP, MMI in an export, and the CPU numbers. So build a throwaway Godot project first, roughly a day's work.

**The app (`CimCitySmoke`)**

1. A Godot 4.5+ C# project targeting `net10.0`, with `Microsoft.Management.Infrastructure` 3.0.0.
2. On start, log to a file next to the exe: Godot version, `RenderingServer.GetCurrentRenderingMethod()`, `GetCurrentRenderingDriverName()`, `GetVideoAdapterName()`, `GetVideoAdapterVendor()`, and `OS.GetVideoAdapterDriverInfo()`.
3. Pick a scene from the adapter alone: if the name contains "Microsoft Basic Render", the adapter is software, so make sure the method is `gl_compatibility` (relaunch into it if Forward+ came up on WARP) and load a 2D scene. Otherwise load a 3D scene, whatever renderer came up.
   - 3D: about 200 instanced Kenney city GLBs from `tools/art/kits` (unpacked by `bake.mjs`), with 50 Kenney cars driving loops.
   - 2D: the same layout with baked Kenney sprites and 50 moving car sprites.
4. Open a `CimSession` on the local machine, run `SELECT * FROM Win32_Process`, and subscribe to `__InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_Process'`. Log counts and events.
5. Accept `--force-2d` and `--force-3d`, which relaunch with the matching `--rendering-method` / `--rendering-driver`.
6. Cap the frame rate at 30. Turn on low-processor mode when nothing moves.
7. Export for Windows x86_64, and arm64 if the owner wants it, into a zip.

**Runs**

| Run | Where | Pass when |
|---|---|---|
| A | An ordinary 4-core office PC with a GPU, standard user, unzipped to Downloads | 3D scene loads. WMI query and event both log. City in view averages under 10% CPU (ceiling 20%). Minimised under 1% (ceiling 2%). Working set under 1 GB. |
| B | The no-GPU Windows Server VM over RDP, standard user | The log records which method and driver came up first (Forward+ on D3D12 WARP, or a fallback), and whether the app had to relaunch. It ends on the 2D scene in Compatibility, not a black or missing window. WMI works. CPU in view under 20%. |
| C | Same as B with `--force-3d` | Either renders slowly or fails cleanly with a message. It must not hang or crash without a log line. |
| D | Run A's machine with `--force-2d` | 2D scene on GPU. |
| E | Both machines | No UAC prompt. Nothing written outside the folder and `%APPDATA%`. In Process Monitor, no registry keys created by the app beyond what the current desktop app's own baseline run shows (Windows and DirectX write some on every app's behalf). |

Measure CPU with `typeperf "\Process(CimCitySmoke)\% Processor Time" -si 1 -sc 120`, divided by the core count, and memory with `Working Set - Private`, for two minutes each in view and minimised.

**Decision rule**

- All pass: Godot is confirmed. Start the rewrite.
- Run B fails (no window, black window, or crash on ANGLE/WARP) and forcing `--rendering-driver opengl3_angle` from the start doesn't fix it: build the same smoke test in MonoGame WindowsDX with `UseDriverType = FastSoftware` before deciding.
- Run B's CPU is over the ceiling: try 20 fps and a lower window resolution first. If it's still over, the 2D path is too heavy on WARP in any engine, and statement 51 needs revisiting for the server case rather than the engine.
- The MMI export fails in Godot: check `data_*` for the `Runtime.Win` assets, then copy them in with an MSBuild target. This doesn't change the engine choice.

## Smoke test results so far

The test app is in `tests/engine-smoke` (Godot 4.8 stable, .NET 10, `Microsoft.Management.Infrastructure` 3.0.0). The Engine smoke workflow exports it on a GitHub Windows runner and also runs it there. The runner has no GPU, so it's a first look at the WARP path. It isn't run B: there's no RDP, the runner has 2 cores, and its CPU is a cloud VM's, so the CPU figures are indicative only. The device runs so far are in the next section.

Evidence: [Engine smoke run 49915050577](https://github.com/scotscottmca/Cim-City/actions/runs/49915050577) (first working export), [49915935610](https://github.com/scotscottmca/Cim-City/actions/runs/49915935610) and [49917316099](https://github.com/scotscottmca/Cim-City/actions/runs/49917316099) (option comparison). Logs and screenshots are in each run's `runner-logs` artifact.

What the runner showed (Windows Server, Microsoft Basic Render Driver):

- The fallback works, but not the way the docs suggest. Forward+ didn't fall back by itself: it came up on Direct3D 12 on WARP (`driver=d3d12 adapter="Microsoft Basic Render Driver"`). The app saw the software adapter and relaunched itself with `--rendering-method gl_compatibility --rendering-driver opengl3_angle`, and Compatibility then ran over ANGLE on Direct3D 11 on WARP. The 2D city drew correctly, as checked from the in-app screenshot. So the self-relaunch in the recommendation is needed, not optional.
- Forced 3D (Forward+ on D3D12 WARP) also works on the runner, at about 22 fps for 200 billboards and 50 cars. It's usable as an override, not as a default.
- WMI works from the exported app. The `Win32_Process` query took 0.2 to 1 s, and the `__InstanceCreationEvent` subscription caught the test `ping.exe`. The .NET runtime and the MMI runtime assets are bundled in the `data_CimCitySmoke_windows_x86_64` folder. There's no installer, and nothing had to be installed on the runner.
- Godot's C# export needs a `.sln` next to the project, or it quietly exports the exe without the C# part. The workflow now fails if `data_*` is missing.
- CPU, 2D on WARP at 30 fps, as a 4-core share (statement 51 target 10%, ceiling 20%):

  | Option | In view | Minimised |
  |---|---|---|
  | Every sprite drawn every frame | 28 to 39% | 37% without the pause below |
  | Buildings drawn once into a cached texture (`--cache`) | 13.5% | |
  | Half resolution only (`--half`) | 11.9% | |
  | Cached and half resolution | 6.8% | 1.0% |
  | Cached at 15 fps | 6.9% | |
  | Forced 3D | 47% | |

- Godot keeps drawing when minimised by default. Setting `RenderingServer.RenderLoopEnabled = false` and a long low-processor sleep on minimise brings it to about 1%. Statement 52 is app code, not an engine default.
- Low-processor mode didn't skip frames even with nothing moving (`--still`: same CPU as moving). The idle floor in view isn't free. Not chased further, since traffic always moves.
- Memory: 2D about 250 MB working set, forced 3D about 430 MB. Both are well inside 1 GB.
- Files: Godot always creates its `user://` folder under `%APPDATA%`, and the project setting can't move it to `%LOCALAPPDATA%` (it turns `..` into `-`). Statement 54 now allows `%APPDATA%\CimCity`, for settings only. An earlier version of this file said the folder stays empty with the shader cache off. That was wrong: ANGLE leaves 20 or more small files in `shader_cache\EGL` (#109).

The same options in two later runs on 26 December ([52018629288](https://github.com/scotscottmca/Cim-City/actions/runs/52018629288), [52022456918](https://github.com/scotscottmca/Cim-City/actions/runs/52022456918)) came out higher: 39 and 41% with every sprite drawn, 17.5 and 18.8% cached, 15.4 and 16.4% at half resolution, 9.0 and 9.4% with both. So cached and half resolution together stay under the 10% target, and either one alone is only under the ceiling.

Early reading: nothing on the runner triggers the switch to MonoGame. The 2D path fits statement 51 only with a cached static layer and a lower render resolution on WARP. That's a design constraint for the rewrite whichever engine it uses.

## Device results: WIN-48VHO3RF3R4, 26 December 2026

The machine with a GPU: Windows Server 2025, NVIDIA GeForce RTX 2060 SUPER, i7-9700K (8 logical processors), 96 GB, in a Remote Desktop session, not elevated. It isn't the ordinary 4-core office PC that test A asks for, so the CPU figures are lower than such a PC would show.

| Test | Result here | Figures |
|---|---|---|
| A (GPU, 3D) | **Pass**, after a fix to the test app | Forward+ on Vulkan on the RTX 2060 SUPER, over RDP. 200 Kenney GLB buildings and 50 GLB vehicles, loaded at runtime in about 0.1 s, at 30 fps. CPU in view 1.4% as a 4-core share, minimised 0.3%. Working set 603 MB (416 MB private). WMI query 64 ms, events arrive. |
| B (no GPU over RDP, 2D) | Not for this device | Passed on DEVLAB, below. |
| C (forced 3D, no GPU) | Not for this device | Passed on DEVLAB, below. |
| D (forced 2D on a GPU) | **Pass** | Relaunched once into Compatibility on OpenGL 3.3. CPU in view 0.9%, minimised 0.3%, working set 217 MB (118 MB private), 30 fps. |
| E (this device's half) | **Part pass** | No UAC prompt and nothing written beside the exe. Files: fixed on this renderer, open on ANGLE (#109). Registry: 12 DirectInput entries that today's app doesn't add (#110). |

How it was measured: round 1 in `docs/intent/smoke-rounds.md` with build 52018629288, then tests A and D again for 60 s in view and 60 s minimised with the fixed build 52022456918. The figures above are from the second pass, and the first pass gave the same CPU and up to 685 MB. An outside reading of the process's CPU time over 40 s agreed with the app's own: 1.3% for A and 0.7% for D. For E, HKCU was exported before and after. Process Monitor wasn't used and HKLM wasn't compared.

What it showed:

- **A Remote Desktop session can get the real GPU.** This server has no Remote Desktop Session Host role, and Godot got the RTX 2060 SUPER. So the check on the adapter, not on the session, is right (statement 47).
- **Every 3D run of the first build crashed at exit** with heap corruption (`0xC0000374`), after writing a complete summary. The cause was in the test app: the loaded GLB models were copied but never put in the scene or freed. On the same build, 0 of 6 short 3D runs crashed with them freed, and 4 of 4 with them left in. It happened on Vulkan and on Direct3D 12. The rewrite has to free every node it creates and doesn't add to the scene, and its tests have to check the exit code.
- **Godot kept a 3 to 4 MB Vulkan pipeline cache in `%APPDATA%\CimCity`.** Setting `rendering_device/pipeline_cache/enable=false` stops it. ANGLE's cache on the software path is still written (#109).
- **The DirectInput keys aren't tied to one controller-like device** (#110). A hosted runner, with none of this machine's hardware, got 6 of them too ([run 52097174315](https://github.com/scotscottmca/Cim-City/actions/runs/52097174315), 27 December). That run had no comparison with today's app.
- **A dropped Remote Desktop session doesn't stop it.** On 27 December the session disconnected in the middle of a run on this machine. The app kept its frame rate at about 30 and closed with exit code 0. Two more runs started while disconnected and did the same, without sound, because Godot found no audio device. All of that was on the GPU.

## Device results: DEVLAB, 28 December 2026

The server with no GPU: a Hyper-V virtual machine with Windows Server 2025, 6 logical processors of an i7-9700K, 23.4 GB, only the Hyper-V and Remote Desktop display adapters, in a connected Remote Desktop session, not elevated. The round in `docs/intent/smoke-rounds.md` was run once, unedited, with build 52097174315.

| Test | Result | Figures |
|---|---|---|
| B (no GPU over RDP, 2D) | **Pass** | All four runs came up on Direct3D 12 on the Basic Render Driver, restarted once into Compatibility on ANGLE and drew the 2D city. WMI query 69 to 114 ms, events arrive, exit code 0. |
| C (forced 3D, no GPU) | **Pass** | 3D drawn at 30 fps, exit code 0, but at 60.5% CPU. Flat pictures of the buildings, not real 3D models, so it's a lighter test than the city would be. |
| E (this device's half) | **Part pass** | No UAC prompt, nothing beside the exe or outside the app's folders. 20 renderer cache files in `%APPDATA%\CimCity`, which the rewrite now removes (#109). Six DirectInput registry entries that today's app doesn't add (#110), and Windows' own MuiCache name. |

CPU as a 4-core share (target 10%, ceiling 20%):

| Run | In view | Minimised | Frames per second |
|---|---|---|---|
| b1: every sprite drawn every frame | 31.1% | 0.6% | 29.7 |
| b2: buildings drawn once and kept | 15.0% | 0.5% | 29.9 |
| **b3: kept buildings and half resolution, the design for the rewrite** | **9.2%** | **0.6%** | **30.0** |
| b4: the same at 20 fps | 4.9% | 0.3% | 20.0 |
| c: forced 3D | 60.5% | 1.3% | 30.0 |

Memory: 240 to 254 MB working set in 2D, 439 MB in forced 3D.

What to know before drawing the real city:

- **Kept buildings and half resolution are needed, not optional.** With every sprite drawn it's over the ceiling.
- **Cars are drawn over the buildings.** The kept buildings are one picture with the cars on top, so cars show on roofs. That's how the test app draws, not a fault, but the real city has to hide a car behind a building and still keep the buildings.
- **The camera doesn't move in this test.** What panning and zooming cost without a GPU isn't known.
- **The figures are close to a best case:** a fast desktop processor, one run each.
- **Not tried:** an older Windows Server, and disconnecting and reconnecting the session with no GPU.

## Choosing Godot without tests B and C

*This is how it stood on 27 December. B and C passed the next day (above).*

On 27 December 2026 the owner said no server without a GPU is available now. **B, C and the other half of E stay open. They haven't passed, and nothing below replaces them.** This section says what choosing Godot before they run would risk.

**What we do know without a GPU.** GitHub's hosted runners have none, and the app works there: it comes up on the Basic Render Driver, restarts itself into the 2D renderer, draws the city, reads WMI and closes with exit code 0. Forced 3D works too, at 17 to 22 fps. In the latest short runs ([run 52097174315](https://github.com/scotscottmca/Cim-City/actions/runs/52097174315)) the design the rewrite would use took 10.7% CPU as a 4-core share, against a ceiling of 20%. A runner has no Remote Desktop session, has 2 cores, and is only ever a recent Windows Server.

**What could still go wrong**

| Risk | How likely | If it happens |
|---|---|---|
| No window, or a black one, over Remote Desktop with no GPU | Low. The software renderer works on the runner, and Remote Desktop works on the GPU machine. The two together are untested. | The one result that can force the switch to MonoGame. Starting directly in the 2D renderer is tried first. |
| The app doesn't recognise the adapter as software and draws 3D | Low. It looks for "Basic Render" in the name, and a session could report another. | Slow, not broken: forced 3D took about 46% CPU on the runner. Fixed in a line or two, and the user can override it. |
| 2D goes over 20% CPU, because Remote Desktop also has to encode what the app draws | Unknown. The runner leaves about 9 points of room, and none of its figures include Remote Desktop. | 20 fps, or a lower resolution. MonoGame would draw on the same software renderer, so switching isn't the fix. |
| It fails on an older Windows Server | Unknown. Only Server 2025 has been tried. | A minimum version, or a setting for that version. |
| Something breaks when a session disconnects and reconnects with no GPU | Unknown. It's fine on the GPU machine. | A fix in the app, most likely. |
| Forced 3D hangs or crashes (test C) | Low. It works on the runner. | Turn the override off on a software adapter. It doesn't affect the engine choice. |

**What a late switch would cost.** It depends on how much is drawn by then.

- **Carries over to MonoGame:** reading WMI, the city layout, search, settings, the log, the Kenney models and the baked 2D pictures, as long as they stay in plain C# with no Godot in it. The test plan already asks for that.
- **Would be written again:** the 3D and 2D scenes, camera, picking, panels, interiors, traffic and the taxi tour, and the GdUnit4Net tests. MonoGame has no 3D scene, UI or picking of its own, so this is also where it costs most.

So a switch is cheap after the app skeleton (#80), and gets dearer with each issue that draws something (#83 to #86).

**Recommended, and accepted by the owner on 27 December 2026: start on Godot, with a limit.** The likely failures have fixes inside Godot, and the one that doesn't is unlikely on what the runner shows. To keep a surprise cheap:

1. Do the skeleton (#80) and the renderer switch (#81) first, and keep everything that isn't drawing free of Godot.
2. Run B before the drawing work starts (#83 onwards). #81 can't close without it anyway: its "done when" asks for a Remote Desktop session to a server with no GPU.
3. If B is still open at that point, #83 waits. Only the owner can lift that.

**How to close the gap without another server.** WIN-48VHO3RF3R4 already runs Hyper-V. A Windows Server virtual machine on it, with no GPU passed through and reached over Remote Desktop, is what test B asks for. It needs an administrator to create it, and a Windows Server evaluation image. Its CPU figures would come from a fast desktop processor, so give it 4 virtual processors and read them as a best case. A small cloud VM without a GPU would do as well. The round itself is one script (`docs/intent/smoke-rounds.md`).

**Where the decision stands: Godot, and the condition on #83 is met.** A, B, C and D pass. E passes in part on both devices: what's left is the DirectInput registry entries (#110). They don't trigger the switch to MonoGame.

## What this decision doesn't settle

- Whether the 2D city is drawn from Kenney 2D kits or from 3D models baked top-down (statement 46 allows both). `tools/art/bake.mjs` already does the second.
- The usage ping (57 to 59), save and load (16), and the Services desk dialogs (48). These are app code and are the same in any engine.
- Whether "on a game engine" (42) would still be met by MonoGame if the fallback is needed. That's the owner's call.
