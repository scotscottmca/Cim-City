// Construction for everything new (#89, statement 23).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    // A device with processes, and with a class list that the tests add to. With fewer classes the city's own buildings take every spare plot.
    static readonly List<string> _classes = [];
    static int _things;
    static readonly Reader Growing = new(
        (ns, _) => ns == "root" ? ["cimv2"] : [],
        (ns, _) => { lock (_classes) return ns == "root" ? ["Alone"] : [.. _classes.Order(StringComparer.OrdinalIgnoreCase)]; },   // sorted, as Wmi.ClassNames gives them
        (_, _, _) => { },
        (_, name, _, _) => name switch { "Win32_Process" => 60, "Win32_Thing3" => _things, _ => 2 })
    {
        Residents = (_, name, _, _) => [.. Enumerable.Range(1, 2).Select(n => new Resident([("Name", $"{name} {n}")], ["Name"]))]
    };

    static List<Proc> Running(params string[] names) => [.. names.Select((n, i) => new Proc(100 + i, n, new DateTime(2027, 1, 1), 1, 1))];

    async Task<(Main main, CityView city)> OpenGrowing(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        _things = 3;
        lock (_classes) { _classes.Clear(); _classes.AddRange(Enumerable.Range(0, 150).Select(n => "Win32_Thing" + n).Append("Win32_Process")); }
        Main.Lists = TimeSpan.FromMilliseconds(100);
        var opened = await OpenCityOf(Growing);
        Main.Lists = TimeSpan.FromSeconds(3);
        return opened;
    }

    async Task Wait(Func<bool> done, int seconds) { for (var i = 0; i < seconds * 20 && !done(); i++) await _runner!.AwaitMillis(50); }

    string SignAt(CityView city, Building b)
    {
        city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(b.At.X, b.At.Y), .05f) });
        var sign = _runner!.Scene().GetNode<Control>("%Sign");
        return sign.Visible ? sign.GetNode<Label>("Text").Text : "";
    }

    // "Done when" of #89: a process starts, and its building has a site within a few seconds.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AProcessThatStartsGetsABuildingSite(string choice)
    {
        var all = Running("a.exe", "b.exe");
        Main.Processes = () => all;
        var (main, city) = await OpenGrowing(choice);
        var b = main.City!.Of(@"root\cimv2", "Win32_Process")!;
        city.Look(new Vector2(b.At.X, b.At.Y), 9);
        await _runner!.AwaitMillis(2500);
        AssertThat(main.Sites!.All.Count).IsEqual(0);   // what ran already isn't new
        all = [.. all, .. Enumerable.Range(0, 200).Select(n => new Proc(500 + n, n < 2 ? "notepad.exe" : $"tool{n % 7}.exe", new DateTime(2027, 1, 2), 0, 0))];
        var time = Stopwatch.StartNew();
        await Wait(() => city.Moving > 0, 10);
        AssertThat(time.Elapsed.TotalSeconds).IsLess(3);
        AssertThat(main.Sites.All.Count).IsEqual(1);
        await _runner.AwaitMillis(300);
        AssertThat(city.SiteSigns.Single().Text).StartsWith("200 new: ");
        AssertThat(SignAt(city, b)).Contains("Under construction. 200 new: ");
        city._GuiInput(new InputEventMouseMotion { Position = new Vector2(2, 2) });
        ShotOfAll($"site-opens-{choice}");
        await Wait(() => main.Sites.All is [{ AtWork: true }], 40);
        AssertThat(main.Sites.All[0].AtWork).IsTrue();
        await _runner.AwaitMillis(4000);   // the scaffold goes up a lift at a time
        ShotOfAll($"site-{choice}");
        // Nothing more came, so the crew is gone after a while.
        await Wait(() => city.Moving == 0, 60);
        AssertThat(city.Moving).IsEqual(0);
        AssertThat(city.SiteSigns.Any()).IsFalse();
    }

    // The city grows by a class: a site on an empty plot, and then a building that's in the list and the search, is counted and can be entered.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AClassThatIsNewGetsABuilding(string choice)
    {
        var (main, city) = await OpenGrowing(choice);
        await _runner!.AwaitMillis(1500);   // every list has been read again
        lock (_classes) _classes.Add("Contoso_Newcomer");
        await Wait(() => main.City!.Added.Count > 0, 10);
        var b = main.City!.Added.Single().Building;
        AssertThat(main.Sites!.On(b)!.Says).IsEqual("New class");
        city.Look(new Vector2(b.At.X, b.At.Y), 9);
        await _runner.AwaitMillis(1500);
        AssertThat(SignAt(city, b)).Contains("Contoso_Newcomer").Contains("Under construction. New class").NotContains("Click");
        city._GuiInput(new InputEventMouseMotion { Position = new Vector2(2, 2) });
        Shot(city, $"new-class-plot-{choice}");
        await Wait(() => main.Sites.On(b) is { AtWork: true, Bare: true }, 40);
        await _runner.AwaitMillis(500);
        Shot(city, $"new-class-work-{choice}");
        await Wait(() => main.Residents(b) == "2 instances" && main.Sites.On(b) == null, 60);
        AssertThat(main.Residents(b)).IsEqual("2 instances");
        await _runner.AwaitMillis(1500);
        Shot(city, $"new-class-stands-{choice}");
        AssertThat(city.SizeOf(b)).IsEqual(Art.Size(2));
        var town = List.GetRoot().GetChildren().Single(t => t.GetText(0) == @"root\cimv2");
        AssertThat(town.GetText(1)).IsEqual("152 classes");
        AssertThat(string.Join(" ", town.GetChildren().Select(Raw).Take(2))).IsEqual("Contoso_Newcomer Win32_Process");
        _runner.Scene().GetNode<LineEdit>("%Search").Text = "newcomer";
        _runner.Scene().GetNode<LineEdit>("%Search").EmitSignal(LineEdit.SignalName.TextChanged, "newcomer");
        AssertThat(_runner.Scene().GetNode<Finder>("%Finder").Rows.Count).IsEqual(1);
        _runner.Scene().GetNode<LineEdit>("%Search").Text = "";
        _runner.Scene().GetNode<LineEdit>("%Search").EmitSignal(LineEdit.SignalName.TextChanged, "");
        var at = city.On(new Vector2(b.At.X, b.At.Y), .05f);
        foreach (var pressed in new[] { true, false }) city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at });
        await Wait(() => _runner.Scene().GetNode<Inside>("%Inside").Visible, 5);
        AssertThat(_runner.Scene().GetNode<Inside>("%Inside").Visible).IsTrue();
        await _runner.AwaitMillis(2000);
        // The next launch has it in the same place.
        var next = CityMap.Lay([.. main.City.Settlements.Select(s => s.Town)], Dice.Device(Main.MachineId()));
        AssertThat(next.Of(@"root\cimv2", "Contoso_Newcomer") == b).IsTrue();
    }

    // It was deleted, its building is gone, and then it's back: on the same plot, in the list and in the search.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ADeletedClassThatIsBackGetsItsBuildingBack(string choice)
    {
        var (main, city) = await OpenGrowing(choice);
        await _runner!.AwaitMillis(1500);
        var b = main.City!.Of(@"root\cimv2", "Win32_Thing5")!;
        var town = List.GetRoot().GetChildren().Single(t => t.GetText(0) == @"root\cimv2");
        foreach (var gone in new[] { false, true })   // while it's boarded up, and after the garbage truck
        {
            lock (_classes) _classes.Remove("Win32_Thing5");
            await Wait(() => main.City.Removed.Contains(b), 20);
            if (gone) await Wait(() => city.At(city.On(new Vector2(b.At.X, b.At.Y), .05f)) == null, 90);
            city.Look(new Vector2(b.At.X, b.At.Y), 9);
            AssertThat(town.GetText(1)).IsEqual("150 classes");
            lock (_classes) _classes.Add("Win32_Thing5");
            await Wait(() => !main.City.Removed.Contains(b), 20);
            AssertThat(main.City.Of(@"root\cimv2", "Win32_Thing5") == b && town.GetText(1) == "151 classes").IsTrue();
            await Wait(() => main.Residents(b) == "2 instances" && main.Sites!.On(b) == null && main.Garbage.Out.Count == 0, 90);
            await _runner.AwaitMillis(300);
            AssertThat(SignAt(city, b)).Contains("Win32_Thing5").Contains("2 instances\nClick");
        }
    }

    [TestCase]
    public async Task ACountThatGrowsGetsASiteAndOneThatShrinksDoesNot()
    {
        Main.Fresh = TimeSpan.FromMilliseconds(200);
        var (main, _) = await OpenGrowing("TwoD");
        _things = 2;
        await _runner!.AwaitMillis(4000);
        AssertThat(main.Sites!.All.Count).IsEqual(0);
        _things = 4;
        await Wait(() => main.Sites.All.Count > 0, 20);
        AssertThat($"{main.Sites.All.Single().Building.Class}: {main.Sites.All[0].Says}").IsEqual("Win32_Thing3: 2 new instances");
    }

    // The app as it is, on this device: one harmless process, and nothing made up.
    [TestCase]
    public async Task ARealProcessThatStartsIsSeen()
    {
        Main.Processes = Pulse.Windows;
        var (main, city) = await OpenGrowing("TwoD");
        var b = main.City!.Of(@"root\cimv2", "Win32_Process")!;
        city.Look(new Vector2(b.At.X, b.At.Y), 9);
        await _runner!.AwaitMillis(2500);
        using var started = Process.Start(new ProcessStartInfo("ping.exe", "-n 8 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        var time = Stopwatch.StartNew();
        await Wait(() => main.Sites!.On(b)?.Says.Contains("ping.exe", StringComparison.OrdinalIgnoreCase) == true, 15);
        AssertThat(main.Sites!.On(b)!.Says.Contains("ping.exe", StringComparison.OrdinalIgnoreCase)).IsTrue();
        AssertThat(time.Elapsed.TotalSeconds).IsLess(5);
        AssertThat(city.Moving).IsGreater(0);
        Shot(city, "site-real");
        if (!started.HasExited) started.Kill();
    }
}
