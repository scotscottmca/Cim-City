// The app's own Main.tscn, run by GdUnit4Net's scene runner in the Godot editor program, with a window.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

[TestSuite]
[RequireGodotRuntime]
public class SceneTest
{
    ISceneRunner? _runner;

    static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    [AfterTest]
    public void PutTheReaderBack() => Main.Read = Wmi.ClassNames;

    // Loads the scene and waits until the heading says something other than that it's reading.
    async Task<(string heading, ItemList list)> Open(int seconds = 60)
    {
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        var heading = _runner.Scene().GetNode<Label>("%Heading");
        for (int i = 0; i < seconds * 10 && (heading.Text == "" || heading.Text.StartsWith("Reading")); i++) await _runner.AwaitMillis(100);
        return (heading.Text, _runner.Scene().GetNode<ItemList>("%Classes"));
    }

    static IEnumerable<string> Items(ItemList list) => Enumerable.Range(0, list.ItemCount).Select(list.GetItemText);

    [TestCase]
    public async Task TheWindowListsTheClassesOfCimv2()
    {
        var (heading, list) = await Open();
        var want = Wmi.ClassNames(@"root\cimv2", CancellationToken.None);
        AssertThat(want.Count).IsGreater(500);
        AssertThat(Items(list).SequenceEqual(want)).IsTrue();
        AssertThat(heading).IsEqual($@"{want.Count:N0} classes in root\cimv2");
    }

    [TestCase]
    public async Task TheListIsDrawn()
    {
        await Open();
        await _runner!.AwaitMillis(500);
        var img = _runner.Scene().GetViewport().GetTexture().GetImage();
        Directory.CreateDirectory(Path.Combine(Here(), "out"));
        img.SavePng(Path.Combine(Here(), "out", "list.png"));
        var colours = new HashSet<Color>();
        for (int y = 0; y < img.GetHeight(); y += 2) for (int x = 0; x < img.GetWidth(); x += 2) colours.Add(img.GetPixel(x, y));
        AssertThat(colours.Count).IsGreater(20);
    }

    [TestCase]
    public async Task AFailedReadSaysWhyAndShowsNoClasses()
    {
        Main.Read = (_, _) => throw new InvalidOperationException("the planned reason");
        var (heading, list) = await Open(10);
        AssertThat(heading).IsEqual(@"Couldn't read root\cimv2: the planned reason");
        AssertThat(list.ItemCount).IsEqual(0);
    }

    [TestCase]
    public async Task TheWindowStaysResponsiveWhileItReads()
    {
        using var go = new ManualResetEventSlim();
        Main.Read = (_, _) => { go.Wait(20000); return new[] { "Win32_Late" }; };
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        await _runner.AwaitMillis(500);   // frames go by while the read is still held
        var heading = _runner.Scene().GetNode<Label>("%Heading");
        AssertThat(heading.Text).IsEqual(@"Reading root\cimv2...");
        go.Set();
        for (int i = 0; i < 50 && heading.Text.StartsWith("Reading"); i++) await _runner.AwaitMillis(100);
        AssertThat(heading.Text).IsEqual(@"1 class in root\cimv2");
    }
}
