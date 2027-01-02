// The building sites for what's new (statement 23) and the crews that they share with the buildings that change size, and how the city grows by a class. No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class SitesTest
{
    static Town Town(string path, int classes, string about = "Thing") => new(path, [.. Enumerable.Range(0, classes).Select(n => about + n)], null, null);
    static CityMap Lay() => CityMap.Lay([Town("root", 12), Town(@"root\big", 300)], 7);
    static readonly CityMap Map = Lay();
    static List<Building> Of(CityMap map) => map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings).ToList();
    static readonly int Truck = Art.Of("truck");

    sealed class Yard
    {
        public readonly Crews Crews;
        public readonly Sites Sites;
        public readonly List<(Building, int)> Resized = [];
        public Yard(CityMap map, bool still = false) => Sites = new(Crews = new(map, still));
        public List<Piece> Pieces => [.. Sites.Pieces(_ => 3)];
        public int Trucks => Crews.Pieces.Count(p => p.Model == Truck);
        public void Run(double seconds, Action? look = null)
        {
            for (var t = 0.0; t < seconds; t += .05) { Sites.Advance(.05); Crews.Advance(.05, (b, size) => Resized.Add((b, size))); look?.Invoke(); }
        }
    }

    [TestCase]
    public void ASiteOpensAtOnceAndACrewComesFromTheYardAndGoesBack()
    {
        var (yard, b) = (new Yard(Map), Of(Map).First(b => b.Class == "Thing200"));
        yard.Sites.Add(b, "notepad.exe");
        AssertThat(yard.Pieces.Any()).IsTrue();   // before a crew is there
        AssertThat(yard.Pieces.All(p => Math.Abs(p.X - b.At.X) < 1.6 && Math.Abs(p.Y - b.At.Y) < 1.6)).IsTrue();
        var way = new List<Piece>();
        double open = 0, empty = 0;
        yard.Run(200, () => { if (yard.Trucks > 0) way.Add(yard.Crews.Pieces.First(p => p.Model == Truck)); if (yard.Sites.All.Count > 0) open += .05; if (yard.Sites.All.Count > 0 && !yard.Sites.All[0].AtWork) empty += .05; });
        var home = Map.Sights.Nearest(Duty.Yard, b.At)!.Front;
        foreach (var p in new[] { way[0], way[^1] }) AssertThat(Math.Max(Math.Abs(p.X - home.X), Math.Abs(p.Y - home.Y))).IsLess(1f);
        AssertThat(open - empty).IsBetween(6, 20);      // long enough to be seen
        AssertThat(yard.Pieces.Any() || yard.Crews.Pieces.Any()).IsFalse();
        AssertThat(yard.Resized.Count).IsEqual(0);
    }

    [TestCase]
    public void TwoHundredNewProcessesAreOneSite()
    {
        var (yard, b) = (new Yard(Map), Of(Map)[3]);
        for (var n = 0; n < 200; n++) yard.Sites.Add(b, n % 2 == 0 ? "git.exe" : $"tool{n % 20}.exe");
        AssertThat(yard.Sites.All.Count).IsEqual(1);
        AssertThat(yard.Sites.On(b)!.Says).StartsWith("200 new: ");
        AssertThat(yard.Sites.On(b)!.Says.Length).IsLess(140);
        yard.Run(30, () => AssertThat(yard.Trucks).IsLessEqual(1));
    }

    [TestCase]
    public void TheSignSaysWhatIsNew()
    {
        var (yard, b) = (new Yard(Map), Of(Map)[3]);
        foreach (var name in new[] { "git.exe", "notepad.exe", "git.exe" }) yard.Sites.Add(b, name);
        AssertThat(yard.Sites.On(b)!.Says).IsEqual("3 new: git.exe (2), notepad.exe");
        yard.Sites.Add(Of(Map)[4], "", 2);
        AssertThat(yard.Sites.On(Of(Map)[4])!.Says).IsEqual("2 new instances");
        yard.Sites.Add(Of(Map)[5], "");
        AssertThat(yard.Sites.On(Of(Map)[5])!.Says).IsEqual("1 new instance");
    }

    // A class that always has something new keeps its site, and never more than one crew.
    [TestCase]
    public void TheCrewStaysWhileMoreKeepsComingButNotForever()
    {
        var (yard, b) = (new Yard(Map), Of(Map)[3]);
        var (t, longest, now, without) = (0.0, 0.0, 0.0, 0.0);
        yard.Run(400, () =>
        {
            if ((t += .05) % 2 < .05) yard.Sites.Add(b, "cmd.exe");
            AssertThat(yard.Trucks).IsLessEqual(1);
            now = yard.Sites.On(b)?.AtWork == true ? now + .05 : 0;
            longest = Math.Max(longest, now);
            if (yard.Sites.On(b) == null) without += .05;
        });
        AssertThat(longest).IsBetween(40, 70);
        AssertThat(without).IsLess(25);
    }

    // Half of the crews at least are there for either, and nobody waits for ever.
    [TestCase]
    public void NewThingsAndBuildingsThatChangeShareTheCrews()
    {
        var yard = new Yard(Map);
        var all = Of(Map);
        foreach (var b in all.Take(40)) yard.Crews.Call(b, 0, 3);
        foreach (var b in all.Skip(40).Take(20)) yard.Sites.Add(b, "");
        var (most, mostAtWork) = (0, 0);
        yard.Run(60, () => { most = Math.Max(most, yard.Trucks); mostAtWork = Math.Max(mostAtWork, yard.Sites.All.Count(s => s.AtWork)); });
        AssertThat(most).IsEqual(Crews.AtOnce);
        AssertThat(yard.Resized.Count).IsGreater(1);
        AssertThat(mostAtWork).IsGreater(0);
        yard.Run(1500);
        AssertThat(yard.Resized.Count).IsEqual(40);
        AssertThat(yard.Sites.All.Count).IsEqual(0);
    }

    [TestCase]
    public void OneCrewDoesBothForTheSameBuilding()
    {
        var (yard, b, trips, out_) = (new Yard(Map), Of(Map)[3], 0, false);
        yard.Crews.Call(b, 2, 3);
        yard.Sites.Add(b, "", 9);
        yard.Run(200, () => { if (yard.Trucks > 0 != out_ && (out_ = !out_)) trips++; });
        AssertThat(trips).IsEqual(1);
        AssertThat(yard.Resized.Count == 1 && yard.Resized[0] == (b, 3)).IsTrue();
    }

    // So many that they'd take all day are left out, but never a process.
    [TestCase]
    public void ThereIsALimitToTheSites()
    {
        var yard = new Yard(Map);
        var all = Of(Map);
        foreach (var b in all.Take(100)) yard.Sites.Add(b, "");
        AssertThat(yard.Sites.All.Count).IsEqual(Sites.Most);
        yard.Sites.Add(all[200], "cmd.exe");
        AssertThat(yard.Sites.On(all[200]) == null).IsFalse();
        var built = false;
        yard.Sites.Build(all[201], () => built = true);   // it stands there without one
        AssertThat(built && yard.Sites.On(all[201]) == null).IsTrue();
    }

    [TestCase]
    public void WithoutAnimationsNothingDrives()
    {
        var (yard, b) = (new Yard(Map, true), Of(Map)[30]);
        yard.Sites.Add(b, "cmd.exe");
        var where = new HashSet<(float, float)>();
        yard.Run(60, () => { foreach (var p in yard.Crews.Pieces) where.Add((p.X, p.Y)); });
        AssertThat(where.Count).IsEqual(1);
        AssertThat(yard.Sites.All.Count).IsEqual(0);
    }

    // ---------- the city grows ----------

    [TestCase]
    public void ANewClassGetsAFreePlotOfItsDistrict()
    {
        var map = Lay();
        var place = map.Settlements.Single(s => s.Town.Path == @"root\big");
        var (free, before, ranks) = (map.Sights.Free.ToHashSet(), Of(map).Count, map.Sights.Ranks.Select(r => r.Plot).Concat(map.Sights.Services.Select(s => s.Plot)).ToHashSet());
        var b = map.Grow(@"ROOT\big", "Newcomer")!;
        AssertThat(free.Contains(b.At) && !map.Sights.Free.Contains(b.At) && !ranks.Contains(b.At)).IsTrue();
        AssertThat(map.Roads.Contains(b.Front) && Cell.Ways.Contains(b.Front - b.At)).IsTrue();
        AssertThat(Of(map).Count).IsEqual(before + 1);
        AssertThat(place.Districts.Any(d => d.Parks.Contains(b.At))).IsFalse();
        AssertThat(map.Added.Count == 1 && map.Added[0].Building == b && map.Added[0].Place.Town.Path == place.Town.Path).IsTrue();
        AssertThat(place.Town.Classes.Contains("Newcomer")).IsTrue();
        AssertThat(map.Of(@"root\BIG", "newcomer") == b).IsTrue();
        AssertThat(map.Grow(@"root\big", "newcomer") == null).IsTrue();     // it's there already
        AssertThat(map.Grow(@"root\nowhere", "Newcomer") == null).IsTrue();
    }

    [TestCase]
    public void WithoutAFreePlotThereIsNoBuilding()
    {
        var map = Lay();
        var (built, n) = (0, 0);
        while (map.Grow("root", "Newcomer" + n++) != null) built++;
        AssertThat(built).IsBetween(1, 10);
        AssertThat(map.Settlements.Single(s => s.Town.Path == "root").Town.Classes.Contains("Newcomer" + (n - 1))).IsTrue();   // the list has it
        AssertThat(map.Added.Count).IsEqual(built);
    }

    // Statement 15. What Windows has comes before what other programs add, so that the next launch gives the new class the plot that it got while the app ran.
    // That can't be so for every class: a taxi rank or the city's own building may stand on that plot, or the district is full and is laid out again.
    [TestCase]
    public void AfterARelaunchANewClassIsInTheSamePlaceMostly()
    {
        (string, int)[] about = [("Service", 300), ("Disk", 210), ("Network", 170), ("Printer", 90), ("Process", 130)];
        List<Town> Towns(string? more) => [Town("root", 12), new(@"root\cimv2", [.. about.SelectMany(a => Enumerable.Range(0, a.Item2).Select(n => $"Win32_{a.Item1}{n}")), .. more == null ? [] : new[] { more }], null, null)];
        int same = 0, all = 0;
        for (var n = 0; n < 40; n++)
        {
            var name = $"Contoso_{about[n % 5].Item1}{n}";
            var map = CityMap.Lay(Towns(null), 7);
            if (map.Grow(@"root\cimv2", name) is not { } b) continue;
            var next = CityMap.Lay(Towns(name), 7);
            all++;
            if (next.Of(@"root\cimv2", name) != b) continue;
            same++;
            AssertThat(next.Fingerprint()).IsEqual(map.Fingerprint());   // and so is everything else
        }
        Console.WriteLine($"{all} of 40 get a plot, {same} of them the same one after a relaunch");
        AssertThat(same * 10).IsGreater(all * 6);
    }
}
