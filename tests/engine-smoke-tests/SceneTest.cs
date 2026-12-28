// The smoke app's own Main.tscn, run by GdUnit4Net's scene runner in the Godot editor program, with a window.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;
using Env = System.Environment;

[TestSuite]
[RequireGodotRuntime]
public class SceneTest
{
    static readonly bool Want3D = Env.GetEnvironmentVariable("SMOKE_3D") == "1";
    ISceneRunner _runner;
    Main _main;

    static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file);

    [BeforeTest]
    public async Task Load()
    {
        Main.ArtDir = Path.Combine(Here(), "..", "..", "web", "brand", "art");
        Main.ExtraArgs = Want3D ? new[] { "--force-3d" } : Array.Empty<string>();
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        _main = (Main)_runner.Scene();
        await _runner.AwaitMillis(1500);
    }

    [TestCase]
    public void TheSceneFitsTheAdapter()
    {
        var adapter = RenderingServer.GetVideoAdapterName();
        GD.Print($"scene={_main.SceneKind} method={RenderingServer.GetCurrentRenderingMethod()} driver={RenderingServer.GetCurrentRenderingDriverName()} adapter={adapter} display={DisplayServer.GetName()}");
        AssertThat(_main.SceneKind).IsEqual(Want3D || !Parts.IsSoftware(adapter) ? "3D" : "2D");
    }

    [TestCase]
    public void TheCityIsDrawn()
    {
        var img = _main.GetViewport().GetTexture().GetImage();
        Directory.CreateDirectory(Path.Combine(Here(), "out"));
        img.SavePng(Path.Combine(Here(), "out", Want3D ? "scene-3d.png" : "scene-2d.png"));
        var colours = new HashSet<Color>();
        for (int y = 0; y < img.GetHeight(); y += 8) for (int x = 0; x < img.GetWidth(); x += 8) colours.Add(img.GetPixel(x, y));
        AssertThat(colours.Count).IsGreater(20);
    }

    [TestCase]
    public async Task AClickSelectsTheBuildingUnderIt()
    {
        var centre = _main.GetViewport().GetVisibleRect().GetCenter();
        var (name, at) = _main.Buildings.MinBy(b => b.at.DistanceTo(centre));
        await Click(at);
        AssertThat(_main.Clicks).IsEqual(1);
        AssertThat(_main.Selected).IsEqual(name);
    }

    [TestCase]
    public async Task AClickOnEmptyGroundSelectsNothing()
    {
        await Click(new Vector2(3, 3));
        AssertThat(_main.Clicks).IsEqual(1);   // the control: the click did arrive
        AssertThat(_main.Selected).IsNull();
    }

    async Task Click(Vector2 at)
    {
        _runner.SimulateMouseMove(at);
        await _runner.AwaitInputProcessed();
        _runner.SimulateMouseButtonPressed(MouseButton.Left);
        await _runner.AwaitInputProcessed();
    }

    // Only with SMOKE_CRASH_AT_EXIT=1: every test passes, then Godot dies while it closes. The run has to fail.
    [TestCase]
    public void PlantACrashAtExit()
    {
        if (Env.GetEnvironmentVariable("SMOKE_CRASH_AT_EXIT") == "1") ((SceneTree)Engine.GetMainLoop()).Root.AddChild(new Bomb());
    }
}
