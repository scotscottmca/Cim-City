// The metro (#87, statement 35): a station for each WMI provider, and its line to the classes that it answers for. No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class MetroTest
{
    static readonly (string name, int serves)[] Real = [("WmiPerfInst", 470), ("CIMWin32", 174), ("MSIProv", 60), ("SECRCW32", 13), ("cimwin32A", 13), ("DFSProvider", 3), ("SessionProvider", 1)];
    static readonly List<Fact> Facts = [.. Real.SelectMany(p => Enumerable.Range(0, p.serves).Select(n => new Fact($"Win32_{p.name}{n}", null, n % 2 == 0 ? p.name : p.name.ToUpperInvariant()))), .. Enumerable.Range(0, 400).Select(n => new Fact($"CIM_Plain{n}", null, null))];
    static readonly Town Town = new(@"root\cimv2", [.. Facts.Select(f => f.Class)], null, null) { Providers = [new("CIMWin32", "{1}", "cimwin32.dll"), new("MSIProv", "{2}", "msiprov.dll"), new("Idle", "{3}")] };
    static readonly Lazy<CityMap> Map = new(() => CityMap.Lay([new Town("root", ["A", "B"], null, null), Town], Dice.Device("here")));
    static Metro Laid(List<Fact> facts) { var metro = new Metro(Map.Value); metro.Add(Map.Value.Settlements[1], facts); return metro; }
    static readonly Lazy<Metro> Lines = new(() => Laid(Facts));

    [TestCase]
    public void EachProviderHasAStation()
    {
        AssertThat(string.Join(" ", Lines.Value.Lines.Select(l => $"{l.Provider.Name}:{l.Serves.Count}:{l.Provider.File}"))).IsEqual("WMIPERFINST:470: CIMWin32:174:cimwin32.dll MSIProv:60:msiprov.dll CIMWIN32A:13: SECRCW32:13: DFSPROVIDER:3: SessionProvider:1:");
        AssertThat(Lines.Value.Lines.Select(l => l.Street).Distinct().Count()).IsEqual(Real.Length);
        foreach (var l in Lines.Value.Lines)
        {
            AssertThat(Map.Value.Runs(l.Street)).IsNotNull();
            AssertThat(Map.Value.Roads.Contains(l.Street + Cell.Ways[l.Side])).IsFalse();   // on the pavement, and not in the way of a street
            AssertThat(Map.Value.Sights.Boards.Values.Contains(l.Street)).IsFalse();
        }
    }

    // A line goes from a provider's station to the buildings of its own classes, to all of them, and nowhere else.
    [TestCase]
    public void ALineJoinsAProviderToItsOwnClasses()
    {
        foreach (var l in Lines.Value.Lines)
        {
            AssertThat(string.Join(" ", l.Serves.Select(b => b.Class).Order())).IsEqual(string.Join(" ", Facts.Where(f => l.Provider.Name.Equals(f.Provider, StringComparison.OrdinalIgnoreCase)).Select(f => f.Class).Order()));
            var on = new HashSet<int> { 0 };
            foreach (var (from, to) in l.Ways) AssertThat(on.Contains(from) && on.Add(to)).IsTrue();
            AssertThat(on.Count).IsEqual(l.Serves.Count + 1);
            foreach (var b in l.Serves) AssertThat(Lines.Value.Of(b) == l).IsTrue();
        }
        AssertThat(Lines.Value.Of(Map.Value.Settlements[1].Districts.SelectMany(d => d.Buildings).First(b => b.Class.StartsWith("CIM_Plain")))).IsNull();
    }

    [TestCase]
    public void TheSameClassesGiveTheSameMetro()
    {
        static string Plan(Metro m) => string.Join("|", m.Lines.Select(l => $"{l.Provider.Name}{l.Street}{l.Side}{l.Colour}{string.Concat(l.Ways)}"));
        AssertThat(Plan(Laid([.. Facts.AsEnumerable().Reverse()]))).IsEqual(Plan(Lines.Value));
    }

    [TestCase]
    public void ThePointerFindsTheNearestLine()
    {
        var l = Lines.Value.Lines[1];
        var (x, y) = l.Point(7);
        AssertThat(Metro.Under([l], x + .1, y, .5) == l).IsTrue();
        AssertThat(Metro.Under([l], x + 500, y, .5)).IsNull();
        AssertThat(Metro.Longest(l).Length).IsGreater(3);
    }
}
