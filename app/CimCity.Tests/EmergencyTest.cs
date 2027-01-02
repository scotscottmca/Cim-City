// The emergency services' way there and back (statements 24 to 28), and the garbage trucks' (statement 63). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class EmergencyTest
{
    static readonly string[] Known = ["Win32_Process", "Win32_Service", "Win32_PnPEntity", "Win32_DiskDrive", "Win32_Battery", "Win32_ComputerSystem"];
    static Town Cimv2(int others = 300) => new(@"root\cimv2", [.. Known, .. Enumerable.Range(0, others).Select(n => "Thing" + n)], null, null);
    static CityMap Lay(params Town[] towns) => CityMap.Lay([new Town("root", ["Top"], null, null), .. towns], 7);
    static readonly DateTime T = new(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);

    static Trouble Of(Ill kind, string who = "X", bool past = false, DateTime? since = null) => new(kind, who, "Says.", "Try.", since ?? T, past);
    static double Far(Piece p, Cell c) => Math.Max(Math.Abs(p.X - c.X), Math.Abs(p.Y - c.Y));
    static Cell Station(CityMap map, Duty duty, Building b) => map.Sights.Nearest(duty, b.At)!.Front;

    static void Run(Emergency e, double seconds, Action? look = null) { for (var t = 0.0; t < seconds; t += .05) { e.Advance(.05); look?.Invoke(); } }

    static void OnTheRoad(CityMap map, List<Piece> way)
    {
        foreach (var p in way) AssertThat(map.Roads.Contains(new Cell((int)MathF.Round(p.X), (int)MathF.Round(p.Y)))).IsTrue();
        for (var n = 1; n < way.Count; n++)
        {
            float x = way[n].X - way[n - 1].X, y = way[n].Y - way[n - 1].Y;
            AssertThat(MathF.Sqrt(x * x + y * y)).IsLess(.45f);
            var ahead = Cell.Ways[(way[n].Turn + 2) % 4];
            AssertThat(x * ahead.X + y * ahead.Y).IsGreater(-.01f);   // never backwards
        }
    }

    [TestCase(nameof(Ill.Hung), nameof(Duty.Police), "Win32_Process")]
    [TestCase(nameof(Ill.StuckService), nameof(Duty.Police), "Win32_Service")]
    [TestCase(nameof(Ill.Device), nameof(Duty.Fire), "Win32_PnPEntity")]
    [TestCase(nameof(Ill.Disk), nameof(Duty.Fire), "Win32_DiskDrive")]
    [TestCase(nameof(Ill.Heat), nameof(Duty.Fire), "Win32_ComputerSystem")]   // this city has no class for heat
    [TestCase(nameof(Ill.Battery), nameof(Duty.Fire), "Win32_Battery")]
    public void ItStaysForAsLongAsTheTroubleLasts(string ill, string service, string where)
    {
        var (kind, duty) = (Enum.Parse<Ill>(ill), Enum.Parse<Duty>(service));
        var map = Lay(Cimv2());
        var e = new Emergency(map);
        e.Attend([Of(kind)]);
        var way = new List<Piece>();
        Run(e, 300, () => way.Add(e.Out.Single().Trip.Vehicle));
        var call = e.Out.Single();
        AssertThat($"{call.Duty} {call.Building.Class} {call.Trip.Standing}").IsEqual($"{duty} {where} True");
        AssertThat(Far(way[0], Station(map, duty, call.Building))).IsLess(1.0);
        AssertThat(Far(way[^1], call.Building.Front)).IsLess(.5);
        e.Attend([]);
        for (var n = 0; n < 6000 && e.Out.Count > 0; n++) { e.Advance(.05); if (e.Out.Count > 0) way.Add(e.Out[0].Trip.Vehicle); }
        AssertThat(e.Out.Count).IsEqual(0);
        AssertThat(Far(way[^1], Station(map, duty, call.Building))).IsLess(1.0);
        OnTheRoad(map, way);
    }

    [TestCase(nameof(Ill.NotRunning), "Win32_Service", false)]
    [TestCase(nameof(Ill.ServiceFailed), "Win32_Service", true)]
    [TestCase(nameof(Ill.Crashed), "Win32_Process", true)]
    [TestCase(nameof(Ill.KeepsRestarting), "Win32_Process", false)]
    public void AnAmbulanceTakesThePatientToHospital(string ill, string where, bool past)
    {
        var kind = Enum.Parse<Ill>(ill);
        var map = Lay(Cimv2());
        var e = new Emergency(map);
        var t = Of(kind, past: past);
        e.Attend([t]);
        var (way, stood) = (new List<Piece>(), 0);
        for (var n = 0; n < 6000 && (n == 0 || e.Out.Count > 0); n++)
        {
            e.Advance(.05);
            if (e.Out.Count == 0) break;
            AssertThat($"{e.Out.Single().Duty} {e.Out[0].Building.Class}").IsEqual($"Hospital {where}");
            AssertThat(e.Patients.Count).IsEqual(e.Out[0].Trip.Leaving ? 1 : 0);
            way.Add(e.Out[0].Trip.Vehicle);
            if (e.Out[0].Trip.Standing) stood++;
        }
        AssertThat(e.Out.Count).IsEqual(0);
        AssertThat(stood * .05).IsBetween(7.5, 9);   // long enough to be seen
        AssertThat(Far(way[^1], Station(map, Duty.Hospital, e.BuildingOf(t)!))).IsLess(1.0);
        OnTheRoad(map, way);
        // It's in hospital until it's better, and nobody comes for it twice. When the same happens again, somebody does.
        e.Attend([t]);
        Run(e, 20, () => AssertThat(e.Out.Count).IsEqual(0));
        AssertThat(e.Patients.Single() == t).IsTrue();
        e.Attend([]);
        AssertThat(e.Patients.Count).IsEqual(0);
        e.Attend([t with { Since = T.AddMinutes(5) }]);
        Run(e, .1);
        AssertThat(e.Out.Count).IsEqual(1);
    }

    [TestCase]
    public void SomethingThatIsOverHasThePoliceForAMoment()
    {
        var e = new Emergency(Lay(Cimv2()));
        e.Attend([Of(Ill.Hung, past: true)]);
        Run(e, 200);
        AssertThat(e.Out.Count).IsEqual(0);
    }

    [TestCase]
    public void OneVehicleComesForAllThatIsWrongInOnePlace()
    {
        var e = new Emergency(Lay(Cimv2()));
        e.Attend([.. Enumerable.Range(0, 40).Select(n => Of(Ill.Device, "Device " + n)), Of(Ill.Crashed, "a"), Of(Ill.Crashed, "b"), Of(Ill.Hung, "c")]);
        Run(e, 1);
        AssertThat(string.Join(" ", e.Out.Select(c => $"{c.Duty}:{c.Building.Class}").Order())).IsEqual("Fire:Win32_PnPEntity Hospital:Win32_Process Police:Win32_Process");
        // The two at the same building, and a crew's truck in the middle, don't stand in each other.
        Run(e, 200, () =>
        {
            var at = e.Out.Where(c => c.Trip.Standing && c.Building.Class == "Win32_Process").Select(c => c.Trip.Vehicle).ToList();
            if (at.Count == 2) AssertThat(Math.Abs(at[0].X - at[1].X) + Math.Abs(at[0].Y - at[1].Y)).IsGreater(.5f);
        });
        AssertThat(e.Patients.Count).IsEqual(2);
    }

    [TestCase]
    public void AFewDriveAtOnceAndTheNearestGoesFirst()
    {
        var map = Lay(Cimv2());
        var e = new Emergency(map);
        Trouble[] all = [Of(Ill.Hung), Of(Ill.StuckService), Of(Ill.Crashed), Of(Ill.NotRunning), Of(Ill.Device), Of(Ill.Disk), Of(Ill.Heat), Of(Ill.Battery)];
        var near = e.BuildingOf(all[7])!;
        e.Middle = (near.At.X, near.At.Y);
        e.Attend(all);
        e.Advance(.05);
        AssertThat(e.Out.Count).IsEqual(Emergency.Driving);
        AssertThat(e.Out[0].Building == near).IsTrue();
        // Those that stand somewhere for good never keep the others waiting.
        var came = new HashSet<string>();
        Run(e, 400, () => { foreach (var c in e.Out) came.Add($"{c.Duty} {c.Building.Class}"); AssertThat(e.Out.Count(c => !c.Trip.Standing)).IsLessEqual(Emergency.Driving); });
        AssertThat(came.Count).IsEqual(8);
    }

    [TestCase]
    public void WindowsOwnNamespaceGoesFirst()
    {
        var map = Lay(new Town(@"root\aaa", ["Win32_Process", .. Enumerable.Range(0, 900).Select(n => "More" + n)], null, null), Cimv2());
        var b = new Emergency(map).BuildingOf(Of(Ill.Hung))!;
        AssertThat(map.Settlements.Single(s => s.Town.Path == @"root\cimv2").Districts.Any(d => d.Buildings.Contains(b))).IsTrue();
    }

    [TestCase]
    public void ACityWithoutTheClassOrTheStationIsFine()
    {
        var e = new Emergency(Lay(new Town(@"root\x", ["A", "B"], null, null)));
        e.Attend([Of(Ill.Hung)]);
        Run(e, 10);
        AssertThat(e.Out.Count).IsEqual(0);
        var small = Lay(new Town(@"root\cimv2", ["Win32_Process"], null, null));
        AssertThat(small.Sights.Nearest(Duty.Police, new(0, 0)) == null).IsTrue();
        e = new Emergency(small);
        e.Attend([Of(Ill.Hung)]);
        Run(e, 100);
        AssertThat(e.Out.Single().Trip.Standing).IsTrue();
    }

    // ---------- garbage (statement 63) ----------

    [TestCase]
    public void AGarbageTruckTakesTheBuildingAway()
    {
        var map = Lay(Cimv2());
        var g = new Garbage(map);
        var b = map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings).Single(b => b.Class == "Thing7");
        g.Call(b);
        g.Call(b);
        var (way, cleared) = (new List<Piece>(), new List<Building>());
        for (var n = 0; n < 6000; n++)
        {
            g.Advance(.05, x => { cleared.Add(x); AssertThat(g.Out.Single().Trip.Standing).IsTrue(); });
            if (g.Out.Count == 0) break;
            way.Add(g.Out.Single().Trip.Vehicle);
        }
        AssertThat(cleared.Single() == b && g.Out.Count == 0).IsTrue();
        AssertThat(Far(way[0], Station(map, Duty.Garbage, b))).IsLess(1.0);
        AssertThat(Far(way[^1], Station(map, Duty.Garbage, b))).IsLess(1.0);
        OnTheRoad(map, way);
    }

    [TestCase]
    public void ManyDeletedClassesAreTakenAwayAFewAtATime()
    {
        var map = Lay(Cimv2());
        var (g, cleared) = (new Garbage(map), new List<Building>());
        var all = map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings).Take(20).ToList();
        foreach (var b in all) g.Call(b);
        for (var n = 0; n < 40000 && cleared.Count < 20; n++) { g.Advance(.05, cleared.Add); AssertThat(g.Out.Count).IsLessEqual(Garbage.AtOnce); }
        AssertThat(cleared.ToHashSet().SetEquals(all)).IsTrue();
    }

    [TestCase]
    public void ADeletedClassIsNotFoundAnyMore()
    {
        var map = Lay(Cimv2());
        var (search, e) = (new Search(map), new Emergency(map));
        var b = e.BuildingOf(Of(Ill.Hung))!;
        var before = search.For("Win32_Process").Count;
        map.Removed.Add(b);
        AssertThat(search.For("Win32_Process").Count).IsEqual(before - 1);
        AssertThat(e.BuildingOf(Of(Ill.Hung))!.Class).IsEqual("Win32_ComputerSystem");
    }
}
