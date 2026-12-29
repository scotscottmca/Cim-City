// One window that lists every namespace of this device and its classes (#80, #82), in 3D or 2D (#81). What can't be read is marked, not left out.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Microsoft.Win32;
using Env = System.Environment;

public partial class Main : Control
{
    static readonly TimeSpan NamespaceLimit = TimeSpan.FromSeconds(60), ClassLimit = TimeSpan.FromSeconds(30);

    const string Restarted = "--restarted";

    // Replaced by the tests: to hold a read or make it fail, to leave the user's settings alone, and to stay running.
    internal static Reader Reader = Wmi.Reader;
    internal static Settings Settings = new(Folder(Env.SpecialFolder.ApplicationData));
    internal static Func<Main, string[], bool> Restart = StartAgain;
    internal static Func<string> MachineId = ReadMachineId;

    // Windows' own ID for this machine. It goes straight into Dice.Device, which hashes it, and nowhere else (statement 15).
    internal static string ReadMachineId()
    {
        if (!OperatingSystem.IsWindows()) return "";
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = machine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        return key?.GetValue("MachineGuid") as string ?? "";
    }

    // Where everything is, once the device has been read. Nothing draws it yet.
    internal CityMap? City { get; private set; }

    static string Folder(Env.SpecialFolder parent) => Path.Combine(Env.GetFolderPath(parent), "CimCity");

    readonly Reader _reader = Reader;
    readonly CancellationTokenSource _stop = new();
    readonly AppLog _log = new(Folder(Env.SpecialFolder.LocalApplicationData), HasRestarted);
    readonly List<string> _order = [];   // the paths of the rows, sorted
    Label _heading = null!;
    Tree _region = null!;
    ConfirmationDialog _dialog = null!;
    OptionButton _view = null!;
    Label _hint = null!;

    static bool HasRestarted => OS.GetCmdlineUserArgs().Contains(Restarted);

    public override async void _Ready()
    {
        Caches.Remove(OS.GetUserDataDir());   // a run that crashed left them
        GetWindow().ContentScaleFactor = DisplayServer.ScreenGetDpi() / 96f;
        var version = typeof(Main).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _log.Write($"CIM City {version}");
        if (!ChooseHowToDraw()) return;   // another copy takes over

        _heading = GetNode<Label>("%Heading");
        _region = GetNode<Tree>("%Region");
        _region.CreateItem();   // the root row, which is hidden
        _region.ItemActivated += Open;
        _heading.Text = "Reading this device's namespaces...";
        var time = Stopwatch.StartNew();
        try
        {
            // Started here, on Godot's thread, so the rows are added on it too.
            var towns = await Region.Read(_reader, Add, NamespaceLimit, _stop.Token);
            if (_stop.IsCancellationRequested) return;   // the window has closed
            _heading.Text = Summary(towns);
            _log.Write($"{towns.Count} namespaces read in {time.Elapsed.TotalSeconds:F1} s. {_heading.Text}");
            await LayOut(towns);
        }
        catch (Exception e)
        {
            if (_stop.IsCancellationRequested) return;
            _heading.Text = $"Couldn't read this device: {e.Message}";
            _log.Write($"read failed: {e}");
        }
    }

    async Task LayOut(IReadOnlyList<Town> towns)
    {
        var time = Stopwatch.StartNew();
        CityMap city;
        string plan;
        try
        {
            (city, plan) = await Task.Run(() =>
            {
                var map = CityMap.Lay(towns, Dice.Device(MachineId()), _stop.Token);
                return (map, map.Fingerprint());
            });
        }
        catch (Exception e)   // the list is still there without it
        {
            if (!_stop.IsCancellationRequested) _log.Write($"the city couldn't be laid out: {e}");
            return;
        }
        if (_stop.IsCancellationRequested) return;
        int Of(Kind kind) => city.Settlements.Count(s => s.Kind == kind);
        _log.Write($"city laid out in {time.Elapsed.TotalSeconds:F1} s: {Count(Of(Kind.City), "city", "cities")}, {Count(Of(Kind.Town), "town", "towns")}, "
            + $"{Count(Of(Kind.Village), "village", "villages")}, {Count(city.Settlements.Sum(s => s.Districts.Sum(d => d.Buildings.Count)), "building", "buildings")}. Plan {plan}");
        City = city;
    }

    // 3D or 2D, from the adapter this copy got. False when it has started another copy in the right renderer instead.
    bool ChooseHowToDraw()
    {
        string adapter = RenderingServer.GetVideoAdapterName(), method = RenderingServer.GetCurrentRenderingMethod();
        var threeD = Drawing.ThreeD(Settings.Choice, adapter);
        var how = $"{(threeD ? "3D" : "2D")} ({(Settings.Choice == Choice.Automatic ? "automatic" : "chosen in Settings")}), {(adapter == "" ? "no graphics adapter" : adapter)}";
        var label = GetNode<Label>("%Drawing");
        label.Text = label.TooltipText = how;
        SetUpSettings(adapter);
        if (Drawing.Restart(threeD, method, adapter, HasRestarted) is { } engine)
        {
            _log.Write($"restarting for {how}, came up in {method}");
            if (Restart(this, [.. engine, "--", Restarted])) return false;
            _log.Write("the restart failed, so it carries on in this renderer");
        }
        _log.Write($"drawing in {how}, {method} on {RenderingServer.GetCurrentRenderingDriverName()}");
        return true;
    }

    static bool StartAgain(Main app, string[] args)
    {
        if (OS.CreateProcess(OS.GetExecutablePath(), args) < 0) return false;
        app.GetTree().Quit();
        return true;
    }

    void SetUpSettings(string adapter)
    {
        _dialog = GetNode<ConfirmationDialog>("%SettingsDialog");
        _view = GetNode<OptionButton>("%View");
        _hint = GetNode<Label>("%Hint");
        foreach (var name in new[] { "Automatic", "3D", "2D" }) _view.AddItem(name);   // in the order of Choice
        _view.ItemSelected += _ => Explain(adapter);
        _dialog.Confirmed += SaveAndRestart;
        GetNode<Button>("%Settings").Pressed += () =>
        {
            _view.Select((int)Settings.Choice);
            Explain(adapter);
            _dialog.PopupCentered();
        };
    }

    void Explain(string adapter)
    {
        var choice = (Choice)_view.Selected;
        _dialog.GetOkButton().Disabled = choice == Settings.Choice;
        _hint.Text = choice switch
        {
            Choice.Automatic => "3D with a graphics card, 2D without one.",
            Choice.ThreeD when Drawing.IsSoftware(adapter) => "This session has no graphics card, so 3D will be slow and use a lot of the processor.",
            _ => ""
        };
    }

    void SaveAndRestart()
    {
        try { Settings.Save((Choice)_view.Selected); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _hint.Text = $"Couldn't save: {e.Message}"; return; }
        // A plain start, so that the new copy chooses for itself.
        if (!Restart(this, [])) _hint.Text = "Saved. Close CIM City and start it again to see it.";
    }

    void Add(Town town)
    {
        if (_stop.IsCancellationRequested) return;
        var at = ~_order.BinarySearch(town.Path, StringComparer.OrdinalIgnoreCase);
        if (at < 0) return;   // already listed
        _order.Insert(at, town.Path);
        var row = _region.CreateItem(_region.GetRoot(), at);
        row.Collapsed = true;
        row.SetText(0, town.Path);
        if (town.Problem is { } p) Show(row, p);
        else row.SetText(1, Count(town.Classes.Count, "class", "classes"));
        if (town.InsideProblem is { } i && i != town.Problem)
        {
            row.SetText(1, $"{row.GetText(1)}. Namespaces inside: {Text(i)}");
            Hover(row, $"{town.Problem?.Reason}\n{i.Reason}".Trim());
        }
        foreach (var name in town.Classes)
        {
            var c = _region.CreateItem(row);
            c.SetText(0, name);
        }
        _log.Write($"{town.Path}: {(town.Problem is { } x ? $"{Text(x)} ({x.Reason})" : $"{town.Classes.Count} classes listed")}");
        if (town.InsideProblem is { } y && town.Problem == null) _log.Write($"{town.Path}, namespaces inside: {Text(y)} ({y.Reason})");
        _heading.Text = $"Reading this device's namespaces... {_order.Count:N0} so far";
    }

    // A double-click or Enter: a namespace folds or unfolds, a class is read.
    async void Open()
    {
        var row = _region.GetSelected();
        if (row == null) return;
        if (row.GetParent() == _region.GetRoot()) { row.Collapsed = !row.Collapsed; return; }
        string ns = row.GetParent().GetText(0), name = row.GetText(0);
        row.SetText(1, "Reading...");
        Hover(row, "");
        try
        {
            var problem = await Region.Try(stop => _reader.Class(ns, name, stop), ClassLimit, _stop.Token);
            if (_stop.IsCancellationRequested) return;
            if (problem == null) row.SetText(1, "Can be read");
            else { Show(row, problem); _log.Write($@"{ns}:{name}: {Text(problem)} ({problem.Reason})"); }
        }
        catch (OperationCanceledException) { }   // the window has closed
    }

    static string Text(Unreadable u) => u.Mark == Mark.Fence ? u.Sign : $"Roadworks. {u.Sign}";

    static void Show(TreeItem row, Unreadable u) { row.SetText(1, Text(u)); Hover(row, u.Reason); }

    static void Hover(TreeItem row, string text) { row.SetTooltipText(0, text); row.SetTooltipText(1, text); }

    static string Count(int n, string one, string many) => $"{n:N0} {(n == 1 ? one : many)}";

    static string Summary(IReadOnlyList<Town> towns)
    {
        int Marked(Mark m) => towns.Count(t => t.Problem?.Mark == m);
        var marked = string.Join(", ", new[] { (n: Marked(Mark.Fence), t: "fenced off"), (n: Marked(Mark.Roadworks), t: "under roadworks") }.Where(x => x.n > 0).Select(x => $"{x.n:N0} {x.t}"));
        return $"{Count(towns.Sum(t => t.Classes.Count), "class", "classes")} in {Count(towns.Count, "namespace", "namespaces")}{(marked == "" ? "" : $". {marked}.")}";
    }

    public override void _ExitTree()
    {
        _stop.Cancel();
        Caches.Remove(OS.GetUserDataDir());
    }
}
