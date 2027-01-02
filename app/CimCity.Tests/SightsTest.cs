// The city's own services, and how anything drives to them. No Godot here.
using System;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class SightsTest
{
    static Town Town(string path, int classes) => new(path, [.. Enumerable.Range(0, classes).Select(n => $"Win32_{(n % 3 == 0 ? "Service" : n % 3 == 1 ? "Disk" : "Network")}{n}")], null, null);
    static readonly CityMap Map = CityMap.Lay([Town("root", 12), Town(@"root\cimv2", 900), Town(@"root\a", 300), Town(@"root\b", 60), Town(@"root\c", 5), new Town(@"root\shut", [], new Unreadable(Mark.Fence, "Fenced off", "no entry"), null)], 7);

    [TestCase]
    public void TheBiggestPlaceHasEveryServiceAndOneWaterTower()
    {
        var big = Map.Sights.Services.Where(s => s.Place.Town.Path == @"root\cimv2").ToList();
        AssertThat(string.Join(" ", big.Select(s => s.Duty).Order())).IsEqual("Water Yard Hospital Police Fire Garbage");
        AssertThat(Map.Sights.Services.Count(s => s.Duty == Duty.Water)).IsEqual(1);
        AssertThat(Map.Sights.Services.Any(s => s.Place.Town.Path == @"root\a")).IsTrue();
        AssertThat(Map.Sights.Services.Any(s => s.Place.Kind == Kind.Village || s.Place.Town.Problem != null)).IsFalse();
    }

    // A class that's new needs a plot in the district of its subject. On a small device the city's own buildings took them all.
    [TestCase]
    public void ADistrictWithTwoParksKeepsOneForANewClass()
    {
        string[] about = ["Service", "Disk", "Network", "Printer", "Process"];
        foreach (var n in new[] { 40, 90, 150, 300, 900, 2000 })
        {
            var map = CityMap.Lay([Town("root", 12), new(@"root\cimv2", [.. Enumerable.Range(0, n).Select(c => $"Win32_{about[c % 5]}{c}")], null, null)], 7);
            var used = map.Sights.Ranks.Select(r => r.Plot).Concat(map.Sights.Services.Select(s => s.Plot)).ToHashSet();
            Console.WriteLine($"{n} classes: {string.Join(" ", map.Sights.Services.Select(s => s.Duty))}; parks {string.Join(" ", map.Settlements.SelectMany(s => s.Districts).Select(d => $"{d.Name} {d.Parks.Count(c => !used.Contains(c))}/{d.Parks.Count}"))}");
            if (n >= 150) AssertThat(map.Sights.Services.Count(s => s.Place.Town.Path == @"root\cimv2")).IsEqual(6);   // statements 23 to 27 need them all
            foreach (var d in map.Settlements.SelectMany(s => s.Districts)) if (d.Parks.Count > 1) AssertThat(d.Parks.Any(map.Sights.Free.Contains)).IsTrue();
        }
    }

    // Where nothing can be read there are none. Whoever drives then comes from the middle of the place, as the crews do.
    [TestCase]
    public void ADeviceThatCantBeReadHasNone()
    {
        var map = CityMap.Lay([new Town("root", [], new Unreadable(Mark.Fence, "Fenced off", "no entry"), null)], 3);
        AssertThat(map.Sights.Services.Count).IsEqual(0);
        AssertThat(map.Sights.Nearest(Duty.Hospital, new Cell(0, 0))).IsNull();
    }

    [TestCase]
    public void EachStandsOnASparePlotOfItsOwnBesideARoad()
    {
        var all = Map.Sights.Services.Select(s => s.Plot).Concat(Map.Sights.Ranks.Select(r => r.Plot)).ToList();
        AssertThat(all.Distinct().Count()).IsEqual(all.Count);
        var parks = Map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Parks).ToHashSet();
        foreach (var s in Map.Sights.Services) AssertThat(parks.Contains(s.Plot) && Map.Roads.Contains(s.Front) && Cell.Ways.Any(w => s.Plot + w == s.Front)).IsTrue();
        AssertThat(Map.Sights.Free.Count).IsEqual(parks.Count - all.Count);
        AssertThat(Map.Sights.Free.Overlaps(all)).IsFalse();
    }

    [TestCase]
    public void TheNearestOneServesAPlace()
    {
        var b = Map.Settlements.First(s => s.Town.Path == @"root\c").Districts[0].Buildings[0];
        var near = Map.Sights.Nearest(Duty.Police, b.At)!;
        double Far(Cell c) => Math.Pow(c.X - b.At.X, 2) + Math.Pow(c.Y - b.At.Y, 2);
        foreach (var s in Map.Sights.Services.Where(s => s.Duty == Duty.Police)) AssertThat(Far(near.Plot)).IsLessEqual(Far(s.Plot));
        var way = Lanes.Way(Map, near.Front, b.Front)!;
        AssertThat(way[0] == near.Front && way[^1] == b.Front).IsTrue();
        AssertThat(way.Zip(way.Skip(1)).All(s => Cell.Ways.Contains(s.Second - s.First) && Map.Roads.Contains(s.Second))).IsTrue();
    }
}
