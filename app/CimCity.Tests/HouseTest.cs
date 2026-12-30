// The inside of a class with one to four instances: a room for each of them (#85). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class HouseTest
{
    static Resident With(params (string, object?)[] properties) => new(properties, []);
    static Resident Disk(string id, string? volume, ulong? size, ulong? free, uint type = 3) =>
        With(("Name", id), ("VolumeName", volume), ("Size", size), ("FreeSpace", free), ("DriveType", type));
    static List<Resident> Some(int n) => Enumerable.Range(1, n).Select(i => With(("Name", $"Thing {i}"))).ToList();
    const ulong TB = 1UL << 40, GB = 1UL << 30;

    static Model AHouse => Art.Models.First(m => m.InView != null);
    static IEnumerable<string> Parts(House h) => h.Parts.Select(p => Art.Models[p.Model].Name);

    [TestCase]
    public void AHouseIsForOneToFourResidents()
    {
        AssertThat(string.Join(" ", new[] { 0, 1, 4, 5, 2000 }.Select(House.Fits))).IsEqual("False True True False False");
        if (!Art.HasRooms) return;   // a build without the licensed models draws no rooms
        AssertThrown(() => new House(AHouse, "Win32_Thing", Some(5))).IsInstanceOf<ArgumentException>();
    }

    // The floor of each room is inside the house, and no two rooms share any of it.
    [TestCase]
    public void EveryResidentHasARoomOfItsOwn()
    {
        if (!Art.HasRooms) return;
        for (var n = 1; n <= House.Most; n++)
        {
            var house = new House(AHouse, "Win32_Thing", Some(n));
            AssertThat(house.Rooms.Count).IsEqual(n);
            var fit = AHouse.InView!;
            foreach (var r in house.Rooms.Select(r => r.Room)) AssertThat(r[0] < r[3] && r[2] < r[5] && r[0] >= fit[0] && r[3] <= fit[3] && r[2] >= fit[2] && r[5] <= fit[5]).IsTrue();
            foreach (var a in house.Rooms) foreach (var b in house.Rooms.Where(b => b != a))
                AssertThat(Math.Min(a.Room[3], b.Room[3]) - Math.Max(a.Room[0], b.Room[0]) < .01 || Math.Min(a.Room[5], b.Room[5]) - Math.Max(a.Room[2], b.Room[2]) < .01).IsTrue();
        }
    }

    // The inside belongs to the outside: the walls are those of the house on the map, in its colours.
    [TestCase]
    public void TheRoomsAreThoseOfTheHouseOnTheMap()
    {
        if (!Art.HasRooms) return;
        foreach (var m in Art.Models.Where(m => m.Band is 1 or 2))
        {
            AssertThat(m.InView != null && m.Scheme != null).IsTrue();
            AssertThat(string.Join(" ", Parts(new House(m, "X", Some(4))))).IsEqual($"shell-{m.Scheme} front-{m.Scheme} roof-{m.Scheme} inner-{m.Scheme}-4 rooms-4");
            AssertThat(string.Join(" ", Parts(new House(m, "X", Some(1))))).IsEqual($"shell-{m.Scheme} front-{m.Scheme} roof-{m.Scheme} rooms-1");
        }
        AssertThat(Art.Models.Where(m => m.Band == 1).Select(m => m.Scheme).Distinct().Count()).IsGreater(2);
        // A class that grows from one instance to two keeps its colours.
        foreach (var n in Enumerable.Range(0, 50)) AssertThat(Art.Models[Art.Building("Class" + n, 1)].Scheme == Art.Models[Art.Building("Class" + n, 2)].Scheme).IsTrue();
    }

    // The viewer looks at the front, and that's never on the far side: the front faces its street, or else the way opposite.
    [TestCase]
    public void AHousesFrontCanBeSeenFromTheSouth()
    {
        if (!Art.HasRooms) return;
        foreach (var way in Enumerable.Range(0, 4))
        {
            var at = new Cell(5, 5);
            AssertThat(Scenery.House(new Building("X", at, at + Cell.Ways[way]), 1).Turn).IsEqual(way switch { 0 or 2 => 2, _ => 3 });
        }
    }

    // A cardboard box for each tenth of a disk that's in use, and all of them inside its own room.
    [TestCase(1000UL, 1000UL, 0)]
    [TestCase(1000UL, 820UL, 2)]
    [TestCase(1000UL, 350UL, 7)]
    [TestCase(1000UL, 0UL, 10)]
    public void BoxesShowHowFullADiskIs(ulong size, ulong free, int boxes)
    {
        if (!Art.HasRooms) return;
        for (var n = 1; n <= House.Most; n++)
        {
            var house = new House(AHouse, "Win32_LogicalDisk", [.. Enumerable.Repeat(Disk("C:", "", size, free), n)]);
            AssertThat(house.Boxes.Count).IsEqual(boxes * n);
            foreach (var r in house.Rooms.Select(r => r.Room)) AssertThat(house.Boxes.Count(b => b.X > r[0] && b.X < r[3] && b.Z > r[2] && b.Z < r[5])).IsEqual(boxes);
            // None of them stands in another.
            foreach (var a in house.Boxes) foreach (var b in house.Boxes.Where(b => b != a)) AssertThat(Math.Abs(a.Y - b.Y) > .25 || Math.Abs(a.X - b.X) > .3 || Math.Abs(a.Z - b.Z) > .3 || a.X == b.X && a.Z == b.Z && a.Y == b.Y).IsTrue();
        }
        // The other class with disks in it names the same thing differently.
        AssertThat(new House(AHouse, "Win32_Volume", [With(("Name", @"C:\"), ("Capacity", size), ("FreeSpace", free), ("DriveType", 3u))]).Boxes.Count).IsEqual(boxes);
        AssertThat(new House(AHouse, "Win32_Thing", Some(3)).Boxes.Count).IsEqual(0);
    }

    // ---------- what the panel says ----------

    static string Said(Story s) => string.Join(" | ", s.Tiles.Select(t => $"{t.Value} {t.Label}"));
    static string Told(Story s) => string.Join(" | ", s.Residents.Select(r => $"{r.Title}: {r.Short}; {r.Long}; {(r.Share is { } x ? $"{x:F2}" : "-")}"));

    // Sizes as Windows' own Explorer gives them, cut off and not rounded.
    [TestCase]
    public void DisksSayHowFullTheyAre()
    {
        var s = new Story("Win32_LogicalDisk", [Disk("C:", "", 930 * GB, 764 * GB), Disk("P:", "Plex", 16 * TB, 4803 * GB, 4)]);
        AssertThat(Said(s)).IsEqual("2 instances | 16.9 TB in total | 5.43 TB free");
        AssertThat(Told(s)).IsEqual("C:: 18% full; 764 GB free of 930 GB; 0.18 | P:  Plex: 71% full; Network, 4.69 TB free of 16.0 TB; 0.71");
        AssertThat(s.Residents[1].Sign).IsEqual("Network, 71% full, 4.69 TB free");
        AssertThat(Told(new Story("Win32_LogicalDisk", [Disk("X:", "", 100 * GB, GB / 4)]))).IsEqual("X:: 99% full; 256 MB free of 100 GB; 1.00");
    }

    // Nothing says something that isn't so: a drive with no disk in it isn't an empty disk.
    [TestCase]
    public void OnlyWhatIsKnownIsShown()
    {
        var empty = Disk("E:", null, null, null, 5);
        var s = new Story("Win32_LogicalDisk", [empty]);
        AssertThat(Told(s)).IsEqual("E:: Nothing in it; ; -");
        AssertThat(Said(s)).IsEqual("1 instance");
        AssertThat(Told(new Story("Win32_LogicalDisk", [Disk("Z:", null, null, null, 4)]))).IsEqual("Z:: Not connected; Network; -");
        if (Art.HasRooms) AssertThat(new House(AHouse, "Win32_LogicalDisk", [empty]).Boxes.Count).IsEqual(0);
    }

    [TestCase]
    public void AProcessorSaysHowBusyItIs()
    {
        Resident Chip(object? load) => With(("DeviceID", "CPU0"), ("Name", "Some Chip"), ("NumberOfCores", 8u), ("MaxClockSpeed", 3600u), ("LoadPercentage", load));
        var s = new Story("Win32_Processor", [Chip((ushort)18), Chip(null)]);
        AssertThat(Said(s)).IsEqual("2 instances | 16 cores | 3.6 GHz top speed");
        AssertThat(Told(s)).IsEqual("Some Chip: 18% busy; ; 0.18 | Some Chip: ; ; -");
    }

    // Any other class: how many there are, what they're called, and that the furniture means nothing.
    [TestCase]
    public void AnyOtherClassSaysWhatItCan()
    {
        var s = new Story("Win32_Thing", Some(3));
        AssertThat(Said(s)).IsEqual("3 instances");
        AssertThat(Told(s)).IsEqual("Thing 1: ; ; - | Thing 2: ; ; - | Thing 3: ; ; -");
        AssertThat(s.Key).IsEqual("a room for each instance. The furniture means nothing.");
        AssertThat(s.About).IsEqual("");
        AssertThat(new Story("Win32_LogicalDisk", Some(2)).Key).IsEqual("a room for each disk, with a cardboard box for each tenth of it that's in use.");
        AssertThat(new Story("Win32_LogicalDisk", Some(1)).Key).IsEqual("one disk, with the whole house to itself, and a cardboard box for each tenth of it that's in use.");
    }

    static string Title(string name, Resident r) => new Story(name, [r]).Residents[0].Title;

    [TestCase]
    public void AResidentGoesByTheBestNameItHas()
    {
        AssertThat(Title("X", With(("Name", "svc"), ("DisplayName", "A Service")))).IsEqual("A Service");
        AssertThat(Title("X", With(("Caption", "Longer"), ("Name", " Short ")))).IsEqual("Short");
        // Windows puts its folder and its partition after the operating system's name.
        AssertThat(Title("Win32_OperatingSystem", With(("Name", @"Windows Server|C:\Windows|\Device\Harddisk0")))).IsEqual("Windows Server");
        AssertThat(Title("X", new Resident([("Colour", "red"), ("Tag", "T-1")], ["Tag"]))).IsEqual("T-1");
        AssertThat(new Story("X", [.. Some(2), With(("Name", ""), ("Colour", "red"))]).Residents[2].Title).IsEqual("Number 3");
        AssertThat(Title("Win32_LogicalDisk", Disk("F:", "Storage2", TB, GB))).IsEqual("F:  Storage2");
    }

    [TestCase]
    public void EveryKindOfValueCanBeRead()
    {
        AssertThat(Resident.Text(null)).IsEqual("");
        AssertThat(Resident.Text(true)).IsEqual("True");
        AssertThat(Resident.Text(18446744073709551615UL)).IsEqual("18446744073709551615");
        AssertThat(Resident.Text(new DateTime(2026, 12, 29, 7, 5, 3))).IsEqual("2026-12-29 07:05:03");
        AssertThat(Resident.Text(new ushort[] { 1, 2, 3 })).IsEqual("1, 2, 3");
        AssertThat(Resident.Text(new[] { "a", "b" })).IsEqual("a, b");
        AssertThat(Resident.Text(new byte[100000]).Length).IsLess(5000);
    }

    // ---------- the real thing ----------

    // Compared with what .NET says about this device.
    [TestCase]
    public void ThisDevicesDisksAreRead()
    {
        var disks = Wmi.Reader.Residents(@"root\cimv2", "Win32_LogicalDisk", 100, CancellationToken.None);
        AssertThat(string.Join(" ", disks.Select(d => d["DeviceID"]).Order())).IsEqual(string.Join(" ", System.IO.DriveInfo.GetDrives().Select(d => d.Name[..2]).Order()));
        var c = disks.Single(d => "C:".Equals(d["DeviceID"]));
        AssertThat(Resident.Text(c["Size"])).IsEqual($"{new System.IO.DriveInfo("C").TotalSize}");
        AssertThat(c.Properties.Count).IsGreater(30);
        AssertThat(string.Join(" ", c.Keys)).IsEqual("DeviceID");
        AssertThat(Said(new Story("Win32_Processor", Wmi.Reader.Residents(@"root\cimv2", "Win32_Processor", 4, CancellationToken.None))).Contains("GHz")).IsTrue();
    }

    // What an instance of a class would have, for a class that has none. In words, not in WMI's.
    [TestCase]
    public void TheKindsOfValueOfAClassAreRead()
    {
        string Shape(string name) => string.Join("|", Wmi.Reader.Shape(@"root\cimv2", name, CancellationToken.None).Select(p => $"{p.Name}={p.Kind}"));
        var disk = Shape("Win32_LogicalDisk");
        foreach (var p in new[] { "DeviceID=Text", "Size=Number", "Compressed=Yes or no", "InstallDate=Date and time", "PowerManagementCapabilities=List of numbers" }) AssertThat($"|{disk}|").Contains($"|{p}|");
        AssertThat(Shape("Win32_LogicalDiskToPartition")).Contains("Antecedent=Another instance");
        AssertThat(Shape("Win32_TapeDrive")).Contains("Name=Text");   // hardly any device has one of these
        // The same properties that an instance has.
        AssertThat(string.Join("|", Wmi.Reader.Shape(@"root\cimv2", "Win32_LogicalDisk", CancellationToken.None).Select(p => p.Name).Order()))
            .IsEqual(string.Join("|", Wmi.Reader.Residents(@"root\cimv2", "Win32_LogicalDisk", 1, CancellationToken.None)[0].Properties.Select(p => p.Name).Order()));
    }

    [TestCase]
    public void NoMoreIsReadThanIsAskedFor() =>
        AssertThat(Wmi.Reader.Residents(@"root\cimv2", "Win32_Process", 5, CancellationToken.None).Count).IsEqual(5);

    // The classes at the other end of a class's associations. Never one with no instances of its own, or a distant parent's.
    [TestCase]
    public void TheClassesThatAClassIsLinkedToAreRead()
    {
        var time = System.Diagnostics.Stopwatch.StartNew();
        var disk = Wmi.Reader.Links(@"root\cimv2", "Win32_LogicalDisk", CancellationToken.None);
        Console.WriteLine($"links in {time.Elapsed.TotalSeconds:F1} s: {string.Join(" ", disk)}");
        AssertThat(string.Join(" ", new[] { "Win32_DiskPartition", "Win32_Directory", "Win32_QuotaSetting" }.Except(disk))).IsEqual("");
        AssertThat(string.Join(" ", disk.Order(StringComparer.OrdinalIgnoreCase).Distinct())).IsEqual(string.Join(" ", disk));
        AssertThat(disk.Contains("Win32_LogicalDisk") || disk.Contains("Win32_1394Controller")).IsFalse();
        time.Restart();
        AssertThat(Wmi.Reader.Links(@"root\cimv2", "Win32_Processor", CancellationToken.None).Contains("Win32_CacheMemory")).IsTrue();
        AssertThat(time.Elapsed.TotalSeconds).IsLess(2);   // a namespace's associations are read once
    }

    // Reading one of Windows Installer's classes may repair programs.
    [TestCase]
    public async Task AnInstallerClassIsNeverEntered()
    {
        var time = System.Diagnostics.Stopwatch.StartNew();
        var (residents, problem) = await Region.Get(t => Wmi.Reader.Residents(@"root\cimv2", "Win32_Product", 5, t), TimeSpan.FromSeconds(60), CancellationToken.None);
        AssertThat(residents == null).IsTrue();
        AssertThat(problem!.Sign).IsEqual("Not read: reading it could change this device");
        AssertThat(time.Elapsed.TotalSeconds).IsLess(10);
    }
}
