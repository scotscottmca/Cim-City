// The railway (#87, statement 36): what it joins comes from the namespaces and their providers, and it lies where there's room. No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class RailsTest
{
    static Town Town(string path, int classes, params string[] providers) =>
        new(path, [.. Enumerable.Range(0, classes).Select(n => $"Win32_Thing{n}")], null, null) { Providers = [.. providers.Select(p => new Provider(p, $"{{{p}}}", p + ".dll"))] };
    static Town Locked(string path) => new(path, [], new Unreadable(Mark.Fence, "Fenced off", "no entry"), null);

    // As big as a real Windows Server: 101 namespaces up to five deep, 8,491 classes, some of it locked, and providers that serve two or three places.
    internal static List<Town> Device()
    {
        var all = new List<Town>
        {
            Town("root", 11), Town(@"root\cimv2", 1281, "RegProv", "CIMWin32"), Town(@"root\cimv2\ms_409", 678), Town(@"root\WMI", 1479, "WMIProv"), Town(@"root\WMI\ms_409", 873),
            Town(@"root\DEFAULT", 14, "RegProv", "Consumers", "Mail"), Town(@"root\subscription", 12, "Consumers", "Mail"), Town(@"root\virtualization", 2), Town(@"root\virtualization\v2", 432, "Vmms"),
            Town(@"root\virtualization\v2\ms_409", 402), Town(@"root\HyperVCluster", 2), Town(@"root\HyperVCluster\v2", 208, "Vmms"), Town(@"root\StandardCimv2", 319), Town(@"root\StandardCimv2\ms_409", 318),
            Locked(@"root\SECURITY"), Locked(@"root\RSOP\User"), Town(@"root\RSOP", 4), Town(@"root\Microsoft", 2), Town(@"root\Microsoft\Windows", 2), Town(@"root\Microsoft\Windows\Storage", 152),
            Town(@"root\Microsoft\Windows\Storage\PT", 2, "Delegator"), Town(@"root\Microsoft\Windows\Storage\PT\Alt", 2, "Delegator"), Town(@"root\Microsoft\Windows\Defender", 15, "Protection"), Town(@"root\Microsoft\ProtectionManagement", 15, "Protection"),
        };
        for (var n = 0; all.Count < 101; n++) all.Add(Town(n % 2 == 0 ? $@"root\Microsoft\Windows\Part{n}" : $@"root\Microsoft\Windows\Part{n - 1}\ms_409", n % 7 == 0 ? 51 : 8 + n % 30));
        all[^1] = all[^1] with { Classes = [.. Enumerable.Range(0, 8491 - all.SkipLast(1).Sum(t => t.Classes.Count)).Select(n => $"Win32_Last{n}")] };
        return all;
    }
    static readonly Lazy<CityMap> Big = new(() => CityMap.Lay(Device(), Dice.Device("here")));
    static readonly Lazy<List<CityMap>> Made = new(() => [.. Enumerable.Range(0, 6).Select(n => CityMap.Lay(Device(), Dice.Device($"device {n}"))).Prepend(Big.Value)]);
    static List<CityMap> Several => Made.Value;

    [TestCase]
    public void AStationsOwnTrainStandsBesideTheRoadAndNotAcrossIt()
    {
        var map = CityMap.Lay(Device(), Dice.Device("here"));
        var runs = map.Rails.Lines.Where(l => l.Main).SelectMany(l => l.Runs).ToList();
        AssertThat(runs.Count(r => map.Roads.Contains(r.Way[1]))).IsLessEqual(runs.Count / 20);   // only where there's no other way out
    }

    [TestCase]
    public void EachNamespaceBelongsToTheOneItIsIn() =>
        AssertThat(string.Join(" ", Rails.Parents(["root", @"root\a", @"ROOT\A\b", @"root\lost\c", @"root\ab"]))).IsEqual("-1 0 1 0 0");

    // Statement 36: every settlement has a station, also one that's locked, and the main line goes to each of them from the one it's in.
    [TestCase]
    public void TheMainLineFollowsTheTreeToEverySettlement()
    {
        foreach (var map in Several)
        {
            AssertThat(map.Rails.Missing).IsEqual(0);
            AssertThat(map.Rails.Stations.Count).IsEqual(map.Settlements.Count);
            var parents = Rails.Parents([.. map.Settlements.Select(s => s.Town.Path)]);
            var runs = map.Rails.Lines.Where(l => l.Main).SelectMany(l => l.Runs).ToList();
            AssertThat(string.Join(" ", runs.Select(r => $"{r.Home.Place}>{r.To.Place}").Order())).IsEqual(string.Join(" ", parents.Select((p, n) => $"{n}>{p}").Where(t => !t.EndsWith(">-1")).Order()));
            foreach (var l in map.Rails.Lines.Where(l => l.Main)) AssertThat(l.Places.Skip(1).All(n => parents[n] == l.Places[0])).IsTrue();
        }
    }

    // Two places next to each other that aren't in one another have no run between them, and a place far from its parent still goes there.
    [TestCase]
    public void WhereThingsStandDoesNotDecideWhatIsJoined()
    {
        Town[] towns = [Town("root", 700), Town(@"root\a", 600), Town(@"root\a\in", 5), Town(@"root\b", 500), Town(@"root\b\in", 5)];
        var otherwise = 0;
        for (var n = 0; n < 20; n++)
        {
            var map = CityMap.Lay(towns, Dice.Device($"device {n}"));
            AssertThat(string.Join(" ", map.Rails.Lines.SelectMany(l => l.Runs).Select(r => $"{r.Home.Place}>{r.To.Place}").Order())).IsEqual("1>0 2>1 3>0 4>3");
            int Nearest(int p) => Enumerable.Range(0, 5).Where(o => o != p).MinBy(o => Math.Abs(map.Rails.Stations[o].Track.X - map.Rails.Stations[p].Track.X) + Math.Abs(map.Rails.Stations[o].Track.Y - map.Rails.Stations[p].Track.Y));
            if (Nearest(2) != 1 || Nearest(4) != 3) otherwise++;
        }
        AssertThat(otherwise).IsGreater(0);   // or this proves nothing
    }

    [TestCase]
    public void ExtraLinesJoinExactlyTheNamespacesThatShareAProvider()
    {
        foreach (var map in Several)
        {
            string Named(int n) => map.Settlements[n].Town.Path;
            var extra = map.Rails.Lines.Where(l => !l.Main).ToList();
            AssertThat(string.Join(" ", extra.Select(l => $"{string.Join("+", l.Providers.Select(p => p.Name))}:{string.Join(",", l.Places.Select(Named))}").Order(StringComparer.Ordinal))).IsEqual(string.Join(" ", new[]
            {
                @"Consumers+Mail:root\DEFAULT,root\subscription", @"Delegator:root\Microsoft\Windows\Storage\PT,root\Microsoft\Windows\Storage\PT\Alt", @"Protection:root\Microsoft\ProtectionManagement,root\Microsoft\Windows\Defender",
                @"RegProv:root\cimv2,root\DEFAULT", @"Vmms:root\HyperVCluster\v2,root\virtualization\v2"
            }));
            foreach (var l in extra)
            {
                // All of its places hang together, and no run goes anywhere else.
                var on = new HashSet<int> { l.Places[0] };
                for (var n = 0; n < l.Runs.Count; n++) foreach (var r in l.Runs) if (on.Contains(r.Home.Place) || on.Contains(r.To.Place)) { on.Add(r.Home.Place); on.Add(r.To.Place); }
                AssertThat(on.SetEquals(l.Places)).IsTrue();
            }
        }
    }

    // A provider's name isn't enough: its CLSID says whether it's the same one.
    [TestCase]
    public void TheSameNameIsNotTheSameProvider()
    {
        Town[] towns = [Town("root", 5), Town(@"root\a", 5) with { Providers = [new("P", "{1}"), new("Q")] }, Town(@"root\b", 5) with { Providers = [new("P", "{2}"), new("Other", "{1}")] }, Town(@"root\c", 5) with { Providers = [new("q")] }];
        AssertThat(string.Join(" ", Rails.Shared(towns).Select(l => string.Join(",", l.places) + l.providers.Single().Key))).IsEqual("1,2{1} 1,3Q");
    }

    // Each way is unbroken, and at both ends it runs along the platform.
    [TestCase]
    public void EveryRunGoesFromOnePlatformToTheOther()
    {
        foreach (var map in Several)
            foreach (var r in map.Rails.Lines.SelectMany(l => l.Runs))
            {
                AssertThat(r.Way[0] == r.Home.Track && r.Way[^1] == r.To.Track).IsTrue();
                foreach (var (a, b) in r.Way.Zip(r.Way.Skip(1))) AssertThat(Cell.Ways.Contains(b - a)).IsTrue();
                foreach (var (at, pair) in Tracks.Along(r.Way)) AssertThat((map.Rails.Track[at] & pair) != 0).IsTrue();
                AssertThat(Tracks.Along(r.Way).Count()).IsEqual(r.Way.Count);   // no train turns round on the way
                // It passes no other station, and the main line comes into a place on one side and goes on from the other.
                AssertThat(r.Way.Skip(1).SkipLast(1).Any(c => map.Rails.Stations.Any(s => s.Track == c))).IsFalse();
            }
    }

    [TestCase]
    public void TrackNeverLiesOnAPlotOrAlongARoad()
    {
        var crossings = 0;
        foreach (var map in Several)
        {
            var plots = map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Parks.Concat(d.Buildings.Select(b => b.At))).ToHashSet();
            foreach (var (c, joins) in map.Rails.Track)
            {
                AssertThat(plots.Contains(c)).IsFalse();
                if (!map.Roads.Contains(c)) continue;
                crossings++;
                AssertThat(joins).IsEqual(map.Runs(c) == 0 ? Tracks.EastWest : map.Runs(c) == 1 ? Tracks.NorthSouth : -1);   // straight on, over a straight piece
            }
            foreach (var s in map.Rails.Stations)
            {
                AssertThat(plots.Contains(s.Plot) || map.Roads.Contains(s.Plot) || map.Rails.Track.ContainsKey(s.Plot)).IsFalse();
                AssertThat(map.Roads.Contains(s.Front) && Cell.Ways.Contains(s.Front - s.Plot)).IsTrue();
                AssertThat(Cell.Ways.Contains(s.Track - s.Plot) && !map.Roads.Contains(s.Track)).IsTrue();
            }
        }
        AssertThat(crossings).IsGreater(10);
    }

    // Two parts of the main line never use the same rails: from a place inside another one, it goes there and not past it.
    [TestCase]
    public void LinesShareNoRailsOfTheMainLine()
    {
        foreach (var map in Several)
        {
            var laid = new Dictionary<(Cell, int), RailLine>();
            foreach (var l in map.Rails.Lines.Where(l => l.Main))
                foreach (var r in l.Runs)
                    foreach (var on in Tracks.Along(r.Way).SkipLast(1).Skip(1))   // but not at the platforms, where they meet
                        AssertThat(laid.TryAdd(on, l) || laid[on] == l).IsTrue();
        }
    }

    [TestCase]
    public void TheSameDeviceGivesTheSameRailway()
    {
        static string Plan(CityMap m) => string.Concat(m.Rails.Track.OrderBy(t => t.Key).Select(t => $"{t.Key}{t.Value}")) + string.Join("|", m.Rails.Lines.SelectMany(l => l.Runs).Select(r => $"{r.Home.Place}{r.To.Place}"));
        AssertThat(Plan(CityMap.Lay(Device(), Dice.Device("here")))).IsEqual(Plan(Big.Value));
        var turned = Device().Select(t => t with { Providers = [.. t.Providers.Reverse()], Classes = [.. t.Classes.Reverse()] }).ToList();
        AssertThat(CityMap.Lay(turned, Dice.Device("here")).Fingerprint()).IsEqual(Big.Value.Fingerprint());
    }

    [TestCase]
    public void ADeviceWithOneNamespaceHasNoRailway() => AssertThat(CityMap.Lay([Town("root", 60)], 1).Rails.Stations.Count).IsEqual(0);

    [TestCase]
    public void ABigDeviceIsLaidOutFast()
    {
        _ = Big.Value;
        var time = System.Diagnostics.Stopwatch.StartNew();
        CityMap.Lay(Device(), Dice.Device("elsewhere"));
        Console.WriteLine($"101 namespaces laid out in {time.Elapsed.TotalSeconds:F2} s");
        AssertThat(time.Elapsed.TotalSeconds).IsLess(4);
    }
}
