// What runs on the railway and the tram lines (#87). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class TrainsTest
{
    static Town Town(string path, params string[] providers) => new(path, [.. Enumerable.Range(0, 30).Select(n => $"Win32_Thing{n}")], null, null) { Providers = [.. providers.Select(p => new Provider(p))] };

    [TestCase]
    public void ATrainGoesToAllItsStationsAndNoneWaitsForEver()
    {
        var map = CityMap.Lay([Town("root"), Town(@"root\a", "P"), Town(@"root\a\b", "P", "Q"), Town(@"root\a\b\c", "P"), Town(@"root\d", "Q"), Town(@"root\d\e"), Town(@"root\f", "R"), Town(@"root\d\g", "R")], Dice.Device("here"));
        var trains = new Trains(map.Rails);
        var been = map.Settlements.Select(_ => new HashSet<int>()).ToList();
        for (var n = 0; n < 40_000; n++)   // two hours
        {
            trains.Advance(.2);
            foreach (var (home, x, y) in trains.Where)
                foreach (var s in map.Rails.Stations.Where(s => Math.Abs(Math.Abs(s.Track.X - x) + Math.Abs(s.Track.Y - y) - .74) < .001)) been[home].Add(s.Place);   // at the platform
        }
        foreach (var home in map.Rails.Lines.SelectMany(l => l.Runs).GroupBy(r => r.Home.Place))
            AssertThat(string.Join(" ", been[home.Key].Order())).IsEqual(string.Join(" ", home.Select(r => r.To.Place).Append(home.Key).Distinct().Order()));
    }

    [TestCase]
    public void TrainsNeverMeet()
    {
        var map = CityMap.Lay(RailsTest.Device(), Dice.Device("here"));
        var trains = new Trains(map.Rails);
        AssertThat(trains.Count).IsEqual(map.Settlements.Count - 1);
        var (closest, most) = (double.MaxValue, 0);
        for (var n = 0; n < 40_000; n++)
        {
            trains.Advance(.2);
            most = Math.Max(most, trains.Moving);
            if (n % 3 != 0) continue;
            var all = trains.Where.ToList();
            for (var a = 0; a < all.Count; a++) for (var b = 0; b < a; b++) closest = Math.Min(closest, Math.Max(Math.Abs(all[a].x - all[b].x), Math.Abs(all[a].y - all[b].y)));
        }
        AssertThat(closest).IsGreater(.9);   // two on tracks side by side pass each other
        AssertThat(most).IsGreater(5);
    }

    [TestCase]
    public void ATrainIsAnEngineAtEachEndAndACoach()
    {
        var map = CityMap.Lay(RailsTest.Device(), Dice.Device("here"));
        var at = map.Rails.Stations[1].Track;
        var train = new Trains(map.Rails).Near(at.X, at.Y, 1).ToList();
        AssertThat(train.Count).IsEqual(3);
        AssertThat(Math.Abs(train[0].Turn - train[2].Turn)).IsEqual(2);   // away from each other
        AssertThat(Math.Abs(train[1].X - at.X) + Math.Abs(train[1].Y - at.Y)).IsLess(.75f);
    }

    [TestCase]
    public void SpeedRisesAndFallsAndTheWholeWayIsDriven()
    {
        foreach (var length in new[] { .5, 3, 40 })
        {
            var lasts = Course.Lasts(length, 3);
            var last = 0.0;
            for (var t = 0.0; t < lasts; t += .05) { var far = Course.Gone(length, 3, t); AssertThat(far >= last && far - last < .16).IsTrue(); last = far; }
            AssertThat(Math.Abs(last - length)).IsLess(.16);
            AssertThat(Course.Gone(length, 3, lasts)).IsEqual(length);
        }
    }

    // On the right-hand track, and back on the other one.
    [TestCase]
    public void ATramKeepsToItsTrack()
    {
        var on = new Course([new(0, 0), new(1, 0), new(2, 0), new(2, 1), new(2, 2)], .17);
        foreach (var far in new[] { .2, 1.0, 1.4 }) AssertThat(Math.Abs(on.At(far).y - .17)).IsLess(.001);
        AssertThat(Math.Abs(on.At(on.Length - .3).x - 1.83)).IsLess(.001);
        var tram = on.On(Transit.Tram, .5);
        AssertThat(tram.Turn).IsEqual(3);   // to the east, as the trucks
        AssertThat(Math.Abs(tram.Round)).IsLess(.001f);
    }
}
