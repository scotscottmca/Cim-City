---
description: "Godot 4.8 and C# notes for the rewrite in app/: traps that compile and then go wrong, and how to avoid them."
---

# Godot notes for the rewrite

Read this before changing anything in `app/`. It holds only what's easy to get wrong and what this project's own docs don't say elsewhere. What was measured on our devices is in `docs/intent/engine-choice.md`, and how to test is in `docs/test-plan.md`.

Each note says how far to trust it:

- **Docs:** checked against Godot's documentation on 29 December 2026.
- **Reported:** seen by another project, not tried here. Confirm it before building on it.
- **Seen here:** it happened in `app/`, and the fix is in.
- **No label:** ordinary good practice, or how our own code already works.

When a note turns out wrong, or a new trap costs time, change this file in the same pull request.

## Drawing the city

- **Draw repeated models with `MultiMesh`, one for each model in each area.** One `MultiMesh` for the whole city is drawn in full whenever any of it is in view, because Godot can't skip single instances. Split by district, so that districts out of view cost nothing. (Docs: [MultiMesh](https://docs.godotengine.org/en/stable/tutorials/performance/using_multimesh.html), [mesh LOD](https://docs.godotengine.org/en/stable/tutorials/3d/mesh_lod.html))
- **Check that a model really gets simpler from far away.** `GenerateLods` keeps every edge where the colour changes, so for models painted from a palette it can make no simpler version at all, without an error. 3D without a graphics card then took 4.3 s a frame for the whole city, against 0.34 s with versions of our own (`CityView.Levels`). (Seen here)
- **Give levels of detail for a `MultiMesh` in world units.** Godot picks the level from the node's scale and leaves out the scale of each instance. (Engine source: `lod_model_scale`)
- **Set `VisibleInstanceCount` to 0 on a new `MultiMesh` before counting it up.** It starts at -1, which means all of them, so the first `++` gives 0 and the first instance goes to index -1. (Seen here)
- **Keep texture coordinates just under 1.** With repeat on, exactly 1 wraps to 0, and flat leaves showed the wrong picture. (Seen here)
- **Give each 2D sprite of a sheet a layer of its own, in a `Texture2DArray`.** In one big picture, the smaller copies (mipmaps) mix a sprite with the next one, and faint lines show between tiles when zoomed out. (Seen here, #84)
- **Give what moves a `MultiMesh` that stays,** and change its transforms and `VisibleInstanceCount`. A new one every frame leaves the old ones for .NET to clean up, and those can outlive the engine at exit. (How `CityView.Move` works)
- **In a `canvas_item` shader, multiply `COLOR`, don't set it.** What it holds at first has the node's `Modulate` in it, so `COLOR = texture(...)` throws that away without a word. A `CanvasModulate` works either way. (Seen on 4.8: the cars stayed bright at night)
- **Draw what moves over the 2D map, not in it.** The city is a picture of its own, and drawing it takes the processor a large part of a second without a graphics card. `CityView.Traffic.cs` has a `Node2D` under the control, with the same measures as in the picture, for everything that moves. A light or a tint for the 2D map has to go on that node too. (Seen here, #88)
- **On a software adapter, use the Compatibility renderer for 3D too.** Forward+ took 577 ms a frame there against 264, and on Windows on Arm it crashed with `0xC0000409` or `0xC0000005` once the city was drawn. The fault is in shader code that Windows' `d3d10warp.dll` generates, and turning off shadows, antialiasing, LOD, ambient light or textures didn't avoid it. (Seen here, #81)
- **The Compatibility renderer needs a much weaker sun.** It adds a light with shadows to the finished picture, so `LightEnergy` 0.14 looks there like 0.75 does in Forward+. (Seen here, #81)
- **Fade a model with `GeometryInstance3D.Transparency` in Forward+ only.** The Compatibility renderer draws it solid. Going into a house has no animation on a software adapter, so nothing there depends on it. (Docs)
- **To draw over the whole city in 3D, draw it nearer.** Put it in a node that's scaled about the camera (`eye * (1 - .3)`, scale .3): it looks the same size in the same place, and nothing of the city is in front of it. A dark sheet between the two dims only the city. That's how the underground view works, and it needs no second camera or `NoDepthTest`, which also loses the order within what's drawn. (Seen here, #87)
- **Build a `MultiMesh` at run time, not in a saved scene.** One made from a GLB's mesh can lose the mesh when the scene is packed and saved. (Reported)
- **Dim with a lighter colour in the Compatibility renderer.** It multiplies colours as they look on screen, and Forward+ multiplies them as light. An instance colour of 0.1 is a readable dark product in Forward+ and plain black in Compatibility, so `CityView.Shop.cs` has a number for each. (Seen here, #85) A see-through dark sheet over the city is the same: it needs alpha .93 in Forward+ to look like .72 in Compatibility (#87).
- **Look at a model from inside before using it as a room.** A wall in a kit can have one side only, and is then invisible from the other. (Seen here, #85)
- **Click on boxes, not on meshes.** Give each building a box collision shape from its bounds. A shape made from the full mesh is the slowest kind, and works only on static bodies. (Docs: [3D collision shapes](https://docs.godotengine.org/en/stable/tutorials/physics/collision_shapes_3d.html))
- **A mesh built in code needs normals,** from `GenerateNormals()` for example, or it doesn't take shadows. If a face is missing, fix the order of its corners. Don't turn culling off to hide it. (Reported)
- **Never set `Owner` on the nodes inside a GLB** if a script saves a scene. That writes every mesh into the `.tscn` as text. Nodes the script adds itself do need `Owner`, or they're silently left out. (Reported)

## C#

- **Every redraw draws the whole window, and without a graphics card that's the processor's work.** A picture of the city takes about 80 ms of processor time on a CI runner. Something that moves by itself goes through `CityView.Move`, which spaces its pictures out (`Pace.cs`). An animated shader, particles or a blinking light keep low processor mode awake, and redraw at the full rate.
- **A `Camera2D` redraws the window in every frame**, also when nothing has moved: it sets the view's transform again each time. Set `CanvasTransform` of the viewport instead. `Engine.GetFramesDrawn()` counts the frames that were really drawn, and `InTheBackgroundNothingIsDrawnOrRead` holds it still.
- **Moving or showing a light wakes the renderer too,** even one inside a viewport that isn't drawn. `CityView.Light` changes the lights of the emergency vehicles only for a picture that's drawn anyway.
- **Reading `Win32_PerfFormattedData_*` seems to start a service,** the WMI Performance Adapter, for two minutes: Windows' log had it starting around the time of each read. `Looks.cs` reads the thermal counters through PDH.
- **A collection while .NET frees Godot's objects can crash the app,** with `0xC0000005` in `GodotObject.Finalize`, or with "Godot Object not registered" or "Disposable not registered". Godot's C# code hands over the address of an object that the collection may move ([godotengine/godot#123707](https://github.com/godotengine/godot/issues/123707), open on 2 January 2027). `Cleanup.cs` makes Godot's thread wait for .NET's cleanup after each collection, for 100 ms at most, and allows no collection while the app closes. In a stress project with none of our code, 11 of 72 runs without either guard, with other threads busy, crashed while closing, and 0 of 60 with them. CI also had it once in the middle of a run. That never happened here, so the first guard isn't proven: another project went from 5 failures in 240 runs to 0 in 288 with it. Take `Cleanup.cs` out when Godot has fixed it. (Seen here)
- **Touch the scene tree only from Godot's thread.** The compiler doesn't catch it. A background thread can build nodes that aren't in the tree yet, then hand them over with `CallDeferred`. (Docs: [thread-safe APIs](https://docs.godotengine.org/en/stable/tutorials/performance/thread_safe_apis.html))
- **After every `await`, check that the window or node still exists.** `Main.cs` does it with `_stop.IsCancellationRequested`.
- **Disconnect two kinds of signal handler yourself,** in `_ExitTree`, when the sender outlives the receiver: a lambda that captures a variable, and any handler added with `+=` to a signal we declared. Keep the lambda in a field so that `-=` can find it. Godot disconnects the rest. (Docs: [C# signals](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_signals.html))
- **Don't pass strings to Godot in code that runs every frame.** Each one is converted to a `StringName` or `NodePath`. Use the generated `SignalName`, `MethodName` and `PropertyName`, and look nodes up once, in `_Ready`. (Docs: [C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html))
- **Ask Windows for the time, not `DateTime.Now`.** .NET keeps the time zone that it started in, so a change of time zone while the app is open goes unnoticed. `Main.WindowsClock` calls `GetLocalTime`. (.NET's docs on `TimeZoneInfo.ClearCachedData`, #144)
- **Don't use a static field of `Main` in a test without Godot.** Its other static fields ask Godot for the command line, and outside the engine that ends the whole run with `0xC0000005`. Calling one of its static methods is fine. (Seen here, #143)
- **Use `List` and `Dictionary` from .NET** for our own data. `Godot.Collections` is only for data that Godot itself needs.
- **One Godot class in each file, with the same name as the file, and `partial`.** Otherwise Godot may not connect the script, or may fail when it reloads. (Reported)
- **Look up C# names, don't guess them.** Most examples are GDScript, and enum names in C# often differ.

## Windows and dialogs

- **Set `exclusive = false` on a dialog,** as `Main.tscn` does for Settings. Godot's dialogs are exclusive by default, and while one is open the main window ignores everything, closing it included. (Seen here, #81)

- **Godot asks DirectInput for controllers at start, and Windows then writes registry keys for every device that looks like one.** No setting turns that off. Godot's copy of SDL reads the hint `SDL_JOYSTICK_DIRECTINPUT` from the process's environment, but our C# starts after Godot's window, which is too late. A native extension is loaded early enough, and `app/CimCity/no-controllers` is one that does nothing else. An export template built with `sdl=no` would do it too, but then we'd build all of Godot ourselves for every version. Look at this again with each new version of Godot: `app/check-app.ps1` fails when keys are added. (Read in Godot 4.8's source and seen here, #110)
- **A native extension is missing without a word.** Godot goes on when the DLL in a `.gdextension` file isn't there. The export step stops when it isn't beside the exe. (Seen here, #110)

## Changed in recent versions

Older examples get these wrong. (Docs: upgrading to [4.7](https://docs.godotengine.org/en/stable/tutorials/migrating/upgrading_to_godot_4.7.html) and [4.8](https://docs.godotengine.org/en/stable/tutorials/migrating/upgrading_to_godot_4.8.html))

- **4.8: Alt+Enter switches to full screen by itself.** Don't write our own. To turn it off, set `display/window/size/enable_toggle_fullscreen_shortcut` to false.
- **4.8 needs .NET 10.**
- **4.7: lines drawn in 2D are thinner,** because Godot no longer adds a soft edge. This matters for tram and metro lines on the 2D map.
- **4.7: mouse and keyboard events no longer come from device `0`.** Check the type of the event instead.

## Building and running

- **Use .NET runtime 10.0.16 or later for the Godot editor.** Before that, the editor can crash or hang after it reloads our C#. If you can't update, set `DOTNET_ThreadPool_ThreadsToKeepAlive=-1` for the editor. This is about the editor, not the exported app. (Reported: [dotnet/runtime issue 135441](https://github.com/dotnet/runtime/issues/135441). The [fix for .NET 10](https://github.com/dotnet/runtime/pull/136481) is merged for 10.0.16.)
- **If the first `--import` of a fresh checkout crashes as it closes, run it again.** The files it wrote were complete. (Reported on 4.7)
- **Don't print thousands of lines with `GD.Print`** while the editor is open. It can hang the editor. (Reported)
- **Repeat start-up settings in `app/CimCity.Tests/project.godot`.** The tests run as a project of their own, so what Godot reads at start doesn't come from the app's `project.godot`. Without `run/max_fps` and `run/low_processor_mode`, the 3D scene tests drew non-stop and ran out of time on a machine with no graphics card. (Seen here, #81)
- **Redirect the output of a program that a test starts.** It writes to Godot's own output otherwise, where the test adapter fails on an empty line and then kills Godot. That looks like a crash: "exited with exit code -1". (Seen here, #89)
- **Look at the picture.** Passing tests don't show clipped text, an overlap or a wrong colour. After a change that can be seen, open the PNG that `SceneTest` saves in `app/CimCity.Tests/out`, and add one for the new state if there isn't one.

## Models

- **Record each model's size in metres** when it's added (#103). It's what a Blender model beside it has to match (#104).
- **Before adding a field to `Model`, look for its name in both lists of models.** `art/models.json` here and the licensed one are read into the same record, and a field in one can mean something else in the other. `file` was taken: Kenney's list has the kit's file name there, and every free build failed. Run the tests without the licensed models as well. (Seen here, #85)
- **For our own models (#104), Blender can run a script with no window:** `blender -b -P <script>.py`, ending in `bpy.ops.export_scene.gltf`. That's a way for CI to check that a script gives the same model again. (Reported)

## Tools we looked at

Looked at on 29 December 2026, by reading their source. None is installed, and the notes above are what was worth keeping.

- **[Claude Code Game Studios](https://github.com/donchitos/claude-code-game-studios):** no. It brings its own process, which clashes with ours.
- **[Godogen](https://github.com/htdt/godogen):** no. Its asset generator makes AI art, which statement 49 of `docs/intent/INTENT.md` rules out.
- **[Godot-MCP](https://github.com/IvanMurzak/Godot-MCP):** not now. It compiles into the app, and it can't take a screenshot of the running game. Look again if [its issue 584](https://github.com/IvanMurzak/Godot-MCP/issues/584) is done, and then only in a throwaway worktree, with its local server and a token.
