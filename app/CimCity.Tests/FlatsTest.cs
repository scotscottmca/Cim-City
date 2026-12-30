// The block of flats of a class with 5 to 99 instances: a flat for each of them, in the building it is on the map (#85). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class FlatsTest
{
    static Resident With(params (string, object?)[] properties) => new(properties, []);
    static Model For(int instances, string name = "Win32_Thing") => Art.Models[Art.Building(name, Art.Size(instances))];
    static Flats Block(int n, string name = "Win32_Thing", Func<int, bool?>? used = null) => new(For(n, name), name, [.. Enumerable.Range(0, n).Select(used ?? (_ => null))]);
    static IEnumerable<int> Counts => Enumerable.Range(5, 95);
    static string Name(Fitting f) => Art.Models[f.Model].Name;

    // The block has room for everyone, and a floor to spare at most.
    [TestCase]
    public void EveryCountHasABlockThatFitsIt()
    {
        if (!Art.HasRooms) return;   // a build without the licensed models has no flats
        foreach (var n in Counts)
        {
            var on = For(n);
            AssertThat(on.Flats != null && Flats.Holds(on) >= n && Flats.Holds(on) - n <= 2 * on.Flats[0]).IsTrue();
        }
        foreach (var n in new[] { 0, 1, 4, 100, 2000 }) AssertThat(For(n).Flats == null).IsTrue();
        AssertThat(Enumerable.Range(0, 30).Select(n => For(50, "Class" + n).Scheme).Distinct().Count()).IsEqual(2);
        // A class that grows keeps its colour.
        foreach (var c in Enumerable.Range(0, 30)) AssertThat(Counts.Select(n => For(n, "Class" + c).Scheme).Distinct().Count()).IsEqual(1);
    }

    // Statement 12: more instances, and the block is taller or has another entrance.
    [TestCase]
    public void AClassWithMoreInstancesHasABiggerBlock()
    {
        if (!Art.HasRooms) return;
        foreach (var (a, b) in Counts.Zip(Counts.Skip(1)).Select(p => (For(p.First), For(p.Second))).Where(p => p.Item1 != p.Item2))
        {
            AssertThat(b.Flats![0] > a.Flats![0] || b.Flats[0] == a.Flats[0] && b.Flats[1] > a.Flats[1] && b.Height > a.Height).IsTrue();
            AssertThat(b.Size[0] * b.Scale).IsGreaterEqual(a.Size[0] * a.Scale - .001);
        }
    }

    // Its lawn is lower than the pavement is thick.
    [TestCase]
    public void ABlockStandsOnThePavement()
    {
        foreach (var on in Art.Models.Where(m => m.Flats != null)) AssertThat(on.Rise + on.Low * on.Scale).IsGreaterEqual(Art.Models[Art.Of("pavement")].Height - 1e-6);
    }

    [TestCase]
    public void EveryInstanceHasAFlatOfItsOwn()
    {
        if (!Art.HasRooms) return;
        foreach (var n in Counts)
        {
            var (block, fit) = (Block(n), For(n).InView!);
            AssertThat(block.Rooms.Count).IsEqual(n);
            var rooms = block.Rooms.Select(r => r.Room).ToList();
            foreach (var r in rooms) AssertThat(r[0] < r[3] && r[1] < r[4] && r[2] < r[5] && Enumerable.Range(0, 3).All(k => r[k] >= fit[k] - .01 && r[k + 3] <= fit[k + 3] + .01)).IsTrue();
            for (var a = 0; a < n; a++) for (var b = 0; b < a; b++)
                AssertThat(Math.Min(rooms[a][3], rooms[b][3]) - Math.Max(rooms[a][0], rooms[b][0]) < .01 || Math.Min(rooms[a][4], rooms[b][4]) - Math.Max(rooms[a][1], rooms[b][1]) < .01).IsTrue();
        }
    }

    // The storeys that come apart are the ones of the building on the map: as many, and in its colour.
    [TestCase]
    public void TheBlockThatOpensIsTheOneOnTheMap()
    {
        if (!Art.HasRooms) return;
        foreach (var on in Art.Models.Where(m => m.Flats != null))
        {
            var (units, floors) = (on.Flats![0], on.Flats[1]);
            var outside = Flats.Outside(on);
            AssertThat(outside.Count(f => f.Part == Part.Front && f.Left >= 0)).IsEqual(units * floors);
            AssertThat(outside.Count(f => f.Part == Part.Stays && f.Left >= 0)).IsEqual(units * floors);
            AssertThat(outside.Count(f => Name(f).EndsWith("-roof"))).IsEqual(units);
            AssertThat(outside.Max(f => f.Y)).IsEqual(3.1f + 3 * (floors - 1));
            // As wide as it is on the map, and no part reaches outside it.
            AssertThat(units * 10.0).IsBetween(on.Size[0] - 1.5, on.Size[0]);
            AssertThat(outside.All(f => Math.Abs(f.X) + 5 <= units * 5 + .01)).IsTrue();
        }
    }

    // A furnished flat with lit windows is in use, a bare dark one isn't, and where nobody can say everyone is at home.
    [TestCase]
    public void LightsAndFurnitureSayWhichAreInUse()
    {
        if (!Art.HasRooms) return;
        foreach (var n in new[] { 5, 16, 79, 99 })
        {
            var block = Block(n, "Win32_NetworkAdapter", i => i % 3 == 0);
            for (var i = 0; i < n; i++)
            {
                AssertThat(block.Lit[block.Homes[i]]).IsEqual(i % 3 == 0);
                AssertThat(In(block, i)).StartsWith(i % 3 == 0 ? "home-" : "empty-");
            }
            AssertThat(block.Lit.Count(l => l)).IsEqual((n + 2) / 3);
            AssertThat(Block(n).Lit.Count(l => l)).IsEqual(n);
        }
        AssertThat(In(Block(5, "Win32_DiskPartition", i => i != 2), 2)).StartsWith("work-");
    }

    // What stands in someone's flat.
    static string In(Flats block, int who)
    {
        var r = block.Rooms[who].Room;
        return block.Parts.Where(f => Name(f).Split('-')[0] is "home" or "empty" or "work" or "spare" && f.X > r[0] && f.X < r[3] && f.Y >= r[1] - .1 && f.Y < r[4]).Select(Name).Single();
    }

    // What's left over is on the lowest floors, dark, and is nobody's.
    [TestCase]
    public void SpareFlatsAreAtTheBottomAndDark()
    {
        if (!Art.HasRooms) return;
        foreach (var n in new[] { 1, 5, 17, 50, 79, 81, 99 })
        {
            var on = For(Math.Max(n, 5));
            var block = new Flats(on, "Win32_Thing", new bool?[n]);
            var spare = Enumerable.Range(0, Flats.Holds(on)).Except(block.Homes).ToList();
            AssertThat(block.Spare).IsEqual(Flats.Holds(on) - n);
            AssertThat(spare.Count).IsEqual(block.Spare);
            AssertThat(spare.Any(s => block.Lit[s])).IsFalse();
            if (spare.Count > 0) AssertThat(spare.Max(s => s / (2 * on.Flats![0]))).IsEqual((spare.Count - 1) / (2 * on.Flats[0]));
            AssertThat(block.Parts.Count(f => Name(f).StartsWith("spare-"))).IsEqual(spare.Count);
            // From the ground up, in the order of the instances.
            AssertThat(block.Homes.SequenceEqual(block.Homes.Order())).IsTrue();
        }
    }

    [TestCase]
    public void NoFlatIsFurnishedLikeTheOnesNextToIt()
    {
        if (!Art.HasRooms) return;
        foreach (var n in Counts)
        {
            var (block, row) = (Block(n), 2 * For(n).Flats![0]);
            var at = Enumerable.Range(0, n).ToDictionary(i => block.Homes[i], i => In(block, i)[..^2]);
            foreach (var (slot, room) in at)
            {
                if (slot % row > 0 && at.TryGetValue(slot - 1, out var left)) AssertThat(left).IsNotEqual(room);
                if (at.TryGetValue(slot - row, out var below)) AssertThat(below).IsNotEqual(room);
            }
        }
    }

    // A block that's too big for 79 signs has one for each floor instead, with the numbers of who lives there.
    [TestCase]
    public void ABigBlockHasASignForEachFloor()
    {
        if (!Art.HasRooms) return;
        AssertThat(string.Join("|", Block(79).Floors.Select(f => f.Text))).IsEqual("1 to 7|8 to 15|16 to 23|24 to 31|32 to 39|40 to 47|48 to 55|56 to 63|64 to 71|72 to 79");
        AssertThat(Block(16).Floors.Count).IsEqual(0);
        AssertThat(Block(5).Floors.Count).IsEqual(0);
    }

    [TestCase]
    public void MoreThanFitIsRefused()
    {
        if (!Art.HasRooms) return;
        AssertThrown(() => new Flats(For(5), "Win32_Thing", new bool?[7])).IsInstanceOf<ArgumentException>();
        AssertThat(string.Join(" ", new[] { 0, 1, 3, 4, 5, 19, 99, 100, 5000 }.Select(n => Art.Holds(Art.Size(n)) >= n && n > 0))).IsEqual("False True True True True True True False False");
    }

    // ---------- what the panel says ----------

    static string Said(Story s) => string.Join(" | ", s.Tiles.Select(t => $"{t.Value} {t.Label}"));
    static string Told(Story s) => string.Join(" | ", s.Residents.Select(r => $"{r.Title}: {r.Short}; {r.Long}; {r.Used?.ToString() ?? "-"}"));
    static Story Tell(string name, IEnumerable<Resident> residents, IReadOnlyList<Resident>? linked, int spare = 0) => new(name, Story.Sorted(name, [.. residents]), linked, spare);
    static Resident Link(string a, string from, string b, string to) => With((a, from), (b, to));

    static Resident Adapter(uint id, string name, string? connection = null, ushort? status = null, ulong? speed = null) =>
        With(("DeviceID", $"{id}"), ("Index", id), ("Name", name), ("NetConnectionID", connection), ("NetConnectionStatus", status), ("Speed", speed));

    [TestCase]
    public void AdaptersSayWhetherTheyAreConnected()
    {
        var s = Tell("Win32_NetworkAdapter", [Adapter(0, "WAN Miniport (IP)"), Adapter(1, "Intel", "Ethernet", 2, 1000000000), Adapter(2, "Wi-Fi card", "Wi-Fi", 7, 9223372036854775807), Adapter(3, "Realtek", "Ethernet 2", 2), Adapter(4, "Old", "LAN", 2, 2500000000)], null);
        AssertThat(Said(s)).IsEqual("5 instances | 3 connected | 2 not connected");
        AssertThat(Told(s)).IsEqual("Ethernet: 1 Gb/s; Intel; True | Ethernet 2: ; Realtek; True | LAN: 2.5 Gb/s; Old; True | WAN Miniport (IP): Not connected; ; False | Wi-Fi: Not connected; Wi-Fi card; False");
        AssertThat(s.Key).IsEqual("furnished flats with lit windows are connected. Empty, dark ones aren't.");
        AssertThat(Story.Needs("Win32_NetworkAdapter") == null).IsTrue();
    }

    static Resident Partition(uint disk, uint index, string type, ulong size) => With(("DeviceID", $"Disk #{disk}, Partition #{index}"), ("Name", $"Disk #{disk}, Partition #{index}"), ("Type", type), ("DiskIndex", disk), ("Index", index), ("Size", size));

    [TestCase]
    public void PartitionsGoByTheirDriveLetter()
    {
        Resident[] all = [Partition(2, 1, "GPT: Basic Data", 999033609728), Partition(2, 0, "GPT: System", 104857600), Partition(2, 2, "GPT: Unknown", 1047527424), Partition(0, 0, "GPT: Basic Data", 2000381018112), Partition(1, 0, "Installable File System", 1000203091968)];
        AssertThat(Story.Needs("win32_diskpartition")).IsEqual("Win32_LogicalDiskToPartition");
        var letters = new[] { ("Disk #2, Partition #1", "C:"), ("Disk #0, Partition #0", "F:") }.Select(l => Link("Antecedent", $"Win32_DiskPartition (DeviceID = \"{l.Item1}\")", "Dependent", $"Win32_LogicalDisk (DeviceID = \"{l.Item2}\")")).ToList();
        var s = Tell("Win32_DiskPartition", all, letters, 1);
        AssertThat(Said(s)).IsEqual("5 instances | 3 physical disks | 2 with a drive letter");
        AssertThat(Told(s)).IsEqual("F:: 1.81 TB; Disk 0, Basic Data; True | Installable File System: 931 GB; Disk 1; False | System: 100 MB; Disk 2; False | C:: 930 GB; Disk 2, Basic Data; True | Unknown type: 999 MB; Disk 2; False");
        AssertThat(s.Key).IsEqual("furnished flats with lit windows have a drive letter. Workrooms have none. The laundry is a spare flat, not an instance.");
        // Not known isn't the same as none.
        AssertThat(Tell("Win32_DiskPartition", all, null).Residents.All(r => r.Used == null)).IsTrue();
    }

    [TestCase]
    public void GroupsSayHowManyAreInThem()
    {
        Resident Group(string name, uint order) => With(("Name", name), ("GroupOrder", order));
        Resident Member(string group, string service) => Link("GroupComponent", $"Win32_LoadOrderGroup (Name = \"{group}\")", "PartComponent", $"Win32_Service (Name = \"{service}\")");
        AssertThat(Story.Needs("Win32_LoadOrderGroup")).IsEqual("Win32_LoadOrderGroupServiceMembers");
        // Windows spells a group's name with other capitals in some of its members.
        var s = Tell("Win32_LoadOrderGroup", [Group("Extended Base", 3), Group("Base", 2), Group("EMS", 1)], [Member("Extended base", "a"), Member("Extended Base", "b"), Member("Base", "c")], 3);
        AssertThat(Said(s)).IsEqual("3 instances | 2 with members | 1 with none");
        AssertThat(Told(s)).IsEqual("EMS: No members; ; False | Base: 1 member; ; True | Extended Base: 2 members; ; True");
        AssertThat(s.Key).IsEqual("the groups in loading order, from the ground up. Furnished flats with lit windows have a driver or service in the group. Empty, dark ones have none. The laundries are 3 spare flats, not instances.");
    }

    // The furniture of any other class says nothing, and the panel says that.
    [TestCase]
    public void AnyOtherClassHasFurnishedFlats()
    {
        var some = Enumerable.Range(1, 6).Select(i => With(("Name", $"Thing {i}")));
        AssertThat(Tell("Win32_Thing", some, null).Key).IsEqual("a flat for each instance. The furniture means nothing.");
        AssertThat(Tell("Win32_Thing", some, null).Residents.All(r => r.Used == null)).IsTrue();
        AssertThat(Tell("Win32_LogicalDisk", some, null).Key).IsEqual("a flat for each disk. The furniture means nothing.");
        AssertThat(string.Join(" ", Tell("Win32_Thing", some.Reverse(), null).Residents.Select(r => r.Title[^1..]))).IsEqual("6 5 4 3 2 1");   // as WMI gives them
    }

    // ---------- the real thing ----------

    // Compared with another way to the same answer.
    [TestCase]
    public void ThisDevicesOwnAreRead()
    {
        IReadOnlyList<Resident> Read(string name) => Wmi.Reader.Residents(@"root\cimv2", name, 5000, CancellationToken.None);
        var parts = Tell("Win32_DiskPartition", Read("Win32_DiskPartition"), Read(Story.Needs("Win32_DiskPartition")!));
        Console.WriteLine($"{Said(parts)}: {Told(parts)}");
        AssertThat(parts.Residents.Any(r => r.Title.Contains("C:") && r.Used == true)).IsTrue();
        var (groups, members) = (Read("Win32_LoadOrderGroup"), Read(Story.Needs("Win32_LoadOrderGroup")!));
        var told = Tell("Win32_LoadOrderGroup", groups, members);
        Console.WriteLine($"{Said(told)}, {members.Count} members");
        // Every member is counted in one group, whatever its spelling.
        AssertThat(told.Residents.Where(r => r.Used == true).Sum(r => int.Parse(r.Short.Split(' ')[0]))).IsEqual(members.Count);
        var nets = Tell("Win32_NetworkAdapter", Read("Win32_NetworkAdapter"), null);
        Console.WriteLine($"{Said(nets)}: {Told(nets)}");
        AssertThat(nets.Residents.Any(r => r.Used == true)).IsTrue();
    }
}
