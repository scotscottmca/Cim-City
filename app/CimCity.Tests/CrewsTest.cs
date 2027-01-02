// The crews that change a building's size (statement 13). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class CrewsTest
{
    static readonly CityMap Map = CityMap.Lay([new Town("root", Enumerable.Range(0, 90).Select(n => "Thing" + n).ToList(), null, null)], 7);
    static readonly List<Building> All = Map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings).ToList();
    static readonly int Truck = Art.Of("truck");

    // Lets the crews go on for this long, a frame at a time, and calls look after each one.
    static List<(Building, int band)> Run(Crews crews, double seconds, Action? look = null)
    {
        var done = new List<(Building, int)>();
        for (var t = 0.0; t < seconds; t += .05) { crews.Advance(.05, (b, band) => done.Add((b, band))); look?.Invoke(); }
        return done;
    }

    [TestCase]
    public void ACrewDrivesThereChangesTheBuildingAndDrivesBack()
    {
        var crews = new Crews(Map);
        var home = Map.Settlements[0].Centre;   // this town has no room for a yard. SitesTest has one that does
        var b = All.MaxBy(b => Math.Abs(b.Front.X - home.X) + Math.Abs(b.Front.Y - home.Y))!;
        crews.Call(b, 0, 4);
        var way = new List<Piece>();
        var atWork = 0;
        var changes = new List<(Building, int)>();
        while (way.Count < 4000)
        {
            crews.Advance(.05, (x, band) => { changes.Add((x, band)); AssertThat(crews.Pieces.Count()).IsGreater(1); });   // it changes while they work
            if (!crews.Pieces.Any()) break;
            way.Add(crews.Pieces.Single(p => p.Model == Truck));
            if (crews.Pieces.Count() > 1) atWork++;
        }
        AssertThat(changes.Count == 1 && changes[0] == (b, 4)).IsTrue();
        AssertThat(atWork * .05).IsBetween(4, 15);   // long enough to be seen
        static double Far(Piece p, Cell c) => Math.Max(Math.Abs(p.X - c.X), Math.Abs(p.Y - c.Y));
        AssertThat(Far(way[0], home)).IsLess(1.0);
        AssertThat(Far(way[^1], home)).IsLess(1.0);
        AssertThat(way.Min(p => Far(p, b.Front))).IsLess(.5);
        // On a road all the way, without a jump, and facing the way it goes.
        foreach (var p in way) AssertThat(Map.Roads.Contains(new Cell((int)MathF.Round(p.X), (int)MathF.Round(p.Y)))).IsTrue();
        int backwards = 0;
        for (var n = 1; n < way.Count; n++)
        {
            float x = way[n].X - way[n - 1].X, y = way[n].Y - way[n - 1].Y;
            AssertThat(MathF.Sqrt(x * x + y * y)).IsLess(.4f);
            var ahead = Cell.Ways[(way[n].Turn + 2) % 4];   // it faces south in its file
            if (x * ahead.X + y * ahead.Y < -.01f) backwards++;
        }
        AssertThat(backwards).IsEqual(0);
    }

    [TestCase]
    public void EveryBuildingGetsItsCrewButOnlyAFewAreOutAtOnce()
    {
        var crews = new Crews(Map);
        foreach (var b in All) crews.Call(b, 0, 3);
        var most = 0;
        var done = Run(crews, 1200, () => most = Math.Max(most, crews.Pieces.Count(p => p.Model == Truck)));
        AssertThat(done.Count).IsEqual(All.Count);
        AssertThat(done.Distinct().Count()).IsEqual(All.Count);
        AssertThat(most).IsBetween(2, Crews.AtOnce);
        AssertThat(crews.Pieces.Any()).IsFalse();
    }

    // Open in the issue: a count that hovers on a band's edge mustn't call a crew again and again.
    [TestCase]
    public void ACountOnTheEdgeOfABandDoesNotKeepCallingCrews()
    {
        // It grows at the edge, and shrinks only when it's a tenth below it.
        int big = Art.Size(100), top = Art.Size(2000);
        AssertThat(Art.Size(100, big - 1)).IsEqual(big);
        AssertThat(Art.Size(95, big)).IsEqual(big);
        AssertThat(Art.Size(85, big)).IsEqual(Art.Size(85)).IsLess(big);
        AssertThat(Art.Size(1801, top)).IsEqual(top);
        AssertThat(Art.Size(3, top)).IsEqual(2);
        AssertThat(Art.Size(0, 1)).IsEqual(0);
        // One visit in ten minutes, whatever the count does, and then the size it has by that time.
        var crews = new Crews(Map);
        var (b, band) = (All[0], 0);
        var visits = 0;
        for (var t = 0; t < 1800; t++)
        {
            crews.Call(b, band, t / 20 % 2 == 0 ? 1 : 0);
            crews.Advance(1, (_, to) => { band = to; visits++; });
        }
        AssertThat(visits).IsBetween(2, 4);
    }

    [TestCase]
    public void AChangeThatIsUndoneBeforeTheCrewLeavesNeedsNone()
    {
        var crews = new Crews(Map);
        crews.Call(All[0], 2, 3);
        crews.Call(All[0], 2, 2);
        AssertThat(Run(crews, 60).Count).IsEqual(0);
        AssertThat(crews.Pieces.Any()).IsFalse();
    }
}
