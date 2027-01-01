// The city's layout: settlements, districts, streets and plots (#83, statements 8 to 11, 14 and 15). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class CityMapTest
{
    const string Here = "0f8fad5b-d9cb-469f-a165-70867728950e", There = "7c9e6679-7425-40de-944b-e07fc1f90ae7";   // two machine IDs, made up

    static Town Town(string path, int classes, string about = "Win32_Thing") =>
        new(path, Enumerable.Range(0, classes).Select(n => about + n).ToList(), null, null);

    // As big as a real device: this many classes in each namespace, about every subject.
    static List<Town> Device()
    {
        string[] about = ["Win32_NetworkAdapter", "Win32_Process", "Win32_Service", "Win32_Disk", "Win32_UserAccount", "Win32_Printer", "Win32_PerfRawData_", "CIM_Processor", "MSFT_Product", "Win32_SystemSetting", "Win32_StartTrace", "Thing"];
        int[] sizes = [12, 1281, 1479, 873, 678, 432, 402, 319, 318, 208, 151, 104, 51, 49, 45, 45, 40, 32, 25, 23, 21, 21, 18, 17, 14, 14, 13, 12, 12, 0, 1, 2];
        return sizes.Select((n, i) => new Town(i == 0 ? "root" : i == 1 ? @"root\cimv2" : i % 5 == 0 ? $@"root\cimv2\ns{i}" : $@"root\ns{i}",
            Enumerable.Range(0, n).Select(c => $"{about[c * 7 % 12 * (c % 3) % 12]}{c}").ToList(), null, null)).ToList();
    }

    static readonly Lazy<CityMap> Big = new(() => CityMap.Lay(Device(), Dice.Device(Here)));
    static IEnumerable<Building> Buildings(CityMap map) => map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings);
    static IEnumerable<Cell> Plots(Settlement s) => s.Districts.SelectMany(d => d.Buildings.Select(b => b.At).Concat(d.Parks));

    [TestCase(0, "Village")]
    [TestCase(49, "Village")]
    [TestCase(50, "Town")]
    [TestCase(499, "Town")]
    [TestCase(500, "City")]
    public void TheClassCountMakesItAVillageATownOrACity(int classes, string kind)
    {
        // The name says nothing: cimv2 with a few classes is a village.
        foreach (var path in new[] { @"root\cimv2", @"root\other" })
            AssertThat(CityMap.Lay([Town(path, classes)], 1).Settlements.Single().Kind.ToString()).IsEqual(kind);
    }

    [TestCase("Win32_NetworkAdapterConfiguration", "Networking")]
    [TestCase("Win32_IP4RouteTable", "Networking")]
    [TestCase("Win32_Process", "Processes")]
    [TestCase("Win32_Processor", "Hardware")]
    [TestCase("Win32_SerialPort", "Hardware")]
    [TestCase("Win32_PnPEntity", "Hardware")]
    [TestCase("Win32_Service", "Services")]
    [TestCase("Win32_LoadOrderGroup", "Services")]
    [TestCase("Win32_UserAccount", "Security")]
    [TestCase("Win32_LogicalDisk", "Storage")]
    [TestCase("CIM_DataFile", "Storage")]
    [TestCase("Win32_PrinterDriver", "Printing")]
    [TestCase("Win32_Product", "Software")]
    [TestCase("Win32_OperatingSystem", "System")]
    [TestCase("Win32_PerfFormattedData_Tcpip_NetworkInterface", "Performance")]
    [TestCase("Win32_ProcessStartTrace", "Events")]
    [TestCase("CIM_Dependency", "Civic Centre")]
    public void AClassGoesToTheDistrictOfItsSubject(string name, string district) => AssertThat(Subjects.Of(name)).IsEqual(district);

    // On this very device. System also takes any Win32 class that no other subject knows, so it has to stay small.
    [TestCase]
    public async Task Cimv2sWin32ClassesFallIntoSubjects()
    {
        var classes = await Task.Run(() => Wmi.Reader.Classes(@"root\cimv2", CancellationToken.None));
        var win32 = classes.Where(c => c.StartsWith("Win32_", StringComparison.OrdinalIgnoreCase)).ToList();
        AssertThat(win32.Count).IsGreater(500);
        AssertThat(win32.Count(c => Subjects.Of(c) == Subjects.General)).IsEqual(0);
        AssertThat(win32.Count(c => Subjects.Of(c) == "System") * 10).IsLess(win32.Count);
        var city = CityMap.Lay([new Town(@"root\cimv2", classes, null, null)], 1).Settlements.Single();
        foreach (var name in new[] { "Hardware", "Networking", "Processes", "Services", "Security", "Storage" })
            AssertThat(city.Districts.Any(d => d.Name == name)).IsTrue();
    }

    [TestCase]
    public void EveryClassHasOneBuildingAndItsOwnPlot()
    {
        foreach (var (town, s) in Device().Zip(Big.Value.Settlements))
        {
            AssertThat(s.Town.Path).IsEqual(town.Path);
            AssertThat(string.Join("|", s.Districts.SelectMany(d => d.Buildings).Select(b => b.Class).Order())).IsEqual(string.Join("|", town.Classes.Order()));
        }
        var plots = Big.Value.Settlements.SelectMany(Plots).ToList();
        AssertThat(plots.Distinct().Count()).IsEqual(plots.Count);
        AssertThat(plots.Count(Big.Value.Roads.Contains)).IsEqual(0);
    }

    // Statement 11, across the whole device: from any building's own street, every other building can be reached.
    [TestCase]
    public void EveryBuildingIsReachableByRoad()
    {
        var roads = Big.Value.Roads;
        AssertThat(Buildings(Big.Value).Count(b => roads.Contains(b.Front) && Cell.Ways.Any(w => b.At + w == b.Front))).IsEqual(Device().Sum(t => t.Classes.Count));
        var seen = new HashSet<Cell> { roads.First() };
        var next = new Stack<Cell>(seen);
        while (next.TryPop(out var c)) foreach (var w in Cell.Ways) if (roads.Contains(c + w) && seen.Add(c + w)) next.Push(c + w);
        AssertThat(seen.Count).IsEqual(roads.Count);
    }

    // Roads are one tile wide, so a 2 by 2 square of road would be a car park.
    [TestCase]
    public void NoTwoRoadsRunSideBySide() => AssertThat(Big.Value.Roads.Count(c =>
        new Cell[] { new(1, 0), new(0, 1), new(1, 1) }.All(d => Big.Value.Roads.Contains(c + d)))).IsEqual(0);

    // Statement 10: not a grid of boxes. In a grid every crossroads and block is the same; here streets also end, bend and
    // meet in threes, and no street is as long as the city is wide.
    [TestCase]
    public void TheStreetsAreNotAGrid()
    {
        var city = Big.Value.Settlements.Single(s => s.Town.Path == @"root\cimv2");
        var own = city.Districts.SelectMany(d => d.Buildings).Select(b => b.Front).ToHashSet();
        int[] arms = new int[5];
        var bends = 0;
        foreach (var c in own)
        {
            var on = Cell.Ways.Where(w => Big.Value.Roads.Contains(c + w)).ToList();
            arms[on.Count]++;
            if (on.Count == 2 && on[0] + on[1] != default) bends++;
        }
        AssertThat(arms[1]).IsGreater(5);
        AssertThat(bends).IsGreater(5);
        AssertThat(arms[3]).IsGreater(arms[4]);
        var width = own.Max(c => c.X) - own.Min(c => c.X);
        foreach (var c in own) AssertThat(Enumerable.Range(0, width).All(n => own.Contains(c + new Cell(n, 0)))).IsFalse();
    }

    [TestCase]
    public void SettlementsKeepApart()
    {
        var boxes = Big.Value.Settlements.Select(s => Plots(s).ToList()).Select(p => (w: p.Min(c => c.X), e: p.Max(c => c.X), n: p.Min(c => c.Y), s: p.Max(c => c.Y))).ToList();
        for (var a = 0; a < boxes.Count; a++)
            for (var b = 0; b < a; b++)
                AssertThat(boxes[a].w > boxes[b].e + 3 || boxes[b].w > boxes[a].e + 3 || boxes[a].n > boxes[b].s + 3 || boxes[b].n > boxes[a].s + 3).IsTrue();
    }

    // Statement 15. WMI doesn't promise an order, so that must not matter either.
    [TestCase]
    public void TheSameDeviceGivesTheSameCity()
    {
        AssertThat(Big.Value.Fingerprint().Length).IsEqual(12);
        AssertThat(CityMap.Lay(Device(), Dice.Device(Here)).Fingerprint()).IsEqual(Big.Value.Fingerprint());
        AssertThat(CityMap.Lay(Device().Select(t => t with { Classes = t.Classes.Reverse().ToList() }).ToList(), Dice.Device(Here)).Fingerprint()).IsEqual(Big.Value.Fingerprint());
    }

    // The same Windows on another machine: the same classes, but other streets.
    [TestCase]
    public void AnotherDeviceGivesAVisiblyDifferentCity()
    {
        static HashSet<Cell> Streets(CityMap m, string path)
        {
            var s = m.Settlements.Single(s => s.Town.Path == path);
            return s.Districts.SelectMany(d => d.Buildings).Select(b => b.Front - s.Centre).ToHashSet();
        }
        var other = CityMap.Lay(Device(), Dice.Device(There));
        foreach (var path in new[] { @"root\cimv2", @"root\ns2", @"root\ns3" })
        {
            HashSet<Cell> a = Streets(Big.Value, path), b = Streets(other, path);
            AssertThat(a.Intersect(b).Count() * 2).IsLess(a.Union(b).Count());
        }
        AssertThat(Big.Value.Settlements.Zip(other.Settlements).Count(p => p.First.Centre == p.Second.Centre)).IsLess(3);
    }

    // Windows adds a class now and then. The city must not be rebuilt for it.
    [TestCase]
    public void ANewClassMovesAlmostNothing()
    {
        var more = Device().Select(t => t.Path == @"root\cimv2" ? t with { Classes = [.. t.Classes, "Win32_NetworkNewcomer"] } : t).ToList();
        var map = CityMap.Lay(more, Dice.Device(Here));
        AssertThat(map.Roads.SetEquals(Big.Value.Roads)).IsTrue();
        var before = Buildings(Big.Value).Select(b => (b.Class, b.At)).ToHashSet();
        AssertThat(Buildings(map).Count(b => !before.Contains((b.Class, b.At)))).IsBetween(1, 30);
    }

    // Statement 12: the computer has a tower in the centre of its city, on a plot of its own, and faces the street to the south, where the viewer is.
    [TestCase]
    public void TheComputersTowerStandsInTheCentreOfItsCity()
    {
        var towns = Device().Select(t => t.Path == @"root\cimv2" ? t with { Classes = [.. t.Classes, "Win32_ComputerSystem"] } : t).ToList();
        for (var device = 0; device < 12; device++)
        {
            var map = CityMap.Lay(towns, Dice.Device($"device {device}"));
            var tower = Buildings(map).Single(b => b.Tower);
            AssertThat(tower.Class).IsEqual("Win32_ComputerSystem");
            AssertThat(Buildings(map).Count(b => b.Class == tower.Class)).IsEqual(1);
            var city = map.Settlements.Single(s => s.Town.Path == @"root\cimv2");
            var own = city.Districts.Single(d => d.Buildings.Contains(tower));
            AssertThat(own.Name == "City Centre" && own.Buildings.Count == 1 && own.Parks.Count == 0).IsTrue();
            AssertThat(tower.Front == tower.At + new Cell(0, 1) && map.Roads.Contains(tower.Front)).IsTrue();
            int Far(Cell c) => Math.Abs(c.X - city.Centre.X) + Math.Abs(c.Y - city.Centre.Y);
            var plots = Plots(city).ToList();
            AssertThat(plots.Distinct().Count()).IsEqual(plots.Count);
            AssertThat(plots.Count(c => Far(c) < Far(tower.At)) * 10).IsLess(plots.Count);
        }
    }

    // In a town or a village it's a building like any other, and a city without that class has no tower.
    [TestCase]
    public void NoTowerStandsOutsideACity()
    {
        foreach (var (classes, towers) in new[] { (498, 0), (499, 1) })
        {
            var map = CityMap.Lay([Town(@"root\cimv2", classes) is var t ? t with { Classes = [.. t.Classes, "Win32_ComputerSystem"] } : t], 1);
            AssertThat(Buildings(map).Count(b => b.Tower)).IsEqual(towers);
            AssertThat(Buildings(map).Count(b => b.Class == "Win32_ComputerSystem")).IsEqual(1);
        }
        AssertThat(Buildings(Big.Value).Count(b => b.Tower)).IsEqual(0);
    }

    // Windows keeps a copy of most classes in each language in a namespace of its own, such as root\cimv2\ms_409, and on a server that's a city too.
    // There's one computer, so there's one tower: in the namespace nearest the root, whatever the order they're read in. The copy is a building like any other.
    [TestCase]
    public void ThereIsOneTowerThoughTwoCitiesHaveTheClass()
    {
        var own = Town(@"root\cimv2", 1281) is var a ? a with { Classes = [.. a.Classes, "Win32_ComputerSystem"] } : a;
        var copy = Town(@"root\cimv2\ms_409", 678) is var b ? b with { Classes = [.. b.Classes, "Win32_ComputerSystem"] } : b;
        foreach (var towns in new Town[][] { [own, copy], [copy, own] })
        {
            var map = CityMap.Lay(towns, 1);
            AssertThat(map.Settlements.Count(s => s.Kind == Kind.City)).IsEqual(2);
            AssertThat(map.Settlements.Single(s => s.Districts.Any(d => d.Buildings.Any(h => h.Tower))).Town.Path).IsEqual(@"root\cimv2");
            AssertThat(Buildings(map).Count(h => h.Tower)).IsEqual(1);
            AssertThat(Buildings(map).Count(h => h.Class == "Win32_ComputerSystem")).IsEqual(2);
        }
        // A small namespace with the class doesn't take it away, though it comes before root\cimv2. Without that one, a city has it.
        var small = new Town(@"root\appx", ["Win32_ComputerSystem", "Other"], null, null);
        AssertThat(CityMap.Lay([small, own, copy], 1).Settlements.Single(s => s.Districts.Any(d => d.Buildings.Any(h => h.Tower))).Town.Path).IsEqual(@"root\cimv2");
        AssertThat(CityMap.Lay([small, own with { Path = @"root\own" }], 1).Settlements.Single(s => s.Districts.Any(d => d.Buildings.Any(h => h.Tower))).Town.Path).IsEqual(@"root\own");
        // Nor does the copy get one when the class's own namespace is no city.
        AssertThat(Buildings(CityMap.Lay([own with { Classes = [.. own.Classes.TakeLast(400)] }, copy], 1)).Count(h => h.Tower)).IsEqual(0);
    }

    // Statement 17: it can't be entered, but it's there, with ground to fence off and a road to it.
    [TestCase]
    public void ANamespaceThatCannotBeReadHasGroundAndARoad()
    {
        var locked = new Town(@"root\locked", [], new Unreadable(Mark.Fence, "Fenced off", "no entry"), null);
        var map = CityMap.Lay([Town("root", 12), locked], 1);
        var plots = Plots(map.Settlements[1]).ToList();
        AssertThat(plots.Count).IsGreater(3);
        AssertThat(plots.All(p => Cell.Ways.Any(w => map.Roads.Contains(p + w)))).IsTrue();
    }

    [TestCase]
    public void AVeryLargeDeviceIsLaidOutInTime()
    {
        var time = System.Diagnostics.Stopwatch.StartNew();
        CityMap.Lay([Town("root", 5000), .. Enumerable.Range(0, 400).Select(n => Town($@"root\n{n}", 10 + n % 60))], 1);
        AssertThat(time.Elapsed.TotalSeconds).IsLess(30);
    }

    [TestCase]
    public void TheMachineIdIsOnlyEverAHash()
    {
        AssertThat(Dice.Device(Here) == Dice.Device(" " + Here.ToUpperInvariant() + "\n")).IsTrue();   // however it's written
        AssertThat(Dice.Device(Here) == Dice.Device(There)).IsFalse();
        // Salted: not the plain hash that anyone else would make of the same ID.
        AssertThat(Dice.Device(Here) == BitConverter.ToUInt64(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Here)))).IsFalse();
    }
}
