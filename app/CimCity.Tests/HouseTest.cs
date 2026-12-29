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

    static IEnumerable<Thing> Of(House house, string model) => house.Things.Where(t => Art.Models[t.Model].Name == model);
    // How far a thing reaches from its middle, as it's turned.
    static (float x, float z) Half(Thing t)
    {
        var (size, turned) = (Art.Models[t.Model].Size, Math.Abs(MathF.Sin(t.Degrees * MathF.PI / 180)) > .7f);
        float w = (float)size[0] * t.Wide / 2, d = (float)size[2] * t.Deep / 2;
        return turned ? (d, w) : (w, d);
    }

    [TestCase(1, 1, 1)]
    [TestCase(2, 2, 1)]
    [TestCase(3, 4, 2)]
    [TestCase(4, 4, 2)]
    public void EveryResidentHasARoomOfItsOwn(int residents, int rooms, int floors)
    {
        var house = new House("Win32_Thing", "house-2a", Some(residents));
        AssertThat(house.Rooms.Count).IsEqual(rooms);
        AssertThat(string.Join(" ", house.Rooms.Where(r => r.Resident != null).Select(r => r.Resident!.Value))).IsEqual(string.Join(" ", Enumerable.Range(0, residents)));
        AssertThat(house.Rooms.Select(r => r.Y).Distinct().Count()).IsEqual(floors);
        // No two rooms share any space.
        foreach (var a in house.Rooms) foreach (var b in house.Rooms.Where(b => b != a)) AssertThat(a.Y != b.Y || Math.Abs(a.X - b.X) >= House.RoomWide).IsTrue();
        foreach (var r in house.Rooms) AssertThat(r.X >= 0 && r.X + House.RoomWide <= house.Wide + .001f && r.Y + House.FloorHigh <= house.High + .001f).IsTrue();
    }

    [TestCase]
    public void AHouseIsForOneToFourResidents()
    {
        AssertThat(string.Join(" ", new[] { 0, 1, 4, 5, 2000 }.Select(House.Fits))).IsEqual("False True True False False");
        AssertThrown(() => new House("Win32_Thing", "house-2a", Some(5))).IsInstanceOf<ArgumentException>();
    }

    [TestCase]
    public void TwoFloorsHaveStairsAndOneDoesNot()
    {
        if (!Art.HasRooms) return;   // a build without the licensed models draws no rooms
        AssertThat(string.Join(" ", Enumerable.Range(1, 4).Select(n => Of(new House("Win32_Thing", "house-2a", Some(n)), "stairs").Count()))).IsEqual("0 0 1 1");
    }

    // The roof is that of the building the user went into.
    [TestCase]
    public void EveryHouseOnTheMapHasItsOwnRoof()
    {
        if (!Art.HasRooms) return;
        foreach (var m in Art.Models.Where(m => m.Band is 1 or 2))
        {
            var house = new House("Win32_Thing", m.Name, Some(4));
            var roof = house.Things.Single(t => Art.Models[t.Model].Name.StartsWith("roof-"));
            AssertThat(Art.Models[roof.Model].Name).IsEqual("roof-" + m.Name["house-".Length..]);
            AssertThat(Half(roof).x * 2).IsGreaterEqual(house.Wide);
            AssertThat(Math.Abs(roof.Y - house.High)).IsLess(.05f);
        }
    }

    // Whatever the class, its furniture stands inside the room and nothing stands in anything else.
    [TestCase]
    public void FurnitureStandsInItsRoomAndNotInOtherFurniture()
    {
        if (!Art.HasRooms) return;
        string[] shell = ["room-wall", "room-wall-far", "room-floor", "stairs"], on = ["monitor", "keyboard", "plant", "tv", "books-a", "books-b"], under = ["chair"];
        var wrong = new List<string>();
        var houses = Enumerable.Range(0, 12).Select(n => (name: "Win32_Thing" + n, all: Some(4)))
            .Append((name: "Win32_LogicalDisk", all: Enumerable.Range(0, 4).Select(n => Disk($"{n}:", "", TB, 0)).ToList()));
        foreach (var (name, all) in houses)
        {
            var house = new House(name, "house-2a", all);
            var things = house.Things.Where(t => Art.Models[t.Model].Name is var m && !shell.Contains(m) && !m.StartsWith("roof-")).ToList();
            foreach (var t in things)
            {
                var (x, z) = Half(t);
                if (!house.Rooms.Any(r => t.X - x >= r.X && t.X + x <= r.X + House.RoomWide && t.Y >= r.Y && t.Y < r.Y + House.FloorHigh) || Math.Abs(t.Z) + z > House.Deep / 2 + .02f)
                    wrong.Add($"{name}: {Art.Models[t.Model].Name} at {t.X:F1} {t.Y:F1} {t.Z:F1}");
            }
            var standing = things.Where(t => Art.Models[t.Model].Name is var m && !on.Contains(m) && !under.Contains(m)).ToList();
            foreach (var a in standing)
                foreach (var b in standing.SkipWhile(b => b != a).Skip(1))
                    if (Math.Abs(a.Y - b.Y) < 1 && Math.Abs(a.X - b.X) < Half(a).x + Half(b).x - .02f && Math.Abs(a.Z - b.Z) < Half(a).z + Half(b).z - .02f)
                        wrong.Add($"{name}: {Art.Models[a.Model].Name} in {Art.Models[b.Model].Name} at {a.X:F1} {a.Y:F1}");
        }
        AssertThat(string.Join("; ", wrong.Distinct())).IsEqual("");
    }

    // The books show how full a disk is: each of 20 squares is 5%.
    [TestCase(1000UL, 1000UL, 0)]
    [TestCase(1000UL, 820UL, 4)]
    [TestCase(1000UL, 350UL, 13)]
    [TestCase(1000UL, 0UL, 20)]
    public void BooksShowHowFullADiskIs(ulong size, ulong free, int squares)
    {
        if (!Art.HasRooms) return;
        var house = new House("Win32_LogicalDisk", "house-1a", [Disk("C:", "", size, free)]);
        AssertThat(Of(house, "bookcase").Count()).IsEqual(5);
        AssertThat(Of(house, "books-a").Count() + Of(house, "books-b").Count()).IsEqual(squares);
        // The other class with disks in it names the same thing differently.
        var volume = new House("Win32_Volume", "house-1a", [With(("Name", @"C:\"), ("Capacity", size), ("FreeSpace", free), ("DriveType", 3u))]);
        AssertThat(Of(volume, "books-a").Count() + Of(volume, "books-b").Count()).IsEqual(squares);
    }

    // Nothing in a room says something that isn't so: a drive with no disk in it isn't an empty disk, and other classes have no bookcases.
    [TestCase]
    public void OnlyWhatIsKnownIsShown()
    {
        var empty = Disk("E:", null, null, null, 5);
        AssertThat(House.Title("Win32_LogicalDisk", empty, 0)).IsEqual("E:");
        AssertThat(House.Note("Win32_LogicalDisk", empty)).IsEqual("Nothing in it");
        if (!Art.HasRooms) return;
        AssertThat(Of(new House("Win32_LogicalDisk", "house-1a", [empty]), "bookcase").Count()).IsEqual(0);
        AssertThat(Of(new House("Win32_Thing", "house-1a", Some(1)), "bookcase").Count()).IsEqual(0);
    }

    [TestCase]
    public void ANetworkDiskHasOtherWalls()
    {
        if (!Art.HasRooms) return;
        var house = new House("Win32_LogicalDisk", "house-2a", [Disk("C:", "", TB, GB), Disk("P:", "Plex", TB, GB, 4)]);
        var far = Of(house, "room-wall-far").ToList();
        AssertThat(far.Count).IsGreater(0);
        AssertThat(far.All(t => t.X >= house.Rooms[1].X && t.X <= house.Rooms[1].X + House.RoomWide)).IsTrue();
        AssertThat(Of(house, "room-wall").Any(t => t.X > house.Rooms[1].X + .1f)).IsFalse();
    }

    // Sizes as Windows' own Explorer gives them.
    [TestCase]
    public void ADisksSignSaysHowFullItIs()
    {
        var disk = Disk("F:", "Storage2", 2 * TB, 700 * GB);
        AssertThat(House.Title("Win32_LogicalDisk", disk, 0)).IsEqual("F:  Storage2");
        AssertThat(House.Note("Win32_LogicalDisk", disk)).IsEqual("66% full, 700 GB free");
        AssertThat(House.Note("Win32_LogicalDisk", Disk("P:", "Plex", 16 * TB, 5 * TB, 4))).IsEqual("Network, 69% full, 5.0 TB free");
        AssertThat(House.Note("Win32_LogicalDisk", Disk("X:", "", 100 * GB, GB / 2))).IsEqual("99% full, 512 MB free");
        AssertThat(House.Note("Win32_Thing", Some(1)[0])).IsEqual("");
    }

    [TestCase]
    public void AResidentGoesByTheBestNameItHas()
    {
        AssertThat(House.Title("X", With(("Name", "svc"), ("DisplayName", "A Service")), 0)).IsEqual("A Service");
        AssertThat(House.Title("X", With(("Caption", "Longer"), ("Name", " Short ")), 0)).IsEqual("Short");
        // Windows puts its folder and its partition after the operating system's name.
        AssertThat(House.Title("Win32_OperatingSystem", With(("Name", @"Windows Server|C:\Windows|\Device\Harddisk0")), 0)).IsEqual("Windows Server");
        AssertThat(House.Title("X", new Resident([("Colour", "red"), ("Tag", "T-1")], ["Tag"]), 0)).IsEqual("T-1");
        AssertThat(House.Title("X", With(("Name", ""), ("Colour", "red")), 2)).IsEqual("Number 3");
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

    // The real thing, compared with what .NET says about this device.
    [TestCase]
    public void ThisDevicesDisksAreRead()
    {
        var disks = Wmi.Reader.Residents(@"root\cimv2", "Win32_LogicalDisk", 100, CancellationToken.None);
        AssertThat(string.Join(" ", disks.Select(d => d["DeviceID"]).Order())).IsEqual(string.Join(" ", System.IO.DriveInfo.GetDrives().Select(d => d.Name[..2]).Order()));
        var c = disks.Single(d => "C:".Equals(d["DeviceID"]));
        AssertThat(Resident.Text(c["Size"])).IsEqual($"{new System.IO.DriveInfo("C").TotalSize}");
        AssertThat(c.Properties.Count).IsGreater(30);
        AssertThat(string.Join(" ", c.Keys)).IsEqual("DeviceID");
    }

    [TestCase]
    public void NoMoreIsReadThanIsAskedFor() =>
        AssertThat(Wmi.Reader.Residents(@"root\cimv2", "Win32_Process", 5, CancellationToken.None).Count).IsEqual(5);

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
