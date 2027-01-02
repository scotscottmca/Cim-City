// The railway, the trams and the metro (#87): what they're made from is read after the city is drawn, and what they say when the pointer is on them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;

public partial class Main
{
    static readonly TimeSpan HostsEvery = TimeSpan.FromSeconds(10);

    Trains? _trains;
    Trams? _trams;
    Metro? _metro;
    readonly TramCars _cars = new();
    readonly object _lines = new();   // held while the lines of a place are worked out, and while they're asked for
    readonly System.Collections.Concurrent.ConcurrentQueue<(Settlement place, IReadOnlyList<Fact> facts, IReadOnlyList<TramLine> trams, IReadOnlyList<MetroLine> metro)> _laid = [];
    Dictionary<(string ns, string name), Fact> _facts = [];
    readonly List<(MetroLine line, Course course, double length)> _tubes = [];   // the metro's trains
    IReadOnlyList<Host> _hosts = [];
    Button? _metroButton;
    double _rode, _asked = double.MaxValue;
    bool _asking;
    internal Trams? Trams => _trams;
    internal Metro? Metro => _metro;

    // The biggest place first: that's where the user is at the start.
    void StartTransit()
    {
        (_trains, _trams, _metro) = (new Trains(City!.Rails), new Trams(City), new Metro(City));
        _moving.Add(MoveTransit);
        SetUpMetro();
        if (City.Rails.Missing > 0) _log.Write($"no room for {Count(City.Rails.Missing, "piece", "pieces")} of the railway");
        _log.Write($"railway: {Count(City.Rails.Lines.Count(l => !l.Main), "extra line", "extra lines")}, {City.Rails.Track.Count:N0} tiles of track");
        var (trams, metro) = (_trams, _metro);   // a saved city may be open by the time that a place has been read
        foreach (var p in City.Settlements.Where(s => s.Town.Problem == null).OrderByDescending(s => s.Town.Classes.Count)) _census!.Errands.Enqueue(stop => ReadFacts(p, trams, metro, stop));
    }

    void SetUpMetro()
    {
        if (_metroButton != null) return;
        _city.StationClicked += l => { if (_city.Underground && _city.Chosen == l) _metroButton!.ButtonPressed = false; else ShowMetro(l); };
        var bar = GetNode<Control>("%Settings").GetParent();
        _metroButton = new Button { Name = "Metro", Text = "Metro", ToggleMode = true };
        OfferMetro();
        var key = new InputEventKey { Keycode = Key.M, CtrlPressed = true };
        _metroButton.Shortcut = new Shortcut { Events = [key] };
        _metroButton.Toggled += on => { if (on) ShowMetro(_city.Chosen); else _city.Surface(); GetNode<Control>("%Sign").Hide(); };
        bar.AddChild(_metroButton);
        bar.MoveChild(_metroButton, GetNode("%Settings").GetIndex());
    }

    // Once there's a line to see.
    void OfferMetro()
    {
        if (_metroButton == null) return;
        var some = _saved != null ? _saved.Metro.Count > 0 : _tubes.Count > 0;
        (_metroButton.Visible, _metroButton.Disabled) = (_saved != null || _trains != null, !some);
        _metroButton.TooltipText = some ? "The metro under the streets: a line for each WMI provider, to the classes that it serves (Ctrl+M)"
            : _saved != null ? "Nobody knew yet which provider serves each class when this city was saved" : "Finding out which provider serves each class...";
    }

    async Task ReadFacts(Settlement place, Trams trams, Metro metro, CancellationToken stop)
    {
        var (facts, problem) = await Region.Get(t => _reader.Facts(place.Town.Path, t), ClassLimit, stop);
        if (problem != null) { _log.Write($"{place.Town.Path}, what its classes inherit from and who provides them: {Text(problem)} ({problem.Reason})"); return; }
        lock (_lines)
        {
            var lines = trams.Add(place, facts!);
            _laid.Enqueue((place, facts!, lines, metro.Add(place, facts!, trams.Stops)));
        }
    }

    void TakeLines()
    {
        while (_laid.TryDequeue(out var l))
        {
            foreach (var f in l.facts) _facts[(l.place.Town.Path, f.Class)] = f;
            foreach (var t in l.trams) _cars.Add(t);
            foreach (var m in l.metro) _tubes.Add((m, Metro.Longest(m), 0));
            Laid laid;
            lock (_lines) laid = Transit.Lay(City!, _trams!.Track, l.trams, l.metro);
            if (laid.Rails.Count + l.metro.Count > 0) _city.Add(laid);
            if (_metroButton!.Disabled) OfferMetro();
        }
    }

    // The trains and trams near the middle of the view. Where Windows is set to show no animations, they stand still.
    IEnumerable<Piece> MoveTransit(double seconds)
    {
        TakeLines();
        var (x, y, far) = (_city.Middle.X, _city.Middle.Y, Math.Clamp(_city.Wide, 20, 80));
        if (!_city.Still)
        {
            _trains!.Middle = (x, y);
            _trains.Advance(seconds);
            _cars.Advance(seconds);
            _rode += seconds;
        }
        if (_city.Underground)
        {
            if ((_asked += seconds) > HostsEvery.TotalSeconds) AskForHosts();
            return _tubes.Where(t => t.course.Length > 1 && _city.ShownLines.Contains(t.line)).Select(t => MetroTrain(t.line, t.course)).Where(p => Math.Abs(p.X - x) < far && Math.Abs(p.Y - y) < far * 1.5f).Take(40);
        }
        return _city.Wide < 150 ? _trains!.Near(x, y, far * 1.2f).Concat(_cars.Near(x, y, far * 1.2f)) : [];
    }

    // To the far end of the line and back, with a stand at both.
    Piece MetroTrain(MetroLine line, Course course)
    {
        const double speed = 3, stand = 3;
        var lasts = Course.Lasts(course.Length, speed) + stand;
        var time = (_rode + new Dice(Dice.Seed(6, line.Provider.Name)).Share() * 60) % (lasts * 2);
        return course.On(Transit.MetroTrain, time < lasts ? Course.Gone(course.Length, speed, time) : course.Length - Course.Gone(course.Length, speed, time - lasts), time >= lasts, .05f);
    }

    // Which WmiPrvSE.exe each provider is in now. Only while the user looks at the metro.
    async void AskForHosts()
    {
        if (_asking) return;
        (_asking, _asked) = (true, 0);
        try
        {
            var (hosts, problem) = await Region.Get(_reader.Hosts, ClassLimit, _stop.Token);
            if (problem != null && !_refused) _log.Write($"which provider runs where: {Text(problem)} ({problem.Reason})");
            (_hosts, _refused) = (hosts ?? [], problem != null);
        }
        catch (OperationCanceledException) { }   // the window has closed
        finally { _asking = false; }
    }
    bool _refused;   // that couldn't be read, and the log says so once

    // ---------- the underground view ----------

    internal void ShowMetro(MetroLine? chosen)
    {
        EndTour();
        if (_inside.Visible) ComeOut();
        _city.Dig(chosen);
        _metroButton!.SetPressedNoSignal(true);
    }

    void LeaveMetro()
    {
        if (!_city.Underground) return;
        _city.Surface();
        _metroButton!.SetPressedNoSignal(false);
        GetNode<Control>("%Sign").Hide();
    }

    // ---------- what the signs say ----------

    // For the metro, the railway or a tram line under the pointer, or null when it's on none of them.
    string? TransitSign(Building? b, Settlement? closed)
    {
        if (_city.Pointer is not { } on || City is not { } city) return null;
        if (_city.Underground) return _city.LineAt(on) is { } line ? $"{About(line)}\n{(_city.Chosen == line ? "Click its station to go back up" : "Click its station to see only this line")}" : null;
        if (_city.StationAt(on) is { } station) return $"Metro station\n{About(station)}\nClick to see its line";
        if (b != null || closed != null) return null;
        var g = _city.Ground(on);
        var c = new Cell(Mathf.RoundToInt(g.X), Mathf.RoundToInt(g.Y));
        string Path(int place) => city.Settlements[place].Town.Path;
        if (city.Rails.Stations.FirstOrDefault(s => s.Plot == c) is { } stop)
            return $"Railway station of {Path(stop.Place)}\n{string.Join("\n", city.Rails.Lines.Where(l => l.Places.Contains(stop.Place)).Select(About))}";
        if (city.Rails.LinesAt(c).ToList() is { Count: > 0 } lines) return $"Railway\n{string.Join("\n", lines.Select(About))}";
        lock (_lines)
            if (_trams?.LinesAt(c) is { Count: > 0 } trams) return string.Join("\n", trams.Select(t => $"Tram line {t.Ancestor}: {Count(t.Family.Count, "class inherits", "classes inherit")} from it, {t.Served.Count:N0} near its {t.Stops.Count} stops"));
        return null;

        string About(object of) => of switch
        {
            RailLine { Main: true } l => $"Main line: {Path(l.Places[0])} and {Count(l.Places.Count - 1, "namespace", "namespaces")} inside it",
            RailLine l => $"Extra line: {Listed(l.Places.Select(Path), 4)} share {(l.Providers.Count == 1 ? "the provider" : "the providers")} {Listed(l.Providers.Select(p => p.Name), 4)}",
            MetroLine m => $"{m.Provider.Name}\n{FileOf(m.Provider)}\n{Count(m.Serves.Count, "class", "classes")} in {m.Place.Town.Path}{Running(m)}",
            _ => ""
        };
    }

    static string Listed(IEnumerable<string> names, int most) => names.ToList() is var all && all.Count > most ? $"{string.Join(", ", all.Take(most))} and {all.Count - most} more" : string.Join(", ", all);

    static string FileOf(Provider p) => p.File ?? (p.Host?.StartsWith("Decoupled", StringComparison.OrdinalIgnoreCase) == true ? "Runs in a program of its own" : "Its DLL isn't known");

    string Running(MetroLine m) => _saved == null && _hosts.FirstOrDefault(h => h.Provider.Equals(m.Provider.Name, StringComparison.OrdinalIgnoreCase) && h.Namespace.Equals(m.Place.Town.Path, StringComparison.OrdinalIgnoreCase)) is { } h
        ? $"\nRuns now in {(h.Group == null ? "WMI's own service" : "WmiPrvSE.exe")}, process {h.Process}" : "";

    // What a class inherits from, who provides it and the tram lines it's on, once that's known.
    string Facts(Building b)
    {
        var place = _homes[b].place;
        if (!_facts.TryGetValue((place.Town.Path, b.Class), out var f) && _saved == null) return "";
        var provider = f?.Provider is not { } name ? null : place.Town.Providers.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { File: { } file } ? $"Provider: {name} ({file})" : $"Provider: {name}";
        var text = string.Join(" · ", new[] { provider, f?.Parent == null ? null : $"Inherits from {f.Parent}" }.OfType<string>());
        lock (_lines) if (_trams?.LinesOf(b) is { Count: > 0 } trams) text += $"{(text == "" ? "" : "\n")}Tram line {string.Join(", ", trams.Select(t => t.Ancestor))}";
        return text == "" ? "" : "\n" + text;
    }
}
