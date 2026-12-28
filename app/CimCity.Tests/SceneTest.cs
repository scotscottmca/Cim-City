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
    public void PutTheReaderBack() => Main.Reader = Wmi.Reader;

    // A made-up device, for what this one may not have: a denied namespace, a failed one and a denied class.
    static readonly Reader Fake = new(
        (ns, _) => ns == "root" ? ["good", "locked", "broken"] : [],
        (ns, _) => ns switch
        {
            @"root\locked" => throw new UnauthorizedAccessException("no entry"),
            @"root\broken" => throw new InvalidOperationException("the planned reason"),
            _ => ["Denied", "Failed", "Fine"]
        },
        (_, name, _) =>
        {
            if (name == "Denied") throw new UnauthorizedAccessException("not for you");
            if (name == "Failed") throw new InvalidOperationException("the provider said no");
        });

    // Loads the scene and waits until the heading says something other than that it's reading.
    async Task<(string heading, List<TreeItem> towns)> Open(int seconds = 90)
    {
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        var heading = _runner.Scene().GetNode<Label>("%Heading");
        for (int i = 0; i < seconds * 10 && (heading.Text == "" || heading.Text.StartsWith("Reading")); i++) await _runner.AwaitMillis(100);
        return (heading.Text, List.GetRoot().GetChildren().ToList());
    }

    Tree List => _runner!.Scene().GetNode<Tree>("%Region");

    [TestCase]
    public async Task TheWindowListsEveryNamespaceAndItsClasses()
    {
        var (heading, towns) = await Open();
        var want = await Region.Read(Wmi.Reader, _ => { }, TimeSpan.FromSeconds(60), CancellationToken.None);
        AssertThat(want.Count).IsGreater(20);
        AssertThat(string.Join("\n", towns.Select(t => $"{t.GetText(0)} {t.GetChildCount()}")))
            .IsEqual(string.Join("\n", want.Select(t => $"{t.Path} {t.Classes.Count}")));
        AssertThat(heading.StartsWith($"{want.Sum(t => t.Classes.Count):N0} classes in {want.Count:N0} namespaces")).IsTrue();
        var cimv2 = towns.Single(t => t.GetText(0).Equals(@"root\cimv2", StringComparison.OrdinalIgnoreCase));
        AssertThat(cimv2.GetChildren().Any(c => c.GetText(0) == "Win32_Process")).IsTrue();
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
    public async Task WhatCannotBeReadIsMarkedWithTheFullReasonOnHover()
    {
        Main.Reader = Fake;
        var (heading, towns) = await Open(10);
        AssertThat(heading).IsEqual("6 classes in 4 namespaces. 1 fenced off, 1 under roadworks.");
        AssertThat(string.Join("\n", towns.Select(t => $"{t.GetText(0)} | {t.GetText(1)} | {t.GetTooltipText(1)}"))).IsEqual(string.Join("\n",
            "root | 3 classes | ",
            @"root\broken | Roadworks. Couldn't read: an error | the planned reason",
            @"root\good | 3 classes | ",
            @"root\locked | Fenced off: you don't have permission | no entry"));
    }

    [TestCase]
    public async Task OpeningAClassSaysWhetherItCanBeRead()
    {
        Main.Reader = Fake;
        var (_, towns) = await Open(10);
        var good = towns.Single(t => t.GetText(0) == @"root\good");
        good.Collapsed = false;
        foreach (var c in good.GetChildren())
        {
            c.Select(0);
            List.EmitSignal(Tree.SignalName.ItemActivated);   // what a double-click or Enter sends
            for (int i = 0; i < 50 && (c.GetText(1) is "" or "Reading..."); i++) await _runner!.AwaitMillis(100);
        }
        AssertThat(string.Join("\n", good.GetChildren().Select(c => $"{c.GetText(0)} | {c.GetText(1)} | {c.GetTooltipText(1)}"))).IsEqual(string.Join("\n",
            "Denied | Fenced off: you don't have permission | not for you",
            "Failed | Roadworks. Couldn't read: an error | the provider said no",
            "Fine | Can be read | "));
    }

    [TestCase]
    public async Task TheWindowStaysResponsiveWhileItReads()
    {
        using var go = new ManualResetEventSlim();
        Main.Reader = Fake with { Namespaces = (_, _) => [], Classes = (_, _) => { go.Wait(20000); return ["Win32_Late"]; } };
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        await _runner.AwaitMillis(500);   // frames go by while the read is still held
        var heading = _runner.Scene().GetNode<Label>("%Heading");
        AssertThat(heading.Text).IsEqual("Reading this device's namespaces...");
        go.Set();
        for (int i = 0; i < 50 && heading.Text.StartsWith("Reading"); i++) await _runner.AwaitMillis(100);
        AssertThat(heading.Text).IsEqual("1 class in 1 namespace");
    }
}
