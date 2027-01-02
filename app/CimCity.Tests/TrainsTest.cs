// What runs on the railway and the tram lines (#87). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class TrainsTest
{
    [TestCase]
    public void TrainsGoToTheNextStationAndBackAndNeverMeet()
    {
        var map = CityMap.Lay(RailsTest.Device(), Dice.Device("here"));
        var trains = new Trains(map.Rails) { Middle = (9999, 0) };
        AssertThat(trains.Count).IsEqual(map.Settlements.Count - 1);
        var been = new Dictionary<int, HashSet<int>>();
        var closest = double.MaxValue;
        var most = 0;
        for (var n = 0; n < 75_000; n++)   // four hours
        {
            trains.Advance(.2);
            most = Math.Max(most, trains.Moving);
            if (n % 5 != 0) continue;
            var all = trains.Where.ToList();
            for (var a = 0; a < all.Count; a++)
            {
                for (var b = 0; b < a; b++) closest = Math.Min(closest, Math.Max(Math.Abs(all[a].x - all[b].x), Math.Abs(all[a].y - all[b].y)));
                foreach (var s in map.Rails.Stations.Where(s => Math.Abs(s.Track.X - all[a].x) + Math.Abs(s.Track.Y - all[a].y) < .01)) (been.TryGetValue(all[a].home, out var at) ? at : been[all[a].home] = []).Add(s.Place);
            }
        }
        AssertThat(closest).IsGreater(.9);   // two on tracks side by side pass each other
        AssertThat(most).IsGreater(5);
        foreach (var home in map.Rails.Lines.SelectMany(l => l.Runs).GroupBy(r => r.Home.Place))
            AssertThat(string.Join(" ", been[home.Key].Order())).IsEqual(string.Join(" ", home.Select(r => r.To.Place).Append(home.Key).Order()));   // each has been at all of its stations, and none waits for ever
    }

    [TestCase]
    public void ATrainIsAnEngineAtEachEndAndACoach()
    {
        var map = CityMap.Lay(RailsTest.Device(), Dice.Device("here"));
        var at = map.Rails.Stations[1].Track;
        var train = new Trains(map.Rails).Near(at.X, at.Y, .5f).ToList();
        AssertThat(train.Count).IsEqual(3);
        AssertThat(Math.Abs(train[0].Turn - train[2].Turn)).IsEqual(2);   // away from each other
        AssertThat(Math.Abs(train[1].X - at.X) + Math.Abs(train[1].Y - at.Y)).IsLess(.01f);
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
