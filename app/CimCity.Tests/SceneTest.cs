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

    string _dir = "";
    readonly List<string> _restarts = new();
    static string Method => RenderingServer.GetCurrentRenderingMethod();

    // The suite runs once in each renderer. In the 3D one the choice is 3D, or the app would restart on a runner with no GPU.
    [BeforeTest]
    public void UseItsOwnSettings()
    {
        _dir = Directory.CreateTempSubdirectory("cimcity-test-").FullName;
        Main.Settings = new Settings(_dir);
        if (Method != "gl_compatibility") Main.Settings.Save(Choice.ThreeD);
        _restarts.Clear();
        Main.Restart = (_, args) => { _restarts.Add(string.Join(" ", args)); return true; };
    }

    [AfterTest]
    public void PutTheReaderBack()
    {
        Main.Reader = Wmi.Reader;
        Main.MachineId = Main.ReadMachineId;
        Directory.Delete(_dir, true);
    }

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

    // The log gets the plan's fingerprint, and never the machine ID.
    [TestCase]
    public async Task TheCityIsLaidOutForThisDevice()
    {
        const string id = "0f8fad5b-d9cb-469f-a165-70867728950e";
        Main.Reader = Fake;
        Main.MachineId = () => id;
        await Open(10);
        var main = (Main)_runner!.Scene();
        for (var i = 0; i < 100 && main.City == null; i++) await _runner.AwaitMillis(100);
        AssertThat(string.Join(" ", main.City!.Settlements.Select(s => s.Town.Path))).IsEqual("root root\\broken root\\good root\\locked");
        AssertThat(main.City.Fingerprint()).IsEqual(CityMap.Lay(main.City.Settlements.Select(s => s.Town).ToList(), Dice.Device(id)).Fingerprint());
        var log = File.ReadAllText(Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "CimCity", "app.log"));
        AssertThat(log.Contains(main.City.Fingerprint())).IsTrue();
        AssertThat(log.Contains(id, StringComparison.OrdinalIgnoreCase)).IsFalse();
    }

    [TestCase]
    public async Task TheListIsDrawn()
    {
        await Open();
        await _runner!.AwaitMillis(500);
        var img = _runner.Scene().GetViewport().GetTexture().GetImage();
        Directory.CreateDirectory(Path.Combine(Here(), "out"));
        img.SavePng(Path.Combine(Here(), "out", $"list-{Method}.png"));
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

    [TestCase]
    public async Task ItSaysHowItDraws()
    {
        Main.Reader = Fake;
        await Open(10);
        var how = _runner!.Scene().GetNode<Label>("%Drawing").Text;
        AssertThat(how.StartsWith(Method == "gl_compatibility" ? "2D (automatic)" : "3D (chosen in Settings)")).IsTrue();
        AssertThat(how.Contains(RenderingServer.GetVideoAdapterName())).IsTrue();
        AssertThat(_restarts.Count).IsEqual(0);
    }

    // On a software adapter in the 3D renderer the app starts again in 2D, and this copy reads nothing.
    [TestCase]
    public async Task LeftToItselfItFitsTheAdapter()
    {
        var reads = 0;
        Main.Reader = Fake with { Classes = (_, _) => { Interlocked.Increment(ref reads); return []; } };
        Main.Settings.Save(Choice.Automatic);
        var restart = Method != "gl_compatibility" && Drawing.IsSoftware(RenderingServer.GetVideoAdapterName());
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        await _runner.AwaitMillis(1000);
        AssertThat(string.Join("|", _restarts)).IsEqual(restart ? "--rendering-method gl_compatibility --rendering-driver opengl3_angle -- --restarted" : "");
        AssertThat(reads > 0).IsEqual(!restart);
    }

    // Opens Settings, and picks the entry at this place in the list as a user would.
    async Task<(ConfirmationDialog dialog, OptionButton view, Label hint)> PickInSettings(int index)
    {
        Main.Reader = Fake;
        await Open(10);
        var scene = _runner!.Scene();
        scene.GetNode<Button>("%Settings").EmitSignal(BaseButton.SignalName.Pressed);
        await _runner.AwaitMillis(200);
        var dialog = scene.GetNode<ConfirmationDialog>("%SettingsDialog");
        AssertThat(dialog.Visible).IsTrue();
        AssertThat(dialog.Exclusive).IsFalse();   // or the app can't be closed while Settings is open
        AssertThat(dialog.GetOkButton().Disabled).IsTrue();   // nothing is changed yet
        var view = scene.GetNode<OptionButton>("%View");
        AssertThat(string.Join("|", Enumerable.Range(0, view.ItemCount).Select(view.GetItemText))).IsEqual("Automatic|3D|2D");
        view.Select(index);
        view.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        return (dialog, view, scene.GetNode<Label>("%Hint"));
    }

    [TestCase]
    public async Task SettingsKeepTheChoiceAndRestart()
    {
        var other = Method == "gl_compatibility" ? 1 : 2;
        var (dialog, _, _) = await PickInSettings(other);
        AssertThat(dialog.GetOkButton().Disabled).IsFalse();
        AssertThat(_restarts.Count).IsEqual(0);
        dialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
        AssertThat(new Settings(_dir).Choice == (Choice)other).IsTrue();
        AssertThat(_restarts.Count == 1 && _restarts[0] == "").IsTrue();   // a plain start: the new copy decides
    }

    [TestCase]
    public async Task ChoosingThreeDWithoutAGraphicsCardSaysItIsSlow()
    {
        var (_, view, hint) = await PickInSettings(1);
        AssertThat(hint.Text.Contains("slow")).IsEqual(Drawing.IsSoftware(RenderingServer.GetVideoAdapterName()));
        view.Select(2);
        view.EmitSignal(OptionButton.SignalName.ItemSelected, 2);
        AssertThat(hint.Text.Contains("slow")).IsFalse();
    }

    // Here a file stands where the settings folder should go.
    [TestCase]
    public async Task SettingsThatCannotBeSavedSayWhyAndDoNotRestart()
    {
        var (dialog, _, hint) = await PickInSettings(2);
        var taken = Path.Combine(_dir, "taken");
        File.WriteAllText(taken, "");
        Main.Settings = new Settings(taken);
        dialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
        AssertThat(hint.Text.StartsWith("Couldn't save")).IsTrue();
        AssertThat(dialog.Visible).IsTrue();
        AssertThat(_restarts.Count).IsEqual(0);
    }
}
