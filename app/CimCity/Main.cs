// One window that lists every namespace of this device and its classes (#80, #82). What can't be read is marked, not left out.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Godot;
using Env = System.Environment;

public partial class Main : Control
{
    static readonly TimeSpan NamespaceLimit = TimeSpan.FromSeconds(60), ClassLimit = TimeSpan.FromSeconds(30);

    // Replaced by the tests, to hold a read or make it fail.
    internal static Reader Reader = Wmi.Reader;
    internal static Settings Settings = new("");
    internal static Func<Main, string[], bool> Restart = (_, _) => false;

    readonly Reader _reader = Reader;
    readonly CancellationTokenSource _stop = new();
    readonly AppLog _log = new(Path.Combine(Env.GetFolderPath(Env.SpecialFolder.LocalApplicationData), "CimCity"));
    readonly List<string> _order = [];   // the paths of the rows, sorted
    Label _heading = null!;
    Tree _region = null!;

    public override async void _Ready()
    {
        Caches.Remove(OS.GetUserDataDir());   // a run that crashed left them
        GetWindow().ContentScaleFactor = DisplayServer.ScreenGetDpi() / 96f;
        var version = typeof(Main).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _log.Write($"CIM City {version}, {RenderingServer.GetCurrentRenderingDriverName()} on {RenderingServer.GetVideoAdapterName()}");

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
        }
        catch (Exception e)
        {
            if (_stop.IsCancellationRequested) return;
            _heading.Text = $"Couldn't read this device: {e.Message}";
            _log.Write($"read failed: {e}");
        }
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
