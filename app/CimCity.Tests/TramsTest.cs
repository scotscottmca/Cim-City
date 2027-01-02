// The trams (#87, statement 37): a line from a CIM_* class to what descends from it, along the streets. No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class TramsTest
{
    // A namespace with families of these sizes, and some classes without one.
    static (Town town, List<Fact> facts) Place(string path, int others, params (string ancestor, int size)[] families)
    {
        var facts = families.SelectMany(f => Enumerable.Range(0, f.size).Select(n => new Fact($"Win32_{f.ancestor}{n}", n % 3 == 2 ? $"Win32_{f.ancestor}{n - 1}" : "CIM_" + f.ancestor, null)).Prepend(new Fact("CIM_" + f.ancestor, "CIM_Top", null)))
            .Append(new Fact("CIM_Top", null, null)).Concat(Enumerable.Range(0, others).Select(n => new Fact($"Win32_Disk{n}", null, null))).ToList();
        return (new Town(path, [.. facts.Select(f => f.Class)], null, null), facts);
    }
    static readonly (Town town, List<Fact> facts) Big = Place(@"root\cimv2", 300, ("StatisticalInformation", 474), ("Setting", 34), ("LogicalElement", 32), ("Dependency", 26), ("ElementSetting", 20), ("Action", 11), ("Two", 2));
    static readonly Lazy<CityMap> Map = new(() => CityMap.Lay([new Town("root", ["A", "B"], null, null), Big.town], Dice.Device("here")));
    static Trams Laid(CityMap map, List<Fact> facts) { var trams = new Trams(map); trams.Add(map.Settlements[1], facts); return trams; }
    static readonly Lazy<Trams> Lines = new(() => Laid(Map.Value, Big.facts));

    [TestCase]
    public void AClassBelongsToTheNearestCimClassAboveIt()
    {
        List<Fact> facts = [new("CIM_A", null, null), new("CIM_B", "CIM_A", null), new("Win32_1", "CIM_A", null), new("Win32_2", "Win32_1", null), new("win32_3", "cim_b", null), new("Win32_4", "CIM_B", null), new("Win32_5", "CIM_B", null),
            new("Win32_6", "CIM_Gone", null), new("Win32_7", "Win32_Top", null), new("Win32_Top", null, null), new("MSFT_8", "Win32_2", null), new("CIM_C", "CIM_A", null)];
        AssertThat(string.Join("; ", Trams.Families(facts).Select(f => $"{f.ancestor}: {string.Join(" ", f.family)}"))).IsEqual("CIM_A: MSFT_8 Win32_1 Win32_2; CIM_B: win32_3 Win32_4 Win32_5");
    }

    [TestCase]
    public void TheBiggestFamiliesHaveALine() =>
        AssertThat(string.Join(" ", Lines.Value.Lines.Select(l => $"{l.Ancestor}:{l.Family.Count}"))).IsEqual("CIM_StatisticalInformation:474 CIM_Setting:34 CIM_LogicalElement:32 CIM_Dependency:26 CIM_ElementSetting:20");

    // It joins the ancestor to its own descendants: the first stop is beside the one, and every other one is near some of the rest.
    [TestCase]
    public void ALineJoinsAnAncestorToItsDescendantsOnly()
    {
        var parents = Big.facts.ToDictionary(f => f.Class, f => f.Parent);
        foreach (var l in Lines.Value.Lines)
        {
            foreach (var b in l.Family)
            {
                var up = parents[b.Class];
                while (up != null && up != l.Ancestor) up = parents[up];
                AssertThat(up).IsEqual(l.Ancestor);
            }
            AssertThat(l.Served.All(l.Family.Contains)).IsTrue();
            static int Far(Cell a, Cell b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            var home = Map.Value.Settlements[1].Districts.SelectMany(d => d.Buildings).Single(b => b.Class == l.Ancestor);
            AssertThat(Far(home.At, l.Stops[0])).IsLess(5);
            AssertThat(l.Stops.Count).IsBetween(2, Trams.Most);
            foreach (var s in l.Stops.Skip(1)) AssertThat(l.Served.Any(b => Far(b.At, s) <= Trams.Reach)).IsTrue();
            AssertThat(Lines.Value.LinesOf(home).Contains(l) && Lines.Value.LinesOf(l.Family[^1]).Contains(l)).IsTrue();
        }
    }

    [TestCase]
    public void ItsRailsLieOnTheStreetsInOnePiece()
    {
        foreach (var (c, joins) in Lines.Value.Track)
        {
            AssertThat(Map.Value.Roads.Contains(c)).IsTrue();
            if (Cell.Ways.Count(w => Map.Value.Roads.Contains(c + w)) == 1) continue;   // the end of a street, where it turns back
            for (var w = 0; w < 4; w++) for (var o = w + 1; o < 4; o++) if ((joins & Tracks.Pair(w, o)) != 0) AssertThat(Map.Value.Roads.Contains(c + Cell.Ways[w]) && Map.Value.Roads.Contains(c + Cell.Ways[o])).IsTrue();
        }
        foreach (var l in Lines.Value.Lines)
        {
            var way = l.Legs.SelectMany((leg, n) => n == 0 ? leg : leg.Skip(1)).ToList();
            foreach (var (a, b) in way.Zip(way.Skip(1))) AssertThat(Cell.Ways.Contains(b - a)).IsTrue();
            AssertThat(way[0] == l.Stops[0] && way[^1] == l.Stops[^1]).IsTrue();
            foreach (var s in l.Stops) AssertThat(way.Contains(s) && Map.Value.Runs(s) != null).IsTrue();
            foreach (var leg in l.Legs) AssertThat(Tracks.Along(leg).Count()).IsEqual(leg.Count);   // it turns back only where a leg ends
        }
    }

    [TestCase]
    public void TheSameClassesGiveTheSameLines()
    {
        static string Plan(Trams t) => string.Concat(t.Track.OrderBy(r => r.Key).Select(r => $"{r.Key}{r.Value}")) + string.Join("|", t.Lines.Select(l => l.Ancestor + string.Concat(l.Stops)));
        AssertThat(Plan(Laid(Map.Value, [.. Big.facts.AsEnumerable().Reverse()]))).IsEqual(Plan(Lines.Value));
    }

    [TestCase]
    public void AVillageHasOneLineAndAPlaceWithoutFamiliesHasNone()
    {
        var (town, facts) = Place(@"root\v", 2, ("A", 9), ("B", 8));
        AssertThat(Laid(CityMap.Lay([new Town("root", ["A"], null, null), town], 1), facts).Lines.Count).IsEqual(1);
        (town, facts) = Place(@"root\v", 9, ("A", 2));
        AssertThat(Laid(CityMap.Lay([new Town("root", ["A"], null, null), town], 1), facts).Lines.Count).IsEqual(0);
    }
}
