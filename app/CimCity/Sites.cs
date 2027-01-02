using System;
using System.Collections.Generic;
using System.Linq;

// One building site, for everything that's new of one class. Bare is an empty plot, which gets a building.
sealed class Site(Building building, bool bare)
{
    public const double Least = 9, Longest = 60, Calm = 8;   // seconds of work, and how long nothing more has to come before the crew leaves
    public readonly Building Building = building;
    public bool Bare { get; internal set; } = bare;
    internal Action? Built;
    internal double Worked, Quiet;
    public bool AtWork => Worked > 0;
    public bool Done => Worked >= Longest || Worked >= Least && Quiet >= Calm;
    internal bool Over;

    int _count;
    readonly List<(string name, int n)> _names = [];   // the one that came last is the first

    internal void Add(string name, int n)
    {
        (_count, Quiet, _says) = (_count + n, 0, null);
        if (name == "") return;
        var at = _names.FindIndex(x => x.name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (at >= 0) { n += _names[at].n; _names.RemoveAt(at); }
        _names.Insert(0, (name, n));
    }

    internal IEnumerable<string> Names => _names.Select(x => x.name);   // all of them: the sign has room for three

    // What's being built, for its sign. It's asked for in every frame.
    public string Says => _says ??= Say();
    string? _says;
    string Say()
    {
        const int Most = 3;
        var what = string.Join(", ", _names.Take(Most).Select(x => (x.name.Length > 24 ? x.name[..23] + "…" : x.name) + (x.n > 1 ? $" ({x.n:N0})" : "")));
        var news = _count == 0 ? "" : _names.Count == 0 ? $"{_count:N0} new {(_count == 1 ? "instance" : "instances")}"
            : $"{_count:N0} new: {what}{(_names.Count > Most ? $" and {_names.Count - Most:N0} more" : "")}";
        return Built == null && !Bare ? news : news == "" ? "New class" : $"New class. {news}";
    }
}

// The building sites (statement 23). One opens as soon as there's something new, and closes the plot off while its crew is on the way. Everything else that's new
// of the same class until the crew leaves is part of it, so a class that always has something new has one site and one crew. No Godot here.
sealed class Sites(Crews crews)
{
    public const int Most = 24;   // any more wouldn't be reached for many minutes, so those are left out
    readonly List<Site> _all = [];
    public IReadOnlyList<Site> All => _all;
    public Site? On(Building b) => _all.Find(s => s.Building == b);

    // Something new of a class: what it's called, or "" when that isn't known.
    public void Add(Building b, string name, int n = 1) => (On(b) ?? (_all.Count < Most || name != "" ? Open(b, false) : null))?.Add(name, n);

    // A class that's new. built puts up its building, halfway through the work.
    public void Build(Building b, Action built)
    {
        if (_all.Count < Most) Open(b, true).Built = built; else built();
    }

    Site Open(Building b, bool bare)
    {
        var site = new Site(b, bare);
        _all.Add(site);
        crews.Call(site);
        return site;
    }

    public void Advance(double seconds)
    {
        foreach (var s in _all) s.Quiet += seconds;
        _all.RemoveAll(s => s.Over);
    }

    public IEnumerable<Piece> Pieces(Func<Building, int> size) => _all.SelectMany(s => Scenery.Work(s, size(s.Building)));
}
