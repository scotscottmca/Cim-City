// The taxi tour (#86, statements 31 to 33): ranks, signs, the way there and how long it takes. No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class TourTest
{
    static readonly string[] About = ["Win32_NetworkAdapter", "Win32_Process", "Win32_Service", "Win32_Disk", "Win32_UserAccount", "Win32_Printer", "CIM_Processor", "MSFT_Product", "Win32_SystemSetting", "Thing"];
    static Town Town(string path, int classes) => new(path, [.. Enumerable.Range(0, classes).Select(n => $"{About[n % About.Length]}{n}")], null, null);

    // A city with the computer's tower, towns, villages, one inside another, an empty one, and one that can't be read.
    static readonly CityMap Map = CityMap.Lay(
    [
        Town("root", 12), new Town(@"root\cimv2", [.. Town("", 1400).Classes, CityMap.Computer], null, null), Town(@"root\a", 300), Town(@"root\a\b", 3), Town(@"root\c", 60), Town(@"root\none", 0),
        new Town(@"root\shut", [], new Unreadable(Mark.Fence, "Fenced off", "no entry"), null), .. Enumerable.Range(0, 30).Select(n => Town($@"root\far{n}", 5 + n * 3))
    ], 7);

    static Settlement Of(string path) => Map.Settlements.First(s => s.Town.Path == path);
    static IEnumerable<(Settlement town, District district, Building building)> All => from s in Map.Settlements from d in s.Districts from b in d.Buildings select (s, d, b);
    static Cell On(Piece p) => new((int)MathF.Round(p.X), (int)MathF.Round(p.Y));
    static double Far(double x, double y, Cell c) => Math.Max(Math.Abs(x - c.X), Math.Abs(y - c.Y));
    static Tour Plan(Building to, float x = 0, float y = 0, bool still = false) => Tour.Plan(Map, (x, y, 50), to, still)!;

    // Every building of the small places, and some of the big ones.
    static IEnumerable<(Settlement town, District district, Building building)> Some => All.Where((_, n) => n % 29 == 0).Concat(All.Where(a => a.town.Town.Classes.Count <= 12 || a.building.Tower));

    // Statement 32: several, dotted around. One in every place that can be read and has room, and one in every district of a city.
    [TestCase]
    public void TheRanksAreOnSparePlotsAllOverTheMap()
    {
        var ranks = Map.Sights.Ranks;
        AssertThat(ranks.Select(r => r.Plot).Distinct().Count()).IsEqual(ranks.Count);
        foreach (var r in ranks) AssertThat(Map.Roads.Contains(r.Front) && Cell.Ways.Any(w => r.Plot + w == r.Front)).IsTrue();
        foreach (var s in Map.Settlements)
        {
            var own = s.Districts.Where(d => d.Parks.Any(p => ranks.Any(r => r.Plot == p))).ToList();
            var want = s.Town.Problem != null || !s.Districts.Any(d => d.Parks.Count > 0) ? 0 : s.Kind == Kind.City ? s.Districts.Count(d => d.Parks.Count > 0) : 1;
            AssertThat(own.Count).IsEqual(want);
        }
        AssertThat(ranks.Count).IsGreater(35);
    }

    [TestCase]
    public void WhatStandsAtARankFitsOnItsPlot()
    {
        foreach (var r in Map.Sights.Ranks)
        {
            var all = Scenery.Rank(r).ToList();
            AssertThat(string.Join(" ", all.Select(p => Art.Models[p.Model].Name).Order())).IsEqual("bench lamp shelter taxi taxi");
            foreach (var p in all)
            {
                var m = Art.Models[p.Model];
                var (w, h) = p.Turn % 2 == 0 ? (m.Size[0], m.Size[2]) : (m.Size[2], m.Size[0]);
                AssertThat(Math.Abs(p.X - r.Plot.X) + w * m.Scale / 2 <= .5 && Math.Abs(p.Y - r.Plot.Y) + h * m.Scale / 2 <= .5).IsTrue();
            }
            // The taxis are at the front, beside the street, and the shelter is behind them.
            double Out(Piece p) => (p.X - r.Plot.X) * (r.Front.X - r.Plot.X) + (p.Y - r.Plot.Y) * (r.Front.Y - r.Plot.Y);
            AssertThat(all.Where(p => Art.Models[p.Model].Name == "taxi").Min(Out)).IsGreater(all.Where(p => Art.Models[p.Model].Name != "taxi").Max(Out));
        }
    }

    // A gate over each road into a place, across it, and one board in the middle of each district, beside the road.
    [TestCase]
    public void TheSignsStandWhereTheTourStops()
    {
        foreach (var s in Map.Settlements)
        {
            AssertThat(s.Gates.Count).IsGreater(0);
            // Close enough that the view at the stop shows where the taxi has come.
            var plots = s.Districts.SelectMany(d => d.Buildings.Select(b => b.At).Concat(d.Parks)).ToList();
            if (plots.Count > 0) foreach (var g in s.Gates) AssertThat(plots.Min(p => Far(p.X, p.Y, g))).IsLessEqual(4.0);
            foreach (var g in s.Gates)
            {
                AssertThat(Map.Roads.Contains(g)).IsTrue();
                var p = Scenery.Gate(Map, g);
                var m = Art.Models[p.Model];
                var acrossX = m.Size[0] > m.Size[2] == (p.Turn % 2 == 0);   // the beam runs from west to east
                AssertThat(acrossX).IsEqual(Map.Roads.Contains(g + Cell.Ways[0]) || Map.Roads.Contains(g + Cell.Ways[2]));
            }
        }
        var boards = Map.Sights.Boards;
        AssertThat(boards.Count).IsEqual(Map.Settlements.Sum(s => s.Districts.Count(d => d.Buildings.Count > 0)));
        AssertThat(boards.Values.Distinct().Count()).IsEqual(boards.Count);
        foreach (var (d, c) in boards)
        {
            AssertThat(Map.Roads.Contains(c)).IsTrue();
            AssertThat(Cell.Ways.Any(w => d.Buildings.Any(b => b.At == c + w) || d.Parks.Contains(c + w))).IsTrue();
            AssertThat(Far(Scenery.Board(Map, c).X, Scenery.Board(Map, c).Y, c)).IsBetween(.36, .5);   // on the pavement
        }
        AssertThat(Map.Settlements.SelectMany(s => s.Gates).Intersect(boards.Values).Count()).IsEqual(0);
    }

    // The done-when list's "from the rank nearest the camera".
    [TestCase]
    public void TheTourLeavesFromTheNearestRank()
    {
        var used = new HashSet<Cell>();
        var to = Of(@"root\a").Districts[0].Buildings[0];
        foreach (var s in Map.Settlements)
        {
            var (x, y) = (s.Centre.X + 3.3f, s.Centre.Y - 2.2f);
            var tour = Plan(to, x, y);
            double Away(Rank r) => Math.Pow(r.Plot.X - x, 2) + Math.Pow(r.Plot.Y - y, 2);
            AssertThat(Away(tour.Rank)).IsEqual(Map.Sights.Ranks.Min(Away));
            AssertThat(tour.At(0).Taxi == Scenery.Rank(tour.Rank).Last()).IsTrue();   // one of those that wait there
            used.Add(tour.Rank.Plot);
        }
        AssertThat(used.Count).IsGreater(20);
    }

    // The done-when list's order. A class of root itself is in the namespace where the tour has already stopped.
    [TestCase]
    public void ItStopsAtRootNamespaceDistrictAndClassInThatOrder()
    {
        foreach (var (town, district, building) in Some)
        {
            var tour = Plan(building, 40, 10);
            AssertThat(string.Join(" ", tour.Stops.Select(s => s.Kind))).IsEqual(town.Town.Path == "root" ? "Root District Class" : "Root Namespace District Class");
            foreach (var s in tour.Stops)
            {
                Cell[] at = s.Kind switch { StopAt.Root => [.. Of("root").Gates], StopAt.Namespace => [.. town.Gates], StopAt.District => [Map.Sights.Boards[district]], _ => [building.Front] };
                AssertThat(at.Contains(s.At)).IsTrue();
                // It stands still there, for long enough to read what the sign says.
                var (first, last) = (tour.At(s.From).Taxi, tour.At(s.To - .001).Taxi);
                AssertThat(first == last).IsTrue();
                AssertThat(Far(first.X, first.Y, s.At)).IsLess(.6);
                AssertThat(s.To - s.From).IsGreaterEqual(s.Kind == StopAt.Class ? .7 : 1.9);
            }
            AssertThat(tour.Stops.Zip(tour.Stops.Skip(1)).All(p => p.First.To <= p.Second.From)).IsTrue();
            AssertThat(tour.Stops[^1].To).IsEqual(tour.Length);
        }
    }

    [TestCase]
    public void ItStaysOnTheRoadsInItsOwnLaneAndNeverDrivesBackwards()
    {
        foreach (var (_, _, building) in Some.Where((_, n) => n % 5 == 0))
        {
            var tour = Plan(building, 40, 10);
            var way = tour.Track.ToList();   // every place it drives over, in order
            var out_ = way.FindIndex(p => On(p) == tour.Rank.Front);
            AssertThat(way.Take(out_).All(p => On(p) == tour.Rank.Plot)).IsTrue();
            foreach (var p in way.Skip(out_)) AssertThat(Map.Roads.Contains(On(p))).IsTrue();
            var wrong = 0;
            for (var n = 1; n < way.Count; n++)
            {
                double x = way[n].X - way[n - 1].X, y = way[n].Y - way[n - 1].Y, far = Math.Sqrt(x * x + y * y);
                AssertThat(far).IsLess(.2);
                var turn = way[n].Turn * Math.PI / 2 + way[n].Round;   // it faces south in its file
                if (far > .001 && (x * -Math.Sin(turn) + y * Math.Cos(turn)) / far < .5) wrong++;
                AssertThat(Math.Abs(way[n].Round)).IsLess(.8f);
                // On a straight road it keeps to the right.
                var c = On(way[n]);
                if (n <= out_ + 20 || far < .001) continue;
                if (Math.Abs(y) < .0001 && !Map.Roads.Contains(c + Cell.Ways[0]) && !Map.Roads.Contains(c + Cell.Ways[2]) && Math.Abs(way[n].X - c.X) < .1 && (way[n].Y - c.Y) * x < 0) wrong++;
                if (Math.Abs(x) < .0001 && !Map.Roads.Contains(c + Cell.Ways[1]) && !Map.Roads.Contains(c + Cell.Ways[3]) && Math.Abs(way[n].Y - c.Y) < .1 && (way[n].X - c.X) * y > 0) wrong++;
            }
            AssertThat(wrong).IsEqual(0);
        }
    }

    // The owner's limit, however far it is. It doesn't take all of it for a short one.
    [TestCase]
    public void NoTourTakesLongerThanTheLimit()
    {
        AssertThat(Tour.Longest).IsEqual(25.0);
        var all = Some.Select(a => Plan(a.building, 200, 100).Length).ToList();
        AssertThat(all.Max()).IsLessEqual(Tour.Longest + 1e-6);
        AssertThat(all.Max()).IsGreater(18.0);
        var small = CityMap.Lay([Town("root", 3), Town(@"root\near", 3)], 7);
        AssertThat(Tour.Plan(small, (0, 0, 20), small.Settlements[1].Districts[0].Buildings[0], false)!.Length).IsLess(24.0);
    }

    // Statement 33: the camera follows, close by at the stops and from higher up where the taxi is fast.
    [TestCase]
    public void TheCameraStartsWhereItIsAndFollowsTheTaxi()
    {
        foreach (var (_, _, building) in Some.Where((_, n) => n % 5 == 0))
        {
            var tour = Plan(building, 40, 10);
            var start = tour.At(0);
            AssertThat(start.X == 40 && start.Y == 10 && Math.Abs(start.Wide - 50) < .001).IsTrue();
            foreach (var s in tour.Stops) AssertThat(tour.At(s.From).Wide).IsLess(12f);
            var before = tour.At(Tour.Pick);
            for (var t = Tour.Pick; t < tour.Length; t += 1 / 60.0)
            {
                var now = tour.At(t);
                AssertThat(Math.Abs(now.Taxi.X - now.X)).IsLess(now.Wide * .4f);
                AssertThat(Math.Abs(now.Taxi.Y - now.Y)).IsLess(now.Wide * .25f);
                AssertThat(Math.Abs(now.X - before.X) + Math.Abs(now.Y - before.Y)).IsLess(now.Wide * .12f);   // no jump from one frame to the next
                AssertThat(now.Wide / before.Wide).IsBetween(.8f, 1.25f);
                before = now;
            }
            var end = tour.At(tour.Length);
            AssertThat(Far(end.X, end.Y, building.At)).IsLess(.01);
        }
    }

    // Which stop the taxi is at, or nearest to: that's the sign that's up.
    [TestCase]
    public void EachStopHasItsSignWhileTheTaxiIsThere()
    {
        var tour = Plan(Of(@"root\cimv2").Districts[3].Buildings[5], 40, 10);
        AssertThat(tour.At(0).Stop).IsEqual(-1);
        for (var n = 0; n < tour.Stops.Count; n++) AssertThat(tour.At(tour.Stops[n].From).Stop == n && tour.At(tour.Stops[n].To - .001).Stop == n).IsTrue();
    }

    // Where Windows is set to show no animations nothing glides: it's one stop after another.
    [TestCase]
    public void WithoutAnimationsItGoesFromStopToStop()
    {
        var tour = Plan(Of(@"root\c").Districts[0].Buildings[0], 40, 10, true);
        AssertThat(tour.Stops.Count).IsEqual(4);
        for (var t = 0.0; t < tour.Length; t += .01) AssertThat(tour.Stops.Any(s => t >= s.From && t <= s.To)).IsTrue();
        AssertThat(tour.Length).IsLess(8.0);
    }

    [TestCase]
    public void TheSignsGoInTheSameCityEveryTime()
    {
        var again = CityMap.Lay([.. Map.Settlements.Select(s => s.Town)], 7);
        AssertThat(again.Sights.Ranks.SequenceEqual(Map.Sights.Ranks)).IsTrue();
        AssertThat(again.Sights.Boards.Values.Order().SequenceEqual(Map.Sights.Boards.Values.Order())).IsTrue();
    }

    // A device with one namespace only has no road into it, so no gate either.
    [TestCase]
    public void AMapWithNothingButRootStillHasATour()
    {
        var map = CityMap.Lay([Town("root", 2)], 7);
        var b = map.Settlements[0].Districts[0].Buildings[0];
        AssertThat(string.Join(" ", Tour.Plan(map, (0, 0, 20), b, false)!.Stops.Select(s => s.Kind))).IsEqual("Root District Class");
    }
}
