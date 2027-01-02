// Construction for everything new (#89, statement 23): processes, instances and classes each get a building site, and a class that's new gets a building too.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Godot;
using Env = System.Environment;

public partial class Main
{
    internal static TimeSpan Lists = TimeSpan.FromSeconds(3);   // how often a namespace's list of classes is read again: see Changes. The tests change it
    internal Changes? Changes { get; private set; }
    internal Sites? Sites { get; private set; }
    Building? _processes;   // the building of every process
    long _back;             // when the app came back from the background: what changed before that isn't news

    void Construct()
    {
        (Sites, _processes) = (new Sites(_crews!), City!.Of(@"root\cimv2", "Win32_Process"));
        var starts = new Starts(Env.ProcessId, Path.GetFileName(Env.ProcessPath ?? ""));
        _watching.Add(s => { foreach (var name in starts.In(s)) if (_processes != null) Sites.Add(_processes, name); });
        Changes = new Changes(_reader, [.. City.Settlements.Select(s => s.Town)]) { Every = Lists };
        Changes.Added += Welcome;
        Changes.Deleted += (ns, name) => { if (City!.Of(ns, name) is { } gone) Remove(gone); };
        _moving.Add(delta =>
        {
            Changes.Take();
            Sites.Advance(delta);
            _city.Show([.. Sites.All.Select(s => (s.Building, s.Says))]);
            return Sites.Pieces(_city.SizeOf);
        });
        _ = System.Threading.Tasks.Task.Run(() => Changes.Run(_stop.Token));
    }

    // A count that's higher than the last one. Processes have been seen already, by name.
    void Expect(Building b, Tally now)
    {
        if (b != _processes && _tallies.TryGetValue(b, out var before) && Changes.Grown(before, now, _back) is > 0 and var n) Sites?.Add(b, "", n);
    }

    // A class that's new. It's in the list at once, and it's counted and can be entered as soon as its building stands.
    void Welcome(string ns, string name, bool silent)
    {
        if (City!.Of(ns, name) is { } known)   // it was deleted and it's back
        {
            if (City.Removed.Contains(known)) ComeBack(known, silent);
            else if (!silent) Sites!.Add(known, name);
            return;
        }
        if (City.Settlements.FirstOrDefault(s => s.Town.Path.Equals(ns, StringComparison.OrdinalIgnoreCase)) is not { } place || place.Town.Classes.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
        var b = City.Grow(ns, name);
        AddRow(place.Town, name);
        _log.Write($"{ns}:{name} is new{(silent ? ", from while the device was being read" : "")}{(b == null ? ". Its district has no plot left, so it's only in the list" : "")}");
        if (b == null) return;
        var district = City.Added[^1].District;
        _homes[b] = (place, district);
        _finder.Add(b, place, district);
        _city.Free(b);
        if (silent) Raise(b); else Sites!.Build(b, () => Raise(b));
    }

    void Raise(Building b)
    {
        if (City!.Removed.Contains(b)) return;   // its class was deleted before it stood there
        _city.Raise(b);
        _census!.Add(_homes[b].place.Town.Path, b);
        _log.Write($"{_homes[b].place.Town.Path}:{b.Class} has its building");   // check-classes.ps1 looks for it
    }

    // A class that was deleted is back, on the same plot. Its building is still there, or it's built again.
    void ComeBack(Building b, bool silent)
    {
        var (place, district) = City!.Settlements.SelectMany(s => s.Districts.Select(d => (s, d))).First(x => x.d.Buildings.Contains(b));
        City.Removed.Remove(b);
        _homes[b] = (place, district);
        _garbage.Keep(b);
        _sized.Remove(b);   // the size it's counted to have now is the one it comes with
        AddRow(place.Town, b.Class);
        _log.Write($"{place.Town.Path}:{b.Class} is back");
        if (_city.Unboard(b))
        {
            _census!.Add(place.Town.Path, b);
            if (!silent) Sites!.Add(b, b.Class);
        }
        else
        {
            _city.Free(b);
            if (silent || Sites!.On(b) != null) Raise(b); else Sites.Build(b, () => Raise(b));
        }
        _emergency!.Attend(_listed);
    }

    void AddRow(Town town, string name)
    {
        if (_region.GetRoot().GetChildren().FirstOrDefault(r => r.GetText(0) == town.Path) is not { } row) return;
        var c = _region.CreateItem(row, row.GetChildren().Count(r => string.Compare(r.GetMetadata(0).AsString(), name, StringComparison.OrdinalIgnoreCase) < 0));
        c.SetText(0, Named(name));
        c.SetMetadata(0, name);
        string was = Count(row.GetChildCount() - 1, "class", "classes"), says = row.GetText(1);   // of those in the list: a class that was deleted isn't in it
        if (says.StartsWith(was)) row.SetText(1, Count(row.GetChildCount(), "class", "classes") + says[was.Length..]);
        CountAgain();
    }

    // A town's list keeps the classes that were deleted.
    void CountAgain() => _heading.Text = Summary([.. City!.Settlements.Select(s => s.Town)], City.Removed.Count);

    // What's being built there, for the sign under the pointer.
    string Work(Building b) => _saved == null && Sites?.On(b) is { } site ? $"\nUnder construction. {Lines(site.Says)}" : "";
}
