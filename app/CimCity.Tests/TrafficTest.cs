// The cars and the traffic lights (statement 22). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class TrafficTest
{
    static readonly CityMap Map = CityMap.Lay([new Town("root", Enumerable.Range(0, 600).Select(n => "Thing" + n).ToList(), null, null)], 7);
    static readonly List<Building> All = Map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings).ToList();
    static readonly Cell Centre = Map.Settlements[0].Centre;

    // From one building to 12 others, as from a process that does a lot.
    static List<Flow> Flows(double rate, int to = 12)
    {
        var hub = All.MinBy(b => Math.Abs(b.At.X - Centre.X) + Math.Abs(b.At.Y - Centre.Y))!;
        return [.. All.Where(b => b != hub).OrderBy(b => Dice.Seed(1, b.Class)).Take(to).Select((b, n) => new Flow(hub, b, rate, n % 3 == 0))];
    }

    static Traffic Start(double rate, ulong seed = 3, Func<IEnumerable<(Cell, Cell)>>? shut = null)
    {
        var t = new Traffic(Map, seed) { Shut = shut ?? (() => []) };
        t.Look(Centre.X, Centre.Y, 60);
        t.Flows = Flows(rate);
        return t;
    }

    // Each car as three circles along its length, a little narrower than it is.
    static IEnumerable<(float x, float y, float r, Traffic.Car car)> Shapes(Traffic t) => t.Cars.Zip(t.Pieces).SelectMany(c =>
    {
        var m = Art.Models[c.Second.Model];
        float half = (float)(m.Size[2] * m.Scale / 2), wide = (float)(m.Size[0] * m.Scale / 2), round = c.Second.Turn * MathF.PI / 2 + c.Second.Round;
        var far = half - wide;
        return new[] { -far, 0, far }.Select(f => (c.Second.X - MathF.Sin(round) * f, c.Second.Y + MathF.Cos(round) * f, wide * .9f, c.First));
    });

    static string Tell(Traffic.Car c) => $"{c.S:F2} of {c.End} from {c.Start}, {c.V:F2}{(c.AtKerb ? " at the kerb" : "")}{(c.Turned ? " arriving" : "")}";

    [TestCase]
    public void NoTwoCarsAreEverInTheSamePlace()
    {
        var t = Start(1.2);
        var most = 0;
        for (var n = 0; n < 6000; n++)   // five minutes
        {
            t.Advance(Traffic.Step);
            most = Math.Max(most, t.Cars.Count);
            if (n % 3 != 0) continue;
            var all = Shapes(t).ToList();
            for (var a = 0; a < all.Count; a++)
                for (var b = a + 1; b < all.Count; b++)
                    if (all[a].car != all[b].car && Math.Sqrt(Math.Pow(all[a].x - all[b].x, 2) + Math.Pow(all[a].y - all[b].y, 2)) < all[a].r + all[b].r)
                        throw new Exception($"at {t.Now:F2} s two cars meet at {all[a].x:F2},{all[a].y:F2} ({Tell(all[a].car)}) and {all[b].x:F2},{all[b].y:F2} ({Tell(all[b].car)})");
        }
        AssertThat(most).IsGreater(60);
        AssertThat(most).IsLessEqual(Traffic.Most);
    }

    // Each car that drives onto a crossroads does so on green, or on the amber just after it. Some have stood at a red one before.
    [TestCase]
    public void CarsStopAtARedLightAndGoOnGreen()
    {
        var t = Start(1);
        var lights = Map.Roads.Where(c => Traffic.HasLights(Map, c)).ToHashSet();
        AssertThat(lights.Count).IsGreater(3);
        var before = new Dictionary<Traffic.Car, (Cell at, (float x, float y) where)>();
        var (middles, noses) = (new Dictionary<Traffic.Car, (float x, float y)>(), new Dictionary<Traffic.Car, (float x, float y)>());
        var begun = new Dictionary<Traffic.Car, Cell>();
        var stood = new HashSet<Traffic.Car>();
        int crossed = 0, waited = 0;
        for (var n = 0; n < 6000; n++)
        {
            t.Advance(Traffic.Step);
            foreach (var c in t.Cars)
            {
                // Just behind its nose, which may be a little over the line.
                var (x, y) = t.Where(c);
                if (middles.TryGetValue(c, out var old) && Math.Abs(x - old.x) + Math.Abs(y - old.y) is var far && far > .001f) noses[c] = ((x - old.x) / far * (float)(c.Half - .06), (y - old.y) / far * (float)(c.Half - .03));
                middles[c] = (x, y);
                if (!noses.TryGetValue(c, out var nose)) continue;
                // One that had begun to cross and was held up by somebody ahead goes on, whatever the light says by then.
                var tip = new Cell((int)MathF.Round(x + nose.x * 1.3f), (int)MathF.Round(y + nose.y * 1.3f));
                (x, y) = (x + nose.x, y + nose.y);
                if (before.TryGetValue(c, out var on) && tip != on.at && lights.Contains(tip) && t.LightAt(tip, tip - on.at) != Signal.Red) begun[c] = tip;
                var at = new Cell((int)MathF.Round(x), (int)MathF.Round(y));
                if (before.TryGetValue(c, out var was))
                {
                    if (at != was.at && lights.Contains(at))
                    {
                        if (t.LightAt(at, at - was.at) == Signal.Red && begun.GetValueOrDefault(c) != at) throw new Exception($"at {t.Now:F2} s a car at {x:F2},{y:F2} drove from {was.at} onto {at} on red, at {c.V:F2}, {Tell(c)}");
                        crossed++;
                        if (stood.Remove(c)) waited++;
                    }
                    if (!c.AtKerb && c.V < .01 && Cell.Ways.Any(w => lights.Contains(at + w) && t.LightAt(at + w, w) == Signal.Red)) stood.Add(c);
                }
                before[c] = (at, (x, y));
            }
        }
        AssertThat(crossed).IsGreater(50);
        AssertThat(waited).IsGreater(10);
    }

    [TestCase]
    public void ALightIsGreenOneWayAtATimeAndChangesInOrder()
    {
        var t = new Traffic(Map);
        var c = Map.Roads.Where(c => Traffic.HasLights(Map, c)).Order().First();
        var seen = new List<Signal>();
        for (var n = 0; n < 20 * 30; n++)
        {
            t.Advance(.05);
            Signal north = t.LightAt(c, Cell.Ways[0]), east = t.LightAt(c, Cell.Ways[1]);
            AssertThat(north == Signal.Red || east == Signal.Red).IsTrue();
            AssertThat(t.LightAt(c, Cell.Ways[2]) == north).IsTrue();
            if (seen.Count == 0 || seen[^1] != north) seen.Add(north);
        }
        for (var n = 1; n < seen.Count; n++) AssertThat(seen[n] == seen[n - 1] switch { Signal.Green => Signal.Amber, Signal.Amber => Signal.Red, _ => Signal.Green }).IsTrue();
        AssertThat(seen.Count).IsGreater(4);
    }

    [TestCase]
    public void TheMoreGoesOnTheMoreCarsThereAre()
    {
        double Average(double rate)
        {
            var t = Start(rate);
            var sum = 0;
            for (var n = 0; n < 240; n++) { t.Advance(.5); if (n >= 60) sum += t.Cars.Count; }
            return sum / 180.0;
        }
        var (none, idle, busy) = (Average(0), Average(.02), Average(.5));
        AssertThat(none).IsEqual(0);
        AssertThat(idle).IsGreater(0);
        AssertThat(busy).IsGreater(idle * 5);
    }

    // However much there is, cars keep arriving.
    [TestCase]
    public void ItNeverJamsForGood()
    {
        var t = Start(1.5);
        var seen = new HashSet<Traffic.Car>();
        var gone = 0;
        for (var minute = 0; minute < 20; minute++)
        {
            var arrived = 0;
            for (var n = 0; n < 60; n++)
            {
                t.Advance(1);
                arrived += seen.Count(c => c.Waited >= 59 || !t.Cars.Contains(c));
                gone += seen.RemoveWhere(c => !t.Cars.Contains(c));
                foreach (var c in t.Cars) seen.Add(c);
            }
            if (minute > 0) AssertThat(arrived).IsGreater(20);
        }
    }

    [TestCase]
    public void TheSameFlowsAndTheSameViewGiveTheSameCars()
    {
        string Run(double step, ulong seed)
        {
            var t = Start(.8, seed);
            for (var n = 0; n < 60 / step; n++) t.Advance(step);
            return string.Join(" ", t.Pieces.Select(p => $"{p.Model},{p.X:F3},{p.Y:F3}"));
        }
        AssertThat(Run(.25, 3)).IsEqual(Run(.25, 3));
        AssertThat(Run(.25, 3)).IsEqual(Run(.5, 3));   // also with another number of frames
        AssertThat(Run(.25, 3)).IsNotEqual(Run(.25, 4));
    }

    // A road that comes into view has its cars already, and what's out of view is gone.
    [TestCase]
    public void OnlyWhatIsNearTheViewIsThere()
    {
        var t = Start(1);
        for (var n = 0; n < 60; n++) t.Advance(.5);
        t.Look(Centre.X + 12, Centre.Y, 12);
        t.Advance(.1);
        AssertThat(t.Cars.Count).IsGreater(0);
        foreach (var p in t.Pieces) AssertThat(Math.Abs(p.X - Centre.X - 12)).IsLess(12 * .8f + 4 + 5);
        t.Look(Centre.X + 9000, Centre.Y, 12);
        t.Advance(.1);
        AssertThat(t.Cars.Count).IsEqual(0);
        t.Look(Centre.X, Centre.Y, 60);
        t.Advance(.1);
        AssertThat(t.Cars.Count).IsGreater(20);
    }

    [TestCase]
    public void CarsWaitWhereACrewHasClosedTheLane()
    {
        // A straight tile that many go over.
        var t = Start(1);
        var counts = new Dictionary<(Cell, Cell), int>();
        for (var n = 0; n < 600; n++)
        {
            t.Advance(.1);
            foreach (var p in t.Pieces.Where(p => p.Round == 0))
            {
                var at = new Cell((int)MathF.Round(p.X), (int)MathF.Round(p.Y));
                if (Map.Runs(at) != null) { var key = (at, at + Cell.Ways[(p.Turn + 2) % 4].Turned()); counts[key] = counts.GetValueOrDefault(key) + 1; }
            }
        }
        var (front, plot) = counts.MaxBy(c => (c.Value, c.Key.Item1)).Key;
        var (closed, inside) = (true, 0);
        t = Start(1, 3, () => closed ? [(front, plot)] : []);
        bool There(Piece p) => Math.Abs(p.X - front.X - (plot.X - front.X) * .17f) < .3f && Math.Abs(p.Y - front.Y - (plot.Y - front.Y) * .17f) < .3f && Math.Abs((p.X - front.X) * (plot.X - front.X) + (p.Y - front.Y) * (plot.Y - front.Y) - .17f) < .1f;
        for (var n = 0; n < 400; n++) { t.Advance(.1); inside += t.Pieces.Count(There); }
        AssertThat(inside).IsEqual(0);
        AssertThat(t.Cars.Any(c => !c.AtKerb && c.Waited > 1)).IsTrue();
        closed = false;
        for (var n = 0; n < 100; n++) { t.Advance(.1); inside += t.Pieces.Count(There); }
        AssertThat(inside).IsGreater(0);
    }

    [TestCase]
    public void WithoutAnimationsTheCarsStandStill()
    {
        var t = new Traffic(Map) { Still = true };
        t.Look(Centre.X, Centre.Y, 60);
        t.Flows = Flows(.8);
        for (var n = 0; n < 40; n++) t.Advance(.1);
        var before = t.Pieces.ToList();
        AssertThat(before.Count).IsGreater(10);
        for (var n = 0; n < 50; n++) t.Advance(.1);
        AssertThat(t.Pieces.SequenceEqual(before)).IsTrue();
    }

    // It's worked out on the thread that draws, every frame.
    [TestCase]
    public void AMinuteOfTrafficTakesLittleTime()
    {
        var t = Start(1.5);
        for (var n = 0; n < 60; n++) t.Advance(1);
        var time = System.Diagnostics.Stopwatch.StartNew();
        for (var n = 0; n < 60 * 30; n++) { t.Advance(1 / 30.0); _ = t.Pieces.Count(); }
        Console.WriteLine($"a minute of {t.Cars.Count} cars: {time.ElapsedMilliseconds} ms");
        AssertThat(time.ElapsedMilliseconds).IsLess(3000);
    }
}
