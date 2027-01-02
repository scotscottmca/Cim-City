// One window with this device as a city (#83, #84), in 3D or 2D (#81), beside a list of every namespace and its classes (#80, #82), and a search for them (#86).
// What can't be read is marked, not left out.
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

public partial class Main : Control   // and the Main.*.cs files
{
    static readonly TimeSpan NamespaceLimit = TimeSpan.FromSeconds(60), ClassLimit = TimeSpan.FromSeconds(30);
    internal static TimeSpan CrowdLimit = TimeSpan.FromSeconds(45);   // to read all of a big class: the tests change it

    const string Restarted = "--restarted";

    // Replaced by the tests: to hold a read or make it fail, to leave the user's settings alone, and to stay running.
    internal static Reader Reader = Wmi.Reader;
    internal static Settings Settings = new(Folder(Env.SpecialFolder.ApplicationData));
    internal static Func<Main, string[], bool> Restart = StartAgain;
    internal static Func<string> MachineId = ReadMachineId;
    internal static TimeSpan Fresh = TimeSpan.FromSeconds(30);   // see Census
    internal static TimeSpan Often = TimeSpan.FromSeconds(10);
    internal static double Hurry = 1;                            // how much faster the taxi tour goes
    internal static Func<Main, bool> Away = InBackground;

    // Minimised, or another program is in use (statement 52). One of our own dialogs is a window too.
    internal static bool InBackground(Main app) => InBackground(app.GetWindow().Mode == Window.ModeEnum.Minimized, DisplayServer.GetWindowList().Select(w => DisplayServer.WindowIsFocused(w)));
    internal static bool InBackground(bool minimised, IEnumerable<bool> focused) => minimised || !focused.Any(f => f);

    // Windows' own ID for this machine. It goes straight into Dice.Device, which hashes it, and nowhere else (statement 15).
    internal static string ReadMachineId()
    {
        if (!OperatingSystem.IsWindows()) return "";
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = machine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        return key?.GetValue("MachineGuid") as string ?? "";
    }

    // Where everything is, once the device has been read, and how many instances each class turned out to have.
    internal CityMap? City { get; private set; }
    Dictionary<Building, Tally> _tallies = [];
    readonly System.Collections.Concurrent.ConcurrentQueue<(Building building, Tally tally)> _counted = [];
    Dictionary<Building, (Settlement place, District district)> _homes = [];
    CityView _city = null!;
    Inside _inside = null!;
    Finder _finder = null!;
    Building? _awaited;   // the user is in front of it, and it opens as soon as it's counted
    int _visits;
    Census? _census;
    Crews? _crews;
    readonly HashSet<Building> _sized = [];   // counted at least once
    bool _threeD;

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

    internal static bool HasRestarted = OS.GetCmdlineUserArgs().Contains(Restarted);   // the tests change it

    public override async void _Ready()
    {
        Cleanup.Start(GetTree());
        Caches.Remove(OS.GetUserDataDir());   // a run that crashed left them
        GetWindow().ContentScaleFactor = DisplayServer.ScreenGetDpi() / 96f;
        var version = typeof(Main).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _log.Write($"CIM City {version}");
        if (!ChooseHowToDraw()) return;   // another copy takes over

        _heading = GetNode<Label>("%Heading");
        _region = GetNode<Tree>("%Region");
        _region.CreateItem();   // the root row, which is hidden
        _region.ItemActivated += Open;
        _region.ItemSelected += GoTo;
        _city = GetNode<CityView>("%City");
        _city.Pointed += (b, closed) => { if (Tour == null && !PutUpOwnSign(b)) PutUpSign(b, closed); };
        _city.Pointed += (b, closed) => { _atTower = b == null && closed == null && _city.IsAtTower; PutUpTower(); };
        _city.Moved += () => { _awaited = null; EndTour(); Follow(); };
        _city.Clicked += b => GoIn(b);
        _inside = GetNode<Inside>("%Inside");
        _inside.Left += ComeOut;
        _inside.Followed += Follow;
        _inside.Refreshed += Refresh;
        _finder = GetNode<Finder>("%Finder");
        _finder.Chosen += Go;
        _finder.Asked += () => { _awaited = null; EndTour(); _alarms?.Close(); };
        Inside.Edged(GetNode<Button>("%EndTour")).Pressed += EndTour;
        GetNode<Control>("%Trip").AddThemeStyleboxOverride("panel", Inside.Box("#191919e8", 10));
        _heading.Text = "Reading this device's namespaces...";
        var time = Stopwatch.StartNew();
        try
        {
            // Started here, on Godot's thread, so the rows are added on it too.
            var towns = await Region.Read(_reader, Add, NamespaceLimit, _stop.Token);
            if (_stop.IsCancellationRequested) return;   // the window has closed
            _heading.Text = Summary(towns);
            _log.Write($"{towns.Count} namespaces read in {time.Elapsed.TotalSeconds:F1} s. {_heading.Text}");
            var drawn = await LayOut(towns);
            if (_stop.IsCancellationRequested) return;
            SetUpCities();
            if (drawn) await Count();
        }
        catch (Exception e)
        {
            if (_stop.IsCancellationRequested) return;
            _heading.Text = $"Couldn't read this device: {e.Message}";
            _log.Write($"read failed: {e}");
            SetUpCities();
        }
    }

    async Task<bool> LayOut(IReadOnlyList<Town> towns)
    {
        var time = Stopwatch.StartNew();
        CityMap city;
        string plan;
        Search search;
        try
        {
            (city, plan, search) = await Task.Run(() =>
            {
                _device = Dice.Device(MachineId());
                var map = CityMap.Lay(towns, _device.Value, _stop.Token);
                _ = map.Sights;   // worked out here, and not when it's drawn
                return (map, map.Fingerprint(), new Search(map));
            });
        }
        catch (Exception e)   // the list is still there without it
        {
            if (!_stop.IsCancellationRequested) _log.Write($"the city couldn't be laid out: {e}");
            return false;
        }
        if (_stop.IsCancellationRequested) return false;
        int Of(Kind kind) => city.Settlements.Count(s => s.Kind == kind);
        _log.Write($"city laid out in {time.Elapsed.TotalSeconds:F1} s: {Count(Of(Kind.City), "city", "cities")}, {Count(Of(Kind.Town), "town", "towns")}, "
            + $"{Count(Of(Kind.Village), "village", "villages")}, {Count(city.Settlements.Sum(s => s.Districts.Sum(d => d.Buildings.Count)), "building", "buildings")}. Plan {plan}");
        City = city;
        foreach (var s in city.Settlements) foreach (var d in s.Districts) foreach (var b in d.Buildings) _homes[b] = (s, d);
        try
        {
            time.Restart();
            var slow = Drawing.IsSoftware(RenderingServer.GetVideoAdapterName());
            LookAtClock();   // so that it's there in the right light
            _city.Build(city, _threeD, slow);
            var biggest = city.Settlements.MaxBy(s => s.Town.Classes.Count)!;
            _city.Look(new Vector2(biggest.Centre.X, biggest.Centre.Y), 50);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (_stop.IsCancellationRequested) return false;
            _log.Write($"city drawn in {(_threeD ? "3D" : "2D")} in {time.Elapsed.TotalSeconds:F1} s: {_city.Pieces:N0} models");
            _finder.Open(search);
            return true;
        }
        catch (Exception e)
        {
            _log.Write($"the city couldn't be drawn: {e}");
            return false;
        }
    }

    // Counts each class's instances, which decides the size of its building (statement 12).
    async Task Count()
    {
        _census = new Census(_reader, _homes.Select(h => (h.Value.place.Town.Path, h.Key)).ToList()) { Fresh = Fresh, Often = Often };
        _crews = new Crews(City!, _city.Still);
        Construct();
        StartTransit();
        StartTraffic();
        Follow();
        _ = Task.Run(() => _pulse.Run(_snapshots.Enqueue, _stop.Token));
        StartWeather();
        LookForTrouble();
        try
        {
            // On a thread of its own: on this one, every class would wait for the next frames.
            var (time, tallies) = (Stopwatch.StartNew(), _tallies);   // a saved city may be open by the time it's done
            await Task.Run(() => _census.Run((building, tally) => _counted.Enqueue((building, tally)), _stop.Token));
            if (_stop.IsCancellationRequested) return;
            TakeCounts();
            _log.Write($"counting took {time.Elapsed.TotalSeconds:F0} s: {tallies.Values.Count(t => t.Count != null):N0} classes counted, {tallies.Values.Count(t => t.Problem != null):N0} couldn't be, and {tallies.Values.Count(t => t is { Count: null, Problem: null }):N0} never are");
            await Task.Run(() => _census.Again((building, tally) => _counted.Enqueue((building, tally)), _stop.Token));
        }
        catch (OperationCanceledException) { }   // the window has closed
    }

    void Follow()
    {
        if (_census != null) _census.Middle = (_city.Middle.X, _city.Middle.Y);
        if (_crews != null) _crews.Middle = (_city.Middle.X, _city.Middle.Y);
        if (_emergency != null) _emergency.Middle = _garbage.Middle = (_city.Middle.X, _city.Middle.Y);
    }

    void TakeCounts()
    {
        if (_saved != null) return;   // they're for the live city, when it's back
        while (_counted.TryDequeue(out var c))
        {
            NoteChange(c.building, c.tally);
            if (City!.Removed.Contains(c.building)) continue;
            Expect(c.building, c.tally);
            _tallies[c.building] = c.tally;
            if (c.building == _visited) Compare(c.tally);
            _city.Close(c.building, c.tally.Problem?.Mark);
            if (c.tally.Count is not { } n) continue;   // a read that fails later on leaves the building as it is
            // The first count is the size it has. After that, a crew changes it.
            if (_sized.Add(c.building)) _city.Resize(c.building, Art.Size(n));
            else _crews!.Call(c.building, _city.SizeOf(c.building), Art.Size(n, _city.SizeOf(c.building)));
        }
        if (_awaited is { } b && _tallies.ContainsKey(b)) Arrive(b, _direct);
    }

    public override void _Process(double delta)
    {
        if (_saved != null) { Stand(delta); return; }
        if (_census == null || _crews == null) { TakeCounts(); return; }
        if (Pause(Away(this))) return;
        WatchClock(delta);
        TakeReadings();
        TakeCounts();
        while (_snapshots.TryDequeue(out var s)) foreach (var watch in _watching) watch(s);
        _crews.Advance(delta, _city.Resize);
        var moving = _crews.Pieces.ToList();
        if (Drive(delta) is { } taxi) moving.Add(taxi);
        foreach (var some in _moving) moving.AddRange(some(delta));
        if (_city.Visible) _city.Move(moving, delta);
    }
    // What else moves: each gets the seconds since the last time, and says where its pieces are now. Never called while the app is in the background.
    readonly List<Func<double, IEnumerable<Piece>>> _moving = [];

    // What runs on the device, every 2 seconds. Each of these gets every snapshot, on Godot's thread.
    internal static Func<IReadOnlyList<Proc>> Processes = Pulse.Windows;   // the tests change it
    readonly Pulse _pulse = new(Processes);
    readonly System.Collections.Concurrent.ConcurrentQueue<Snapshot> _snapshots = [];
    readonly List<Action<Snapshot>> _watching = [];

    // In the background nothing is read, moves or is drawn, and the window looks only a few times a second whether it's in use again.
    bool Pause(bool away)
    {
        if (away == _census!.Paused) return away;
        Rest(away);
        (_city.Paused, Engine.MaxFps) = (away, away ? 4 : _pace);
        _log.Write((away ? "paused: minimised or in the background" : "goes on") + $" ({Frames()})");
        return away;
    }
    // Everything that reads the device stops, or goes on: in the background, and while a saved city is open.
    void Rest(bool still)
    {
        (_census!.Paused, _pulse.Paused, _meter.Paused) = (still, still, still);
        _patrol?.Paused = still;
        Changes?.Paused = still;
        if (still) return;
        _back = Stopwatch.GetTimestamp();   // what changed before this isn't news
        WaitForWeather();
    }

    // Every frame is the whole window, which without a graphics card the processor draws (statement 51).
    string Frames()
    {
        var (frames, city, moves, at) = (Engine.GetFramesDrawn(), _city.Draws, _city.Moves, Time.GetTicksMsec() / 1e3);
        var said = $"{frames - _frames.all} frames drawn in {at - _frames.at:0} s, {city - _frames.city} of them for the city, and what moves was put {moves - _frames.moves} times";
        _frames = (frames, city, moves, at);
        return said;
    }
    (int all, int city, int moves, double at) _frames;
    readonly int _pace = Engine.MaxFps;

    // The sign over the city: the class whose building is under the pointer, or the namespace whose ground is closed off.
    void PutUpSign(Building? b, Settlement? closed)
    {
        var sign = GetNode<Control>("%Sign");
        var transit = TransitSign(b, closed);
        sign.Visible = b != null || closed != null || transit != null;
        if (transit != null) sign.GetNode<Label>("Text").Text = transit;
        else if (b != null) sign.GetNode<Label>("Text").Text = $"{Named(b.Class)}\n{_homes[b].place.Town.Path}, {_homes[b].district.Name}\n{Residents(b)}{Work(b)}{Facts(b)}{Busy(b)}{(_saved != null ? $"\nThat was {Then}" : !CanGoIn(b) ? "" : !Opens(b) ? "\nClick to see its properties" : "\nClick to go inside")}{Wrong(b)}";
        else if (closed?.Town.Problem is { } p) sign.GetNode<Label>("Text").Text = $"{closed.Town.Path}\n{Whole(p)}";
    }

    internal string Residents(Building b) => !_tallies.TryGetValue(b, out var t) ? "Not counted yet"
        : t.Problem is { } p ? Whole(p)
        : t.Count is not { } n ? "Never counted: it's abstract, it links other classes, or reading it is slow or has side effects"
        : n >= Art.Top ? $"{Art.Top:N0} instances or more" : Count(n, "instance", "instances");

    // What has been counted can be chosen. A class with no instances has nobody inside, and one that's never counted or can't be read has nobody to
    // show: their buildings stay shut, and the panel tells what an instance would say.
    bool CanGoIn(Building b) => _saved != null ? _homes.ContainsKey(b) : _tallies.TryGetValue(b, out var t) && (t.Problem != null || t.Count is not { } n || n <= Art.Holds(_city.SizeOf(b)));
    bool Opens(Building b) => b != _city.Landmark && _tallies[b] is { Problem: null, Count: > 0 };

    // The view flies to the building while its residents are read, and then it opens. The panel takes the place of the list.
    const int Linked = 5000;   // instances of an association, at most
    async void GoIn(Building b, bool atOnce = false)
    {
        if (!CanGoIn(b)) return;
        _awaited = null;
        if (_saved != null) { GoInSaved(b, atOnce); return; }
        EndTour();
        LeaveMetro();
        _alarms?.Close();   // its panel goes there
        // A crew may change the building's size while it's read: the user is in the one that they chose.
        var (visit, ns, size) = (++_visits, _homes[b].place.Town.Path, _city.SizeOf(b));
        var most = Art.Holds(size);
        GetNode<Control>("%Sign").Hide();
        _region.Hide();
        Enter(b, ns);
        Visit(b);
        try
        {
            _city.GoIn(b, atOnce, size);
            if (_tallies[b] is var t && (most == 0 || t.Problem != null || t.Count == null))
            {
                var (shape, unread) = await Region.Get(s => _reader.Shape(ns, b.Class, s), ClassLimit, _stop.Token);
                if (_stop.IsCancellationRequested || visit != _visits) return;
                if (unread != null) _log.Write($"{ns}:{b.Class}, its properties: {Text(unread)} ({unread.Reason})");
                if (t is { Problem: null, Count: not null })
                {
                    if (unread != null) { _inside.Say(Whole(unread)); return; }
                    _inside.FurnishEmpty(shape!);
                    Told(new([], null), t.Since);
                }
                else
                {
                    var why = t.Problem is { } p ? $"{Text(p)}\n{p.Reason}" : "CIM City never reads this class, because it's abstract, it links other classes, or reading it is slow or has side effects.";
                    if (unread != null) why += $"\n\nIts properties can't be read either. {Text(unread)}\n{unread.Reason}";
                    _inside.FurnishShut($"In the building: it stays shut. {why}", shape);
                    Told(null, t.Since);
                }
                await Link(b, ns, visit);
                return;
            }
            var since = Stopwatch.GetTimestamp();
            if (await Read(b, ns, visit, size) is not { } read) return;
            if (read.Problem is { } problem) { _inside.Say(Whole(problem)); return; }
            if (read.Residents!.Count == 0) { _inside.Say("Nobody lives here any more: the class has no instances now."); return; }
            if (read.Residents.Count > most) { _inside.Say($"The class has more than {most} instances now, so it's moving to a bigger building. Try again in a few minutes."); return; }
            if (await Furnish(b, ns, visit, size, read, null)) { Told(read, since); await Link(b, ns, visit); }
        }
        catch (OperationCanceledException) { }   // the window has closed
        catch (Exception e)
        {
            _log.Write($"{b.Class}: the inside couldn't be drawn: {e}");
            if (visit == _visits) _inside.Say($"Couldn't draw this: {e.Message}");
        }
    }

    void Enter(Building b, string ns) => _inside.Enter(b == _city.Landmark ? "The computer" : Names.Friendly(b.Class), b.Class, ns + Facts(b));   // the tower has no inside: the view goes to it, and the panel tells about it

    // All of a class's instances, or why there are none. Null when the user has left in the meantime.
    sealed record Found(IReadOnlyList<Resident>? Residents, Unreadable? Problem, bool Cut = false);
    async Task<Found?> Read(Building b, string ns, int visit, int size)
    {
        var most = Art.Holds(size);
        var (residents, problem) = await Region.Get(t => _reader.Residents(ns, b.Class, most + 1, t), Art.IsCrowd(size) ? CrowdLimit : ClassLimit, _stop.Token);
        if (_stop.IsCancellationRequested || visit != _visits) return null;
        var cut = false;
        if (most == Art.Most)   // nothing is too big for the biggest building: then these are only the first of them, and fewer when reading so many takes too long
        {
            if (problem != null)
            {
                _log.Write($"{ns}:{b.Class}, inside: {Text(problem)} ({problem.Reason}). Reading fewer");
                most = Art.Top;
                (residents, problem) = await Region.Get(t => _reader.Residents(ns, b.Class, most + 1, t), ClassLimit, _stop.Token);
                if (_stop.IsCancellationRequested || visit != _visits) return null;
            }
            if (cut = residents?.Count > most) residents = [.. residents!.Take(most)];
        }
        if (problem != null) _log.Write($"{ns}:{b.Class}, inside: {Text(problem)} ({problem.Reason})");
        return new(residents, problem, cut);
    }

    // Puts everyone into the building. again is called just before, once everything is known, and so nothing changes until then. False when the user has left.
    async Task<bool> Furnish(Building b, string ns, int visit, int size, Found read, Action? again)
    {
        var (tower, on, residents) = (b == _city.Landmark, CityView.ModelOf(b, size), read.Residents!);
        var (crowd, house) = (Art.IsCrowd(size), Art.Holds(size) <= House.Most);
        // For some classes another one says more about them, such as which are in use. Without it, nothing is said about that.
        IReadOnlyList<Resident>? linked = null;
        if ((crowd ? Crowd.Needs(b.Class) : house ? null : Story.Needs(b.Class)) is { } other)
        {
            (linked, var problem) = await Region.Get(t => _reader.Residents(ns, other, Linked, t), ClassLimit, _stop.Token);
            if (_stop.IsCancellationRequested || visit != _visits) return false;
            if (problem != null) _log.Write($"{ns}:{other}, for {b.Class}: {Text(problem)} ({problem.Reason})");
        }
        if (crowd)
        {
            // Sorting thousands takes a moment, so that isn't done on this thread.
            var (all, shop) = await Task.Run(() => { var c = new Crowd(b.Class, residents, linked, read.Cut); return (c, on.Trade != null ? new Shop(on, c, c.By) : null); }, _stop.Token);
            if (_stop.IsCancellationRequested || visit != _visits) return false;
            again?.Invoke();
            if (shop != null) _city.Furnish(shop);
            _inside.Furnish(all, shop);
            return true;
        }
        var flats = Art.HasRooms && on.Flats != null;
        if (!house) residents = Story.Sorted(b.Class, residents);
        var story = new Story(b.Class, residents, linked, house ? null : flats ? Flats.Holds(on) - residents.Count : 0, tower);
        Interior? home = !Art.HasRooms || tower ? null : flats ? new Flats(on, b.Class, [.. story.Residents.Select(r => r.Used)]) : new House(on, b.Class, residents);
        again?.Invoke();
        if (home != null) _city.Furnish(home);
        _inside.Furnish(story, residents, home, residents.Count > 1 && !tower ? new Crowd(b.Class, residents) : null, tower);
        return true;
    }

    // ---------- while the user is inside ----------

    Building? _visited;                     // whose panel is open
    (int? count, bool more, long since)? _told;   // what the panel says about how many there are, whether there are more, and when that was found out
    int? _said;                             // the number that the news is about

    void Visit(Building? b)
    {
        (_visited, _told, _said) = (b, null, null);
        _census?.Watched = null;
    }

    void Told(Found? read, long since)
    {
        (_told, _said) = ((read?.Residents?.Count, read?.Cut == true, since), null);
        _census?.Watched = _visited;
    }

    // The building the user is in was counted again. Nothing in it moves: the panel says that the number has changed, and the user can have it read again.
    void Compare(Tally tally)
    {
        if (_told is not { } told || _refreshing == _visits || tally.Since <= told.since || tally.Count is not { } now || now == _said) return;   // the same again leaves what came of a Refresh where it is
        if (tally.More && (told.more || told.count >= now)) return;   // there are so many that nobody knows whether it's another number
        _said = now;
        if (told.count == null) _inside.PutUpNews($"The class can be read now. It has {Many(now, tally.More)}.");
        else if (told.more ? now >= told.count : now == told.count) _inside.PutUpNews("");
        else _inside.PutUpNews($"The class has {Many(now, tally.More)} now. This is how it was when it was read, with {Many(told.count.Value, told.more)}.");
    }
    static string Many(int n, bool more) => more ? $"{n:N0} instances or more" : Count(n, "instance", "instances");

    // Reads the class again. What's in the building stays until that's done, and for good when it can't be.
    int _refreshing = -1;   // the visit in which that's going on
    async void Refresh()
    {
        if (_visited is not { } b || _told == null || _refreshing == _visits) return;
        // By now a crew may have given the building another size.
        var (visit, ns, size, since, atOnce) = (_visits, _homes[b].place.Town.Path, _city.SizeOf(b), Stopwatch.GetTimestamp(), _city.AtOnce);
        _refreshing = visit;
        var back = false;
        _inside.PutUpNews("Reading it again...", true);
        try
        {
            if (await Read(b, ns, visit, size) is not { } read) return;
            if (read.Problem is { } problem) { _inside.PutUpNews($"Couldn't read it again. {Text(problem)}\n{problem.Reason}"); return; }
            if (read.Residents!.Count == 0)
            {
                var (shape, unread) = await Region.Get(s => _reader.Shape(ns, b.Class, s), ClassLimit, _stop.Token);
                if (_stop.IsCancellationRequested || visit != _visits) return;
                ComeBack();
                if (unread != null) _inside.Say(Whole(unread)); else _inside.FurnishEmpty(shape!);
            }
            else if (read.Residents.Count > Art.Holds(size)) { _inside.PutUpNews("There isn't enough room for all its instances now. A crew is on its way to change the building, so try again in a moment."); return; }
            else
            {
                var question = _inside.Question;
                if (!await Furnish(b, ns, visit, size, read, ComeBack)) return;
                _inside.AskAgain(question);
            }
            _city.AtOnce = atOnce;
            Told(read, since);
            await Link(b, ns, visit);
        }
        catch (OperationCanceledException) { }   // the window has closed
        catch (Exception e)
        {
            _log.Write($"{b.Class}: the inside couldn't be drawn again: {e}");
            if (visit != _visits) return;
            if (back) _inside.Say($"Couldn't draw this: {e.Message}"); else _inside.PutUpNews($"Couldn't draw it again: {e.Message}");   // what was inside is still there, or it isn't
        }
        finally { if (_refreshing == visit) _refreshing = -1; }

        // The same building without anyone in it, in the same moment as they move in again.
        void ComeBack() { back = true; _city.GoIn(b, true, size); Enter(b, ns); }
    }

    // The buildings of the classes that a class is linked to.
    async Task Link(Building b, string ns, int visit)
    {
        var (links, unlinked) = await Region.Get(t => _reader.Links(ns, b.Class, t), ClassLimit, _stop.Token);
        if (_stop.IsCancellationRequested || visit != _visits) return;
        if (unlinked != null) { _log.Write($"{ns}:{b.Class}, its links: {Text(unlinked)} ({unlinked.Reason})"); return; }
        var near = _homes[b].place.Districts.SelectMany(d => d.Buildings).Where(h => !City!.Removed.Contains(h)).ToDictionary(h => h.Class, StringComparer.OrdinalIgnoreCase);
        _inside.Link([.. links!.Where(near.ContainsKey).Select(l => (Named(near[l].Class), near[l]))]);
    }

    void ComeOut()
    {
        _visits++;
        Visit(null);
        _inside.Close();
        _region.Show();
        _city.GoOut();
        _city.GrabFocus();
    }

    void Follow(Building b)
    {
        ComeOut();
        _city.Look(new Vector2(b.At.X, b.At.Y), 14);
    }

    // "Go direct" (statement 34): the user is in the building at once, or at the panel of one that stays shut, which says why.
    // The census counts what's in the middle of the view next, so a class that hasn't been counted yet opens a moment later.
    void GoDirect(Building b)
    {
        _finder.Close();
        if (_inside.Visible) ComeOut();
        _city.Look(new Vector2(b.At.X, b.At.Y), 14);
        _city.GrabFocus();
        Arrive(b, true);
    }

    void Arrive(Building b, bool atOnce)
    {
        (_awaited, _direct) = (null, atOnce);
        PutUpSign(b, null);
        GoIn(b, atOnce);
        if (_saved == null && !_tallies.ContainsKey(b)) _awaited = b;
    }
    bool _direct;   // no flight, once it's counted either

    public override void _ShortcutInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Keycode: Key.F } key || !key.IsCommandOrControlPressed()) return;
        GetViewport().SetInputAsHandled();
        _finder.Ask();
    }

    // The building of a class's row, once there's a city.
    Building? BuildingOf(TreeItem row) => City?.Settlements.FirstOrDefault(s => s.Town.Path == row.GetParent().GetText(0))?.Districts.SelectMany(d => d.Buildings).FirstOrDefault(b => b.Class == row.GetMetadata(0).AsString());

    // A row chosen in the list: the view goes there.
    void GoTo()
    {
        if (City == null || _region.GetSelected() is not { } row) return;
        var town = row.GetParent() == _region.GetRoot();
        var at = town ? City.Settlements.FirstOrDefault(s => s.Town.Path == row.GetText(0))?.Centre : BuildingOf(row)?.At;
        if (at is { } c) _city.Look(new Vector2(c.X, c.Y), town ? 50 : 14);
    }

    // 3D or 2D, from the adapter this copy got. False when it has started another copy in the right renderer instead.
    bool ChooseHowToDraw()
    {
        string adapter = RenderingServer.GetVideoAdapterName(), method = RenderingServer.GetCurrentRenderingMethod();
        var threeD = _threeD = Drawing.ThreeD(Settings.Choice, adapter);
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
        SetUpLight();
        SetUpWeather();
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
        AddRow(town, at);
        _log.Write($"{town.Path}: {(town.Problem is { } x ? $"{Text(x)} ({x.Reason})" : $"{town.Classes.Count} classes listed")}");
        if (town.InsideProblem is { } y && town.Problem == null) _log.Write($"{town.Path}, namespaces inside: {Text(y)} ({y.Reason})");
        _heading.Text = $"Reading this device's namespaces... {_order.Count:N0} so far";
    }

    TreeItem AddRow(Town town, int at)
    {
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
            c.SetText(0, Named(name));
            c.SetMetadata(0, name);
        }
        if (town.ProvidersProblem is { } z) _log.Write($"{town.Path}, its providers: {Text(z)} ({z.Reason})");
        return row;
    }

    // A double-click or Enter: a namespace folds or unfolds, the user goes into a house, and any other class is read.
    async void Open()
    {
        var row = _region.GetSelected();
        if (row == null) return;
        if (row.GetParent() == _region.GetRoot()) { row.Collapsed = !row.Collapsed; return; }
        if (BuildingOf(row) is { } home && CanGoIn(home)) { GoIn(home); return; }
        if (_saved != null) return;
        string ns = row.GetParent().GetText(0), name = row.GetMetadata(0).AsString();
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

    // Both names of a class, wherever one is shown (statement 6).
    static string Named(string name) => $"{Names.Friendly(name)}\n{name}";

    // The sign and the full reason, in lines short enough for the sign over the city.
    static string Whole(Unreadable u) => Whole(Text(u), u.Reason);
    static string Whole(string sign, string reason) => $"{sign}\n{Lines(reason)}".TrimEnd();
    internal static string Lines(string all, int most = 60)
    {
        var (text, line) = ("", 0);
        foreach (var word in all.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (line > 0 && line + word.Length > most) (text, line) = (text + "\n", 0);
            text += (line > 0 ? " " : "") + word;
            line += word.Length + 1;
        }
        return text;
    }

    static string Text(Unreadable u) => u.Mark == Mark.Fence ? u.Sign : $"Roadworks. {u.Sign}";

    static void Show(TreeItem row, Unreadable u) { row.SetText(1, Text(u)); Hover(row, u.Reason); }

    static void Hover(TreeItem row, string text) { row.SetTooltipText(0, text); row.SetTooltipText(1, text); }

    static string Count(int n, string one, string many) => $"{n:N0} {(n == 1 ? one : many)}";

    static string Summary(IReadOnlyList<Town> towns, int gone = 0)
    {
        int Marked(Mark m) => towns.Count(t => t.Problem?.Mark == m);
        var marked = string.Join(", ", new[] { (n: Marked(Mark.Fence), t: "fenced off"), (n: Marked(Mark.Roadworks), t: "under roadworks") }.Where(x => x.n > 0).Select(x => $"{x.n:N0} {x.t}"));
        return $"{Count(towns.Sum(t => t.Classes.Count) - gone, "class", "classes")} in {Count(towns.Count, "namespace", "namespaces")}{(marked == "" ? "" : $". {marked}.")}";
    }

    public override void _ExitTree()
    {
        if (_census != null) _log.Write($"closed ({Frames()})");
        _stop.Cancel();
        Caches.Remove(OS.GetUserDataDir());
    }
}
