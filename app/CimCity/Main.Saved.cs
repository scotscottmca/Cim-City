// A saved city in the place of the live one (#91, statement 16): a frozen snapshot, with its name and date over it for as long as it's there. Nothing is read
// from the device meanwhile, and the live city goes on where it was when the user is back.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Env = System.Environment;

public partial class Main
{
    internal static string CitiesFolder = Path.Combine(Folder(Env.SpecialFolder.LocalApplicationData), "cities");   // the tests change it

    // What the live city comes back from: nothing of it is read again.
    sealed record Live(CityMap? City, Dictionary<Building, Tally> Tallies, Dictionary<Building, (Settlement place, District district)> Homes, Search? Search, Stood Stood, Vector2 Middle, float Wide, string Heading,
        Trams? Trams, Metro? Metro, Dictionary<(string, string), Fact> Facts, Weather Weather, string? Emergencies);

    Saved? _saved;     // the one that's open
    Live? _live;       // for as long as it is
    ulong? _device;    // this one's hash, once the city is laid out
    Cities? _cities;
    readonly List<TreeItem> _savedRows = [];
    internal Saved? Snapshot => _saved;

    // The device has been read, or couldn't be.
    void SetUpCities()
    {
        if (_cities != null) return;
        _cities = GetNode<Cities>("%Cities");
        _cities.Saving += SaveCity;
        _cities.Opening += OpenCity;
        _cities.GoingLive += GoLive;
        Inside.Edged(GetNode<Button>("%GoLive")).Pressed += GoLive;
        GetNode<Control>("%Banner").AddThemeStyleboxOverride("panel", Inside.Box("#7a4a00", 10));
        var open = GetNode<Button>("%OpenCities");
        open.Pressed += AskForCities;
        open.Disabled = false;
    }

    void AskForCities() => _cities!.Ask(CitiesFolder, Hash, _saved != null, CanSave);
    string Hash => _device is { } d ? $"{d:x16}" : "";
    bool CanSave => _saved == null && _census != null && City != null;

    async void SaveCity(string name)
    {
        if (!CanSave) return;
        _cities!.Work("Saving...");
        try
        {
            var version = typeof(Main).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
            List<TramLine> trams;
            List<MetroLine> metro;
            lock (_lines) (trams, metro) = ([.. _trams!.Lines], [.. _metro!.Lines]);
            var facts = _homes.Select(h => (h.Key, fact: _facts.GetValueOrDefault((h.Value.place.Town.Path, h.Key.Class)))).Where(h => h.fact != null).ToDictionary(h => h.Key, h => h.fact!);
            var copy = new Saved(name, DateTimeOffset.Now, version, Hash, City!, _tallies, _city.Stood) { Trams = trams, Metro = metro, Facts = facts, Weather = _weather }.Copy();
            var size = await Task.Run(() => new FileInfo(Saved.Write(CitiesFolder, copy)).Length);
            _log.Write($"the city was saved: {Count(copy.Item1.Classes, "class", "classes")}, {size / 1024:N0} KB");
            if (_stop.IsCancellationRequested) return;
            Say($"Saved: {copy.Item1.Name}");
            _cities.List();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.Write($"the city couldn't be saved: {e.Message}");
            if (!_stop.IsCancellationRequested) Say($"Couldn't save: {e.Message}");
        }
    }

    void Say(string text) { _cities!.Work(null); _cities.Say(text); }

    async void OpenCity(string file)
    {
        _cities!.Work("Opening...");
        var time = Stopwatch.StartNew();
        try
        {
            var (saved, search) = await Task.Run(() => Saved.Read(file) is var s ? (s, new Search(s.Map)) : default);
            if (_stop.IsCancellationRequested) return;
            try { Show(saved, search); }
            catch { BackToLive(); AskForCities(); throw; }   // never half a city
            _cities.Work(null);
            _cities.Hide();
            _city.GrabFocus();
            _log.Write($"a saved city opened in {time.Elapsed.TotalSeconds:F1} s: {Count(_homes.Count, "class", "classes")}. Plan {saved.Map.Fingerprint()}. The live city stands still");
        }
        catch (Exception e)
        {
            _log.Write($"a saved city couldn't be opened: {(e is BadCityException ? e.Message : e)}");
            if (!_stop.IsCancellationRequested) Say($"Couldn't open it. {e.Message}");
        }
    }

    void Show(Saved saved, Search search)
    {
        LeaveTheCity();
        if (_live == null)
        {
            _live = new(City, _tallies, _homes, _finder.Search, _city.Stood, _city.Middle, _city.Wide, _heading.Text, _trams, _metro, _facts, _weather, _summary?.Text);
            if (_census != null) Rest(true);
            foreach (var row in _region.GetRoot().GetChildren()) row.Visible = false;
        }
        _saved = saved;
        (_trams, _metro, _weather, _facts) = (new(saved.Map), new(saved.Map), saved.Weather, []);
        foreach (var t in saved.Trams) _trams.Put(t);
        foreach (var m in saved.Metro) _metro.Put(m);
        Put(saved.Map, new(saved.Tallies), [], search, saved.Stood with { Laid = [Transit.Lay(saved.Map, _trams.Track, saved.Trams, saved.Metro)] });
        SetUpMetro();
        if (_summary != null) (_summary.Disabled, _summary.Text) = (true, "Emergencies");   // they're about the device as it is now
        foreach (var s in saved.Map.Settlements)
        {
            foreach (var d in s.Districts) foreach (var b in d.Buildings) if (!saved.Map.Removed.Contains(b)) _homes[b] = (s, d);
            _savedRows.Add(AddRow(s.Town, -1));
        }
        foreach (var (b, f) in saved.Facts) if (_homes.TryGetValue(b, out var home)) _facts[(home.place.Town.Path, b.Class)] = f;
        OfferMetro();
        _heading.Text = Summary([.. saved.Map.Settlements.Select(s => s.Town)]);
        GetNode<Label>("%BannerText").Text = $"Saved city: {saved.Name}, {Cities.At(saved.When)}. Nothing here is live.";
        GetNode<Control>("%Banner").Show();
        var biggest = saved.Map.Settlements.MaxBy(s => s.Town.Classes.Count)!;
        _city.Look(new Vector2(biggest.Centre.X, biggest.Centre.Y), 50);
    }

    void GoLive()
    {
        _cities!.Hide();
        BackToLive();
    }

    void BackToLive()
    {
        if (_live is not { } live) return;
        LeaveTheCity();
        (_saved, _live) = (null, null);
        (_trams, _metro, _facts, _weather) = (live.Trams, live.Metro, live.Facts, live.Weather);
        foreach (var row in _region.GetRoot().GetChildren()) row.Visible = true;
        _heading.Text = live.Heading;
        GetNode<Control>("%Banner").Hide();
        Put(live.City, live.Tallies, live.Homes, live.Search, live.Stood);
        if (_census != null)
        {
            _city.Look(live.Middle, live.Wide);
            Rest(false);
        }
        LookAtClock();   // it may have got dark meanwhile
        OfferMetro();
        if (_summary != null) (_summary.Disabled, _summary.Text) = (false, live.Emergencies);
        (_city.Paused, Engine.MaxFps) = (false, _pace);   // the next frame looks whether the app is in the background
        _city.GrabFocus();
        _log.Write("back to the live city");
    }

    // The user is out of every building, taxi and search.
    void LeaveTheCity()
    {
        EndTour();
        LeaveMetro();
        _finder.Close();
        if (_alarms?.Visible == true) _alarms.Close();
        if (_inside.Visible) ComeOut();
        _visits++;   // what was still being read for a building comes to nothing
        (_awaited, _atTower) = (null, false);
        GetNode<Control>("%Sign").Hide();
        _region.DeselectAll();
        foreach (var row in _savedRows) row.Free();
        _savedRows.Clear();
    }

    // Another city on the map, or none: the live one may not have been read or drawn.
    void Put(CityMap? map, Dictionary<Building, Tally> tallies, Dictionary<Building, (Settlement, District)> homes, Search? search, Stood stood)
    {
        (City, _tallies, _homes) = (map, tallies, homes);
        _city.Clear();
        if (map != null && (_saved != null || _census != null)) _city.Build(map, _threeD, Drawing.IsSoftware(RenderingServer.GetVideoAdapterName()), stood);
        _city.Begin(stood.Day, Shown);
        SayWeather();
        _finder.Open(search);
    }

    // The only thing that moves in a saved city is the taxi that the user takes.
    void Stand(double delta)
    {
        var away = Away(this);
        if (away != _city.Paused) (_city.Paused, Engine.MaxFps) = (away, away ? 4 : _pace);
        if (!away && _city.Visible) _city.Move(Drive(delta) is { } taxi ? [taxi] : [], delta);
    }

    string Then => $"when the city was saved, on {Cities.At(_saved!.When)}";

    // Who lived there isn't saved, so every building stays shut, and its panel says what was known.
    void GoInSaved(Building b, bool atOnce)
    {
        EndTour();
        LeaveMetro();
        _visits++;
        GetNode<Control>("%Sign").Hide();
        _region.Hide();
        Enter(b, _homes[b].place.Town.Path);
        Visit(b);
        _city.GoIn(b, atOnce);
        Tally? tally = _tallies.TryGetValue(b, out var t) ? t : null;
        var known = tally switch
        {
            null => $"The class wasn't counted yet {Then}.",
            { Problem: { } p } => $"The class couldn't be read {Then}. {Text(p)}\n{p.Reason}",
            { Count: { } n } => $"The class had {Many(n, t.More || n >= Art.Top)} {Then}.",
            _ => $"The class was never counted {Then}: it's abstract, it links other classes, or reading it is slow or has side effects."
        };
        _inside.FurnishShut($"In the building: nobody. A saved city has its buildings, and not their residents. {known}", null, tally?.Count is { } many ? [($"{many:N0}{(t.More || many >= Art.Top ? "+" : "")}", many == 1 ? "instance" : "instances")] : []);
    }
}
