using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// One resident in the panel and on its sign. Share is how full or how busy it is, or null when there's no such thing.
// Used is whether it's in use, or null where that can't be said.
sealed record Told(string Title, string Short = "", string Long = "", double? Share = null, string Sign = "", bool? Used = null);

// What the panel says about a class and its instances (#85). A few classes are known here, and any other says what it can. No Godot here.
sealed class Story
{
    public string About { get; } = "";
    public IReadOnlyList<(string Value, string Label)> Tiles { get; }
    public string Key { get; }   // what the inside of the building shows
    public IReadOnlyList<Told> Residents { get; }

    // linked is what's in the class that Needs names, or null when it couldn't be read. spare is null in a house, and in a block of flats the
    // number of flats that are nobody's. tower is for the computer where it has one, which nobody goes in to.
    public Story(string name, IReadOnlyList<Resident> residents, IReadOnlyList<Resident>? linked = null, int? spare = null, bool tower = false)
    {
        var tiles = new List<(string, string)> { ($"{residents.Count:N0}", residents.Count == 1 ? "instance" : "instances") };
        var titles = residents.Select((r, n) => Title(r, n)).ToList();
        if (spare != null && Block(name, residents, linked) is { } block)
        {
            (About, Key, Residents) = (block.about, block.key, block.told);
            tiles.AddRange(block.tiles);
        }
        else if (tower)
        {
            About = "This computer itself. Most of the other classes describe a part of it.";
            Key = "nothing. What's in the computer is the city around it.";
            if (residents[0]["TotalPhysicalMemory"] is ulong memory) tiles.Add((Bytes(memory), "memory"));
            if (residents[0]["NumberOfLogicalProcessors"] is uint n) tiles.Add(($"{n:N0}", n == 1 ? "logical processor" : "logical processors"));
            Residents = [.. residents.Select((r, i) => new Told(titles[i], "", $"{Resident.Text(r["Manufacturer"])} {Resident.Text(r["Model"])}".Trim()))];
        }
        else if (Disk.Has(name))
        {
            About = Disk.About(name);
            Key = spare != null ? "a flat for each disk. The furniture means nothing." : (residents.Count == 1 ? "one disk, with the whole house to itself, and" : "a room for each disk, with") + " a cardboard box for each tenth of it that's in use.";
            var disks = residents.Select(r => Disk.Of(name, r)!).ToList();
            if (disks.Any(d => d.Full != null)) tiles.AddRange([(Bytes(disks.Sum(d => (decimal)d.Size)), "in total"), (Bytes(disks.Sum(d => (decimal)d.Free)), "free")]);
            Residents = [.. disks.Select((d, n) => d.Tell(d.Label == "" ? titles[n] : $"{titles[n]}  {d.Label}"))];
        }
        else if (name.Equals("Win32_Processor", StringComparison.OrdinalIgnoreCase))
        {
            About = "The processor in this device.";
            Key = spare != null ? "a flat for each processor. The furniture means nothing." : residents.Count == 1 ? "one resident, with the whole house to itself." : "a room for each processor.";
            var cores = residents.Sum(r => r["NumberOfCores"] as uint? ?? 0);
            if (cores > 0) tiles.Add(($"{cores:N0}", cores == 1 ? "core" : "cores"));
            if (residents.Max(r => r["MaxClockSpeed"] as uint? ?? 0) is > 0 and var fastest) tiles.Add(($"{fastest / 1000.0:F1} GHz", "top speed"));
            Residents = [.. residents.Select((r, n) => r["LoadPercentage"] is ushort busy ? new Told(titles[n], $"{busy}% busy", "", Math.Min(busy, (ushort)100) / 100.0, $"{busy}% busy") : new Told(titles[n]))];
        }
        else
        {
            Key = (spare != null ? "a flat for each instance." : residents.Count == 1 ? "one resident, with the whole house to itself." : "a room for each instance.") + " The furniture means nothing.";
            Residents = [.. titles.Select(t => new Told(t))];
        }
        if (spare > 0) Key += spare == 1 ? " The laundry is a spare flat, not an instance." : $" The laundries are {spare} spare flats, not instances.";
        Tiles = tiles;
    }

    // ---------- the classes whose flats show which are in use ----------

    static bool Is(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    // The association that says which of a class's instances are in use.
    public static string? Needs(string name) => name.ToLowerInvariant() switch
    {
        "win32_diskpartition" => "Win32_LogicalDiskToPartition",
        "win32_loadordergroup" => "Win32_LoadOrderGroupServiceMembers",
        _ => null
    };

    // The order in which they fill a block of flats, from the ground up.
    public static IReadOnlyList<Resident> Sorted(string name, IReadOnlyList<Resident> residents) => name.ToLowerInvariant() switch
    {
        "win32_networkadapter" => [.. residents.OrderBy(r => !Connected(r))],
        "win32_diskpartition" => [.. residents.OrderBy(r => r["DiskIndex"] as uint? ?? 0).ThenBy(r => r["Index"] as uint? ?? 0)],
        "win32_loadordergroup" => [.. residents.OrderBy(r => r["GroupOrder"] as uint? ?? 0)],
        _ => residents
    };

    static bool Connected(Resident adapter) => adapter["NetConnectionStatus"] is (ushort)2;

    // What a reference names, such as C: in Win32_LogicalDisk (DeviceID = "C:").
    static string Named(Resident link, string end) => Resident.Text(link[end]) is var t && t.IndexOf('"') is >= 0 and var from ? t[(from + 1)..Math.Max(from + 1, t.LastIndexOf('"'))] : "";

    static (string about, string key, List<(string, string)> tiles, List<Told> told)? Block(string name, IReadOnlyList<Resident> residents, IReadOnlyList<Resident>? linked)
    {
        if (Is(name, "Win32_NetworkAdapter"))
        {
            var told = residents.Select((r, n) =>
            {
                var (on, card, connection) = (Connected(r), Title(r, n), Resident.Text(r["NetConnectionID"]).Trim());
                var speed = on && r["Speed"] is ulong s and > 0 and < 1_000_000_000_000_000 ? s >= 1e9 ? $"{s / 1e9:0.##} Gb/s" : $"{s / 1e6:0.##} Mb/s" : "";
                return new Told(connection == "" ? card : connection, on ? speed : "Not connected", connection == "" ? "" : card, Used: on);
            }).ToList();
            var connected = told.Count(t => t.Used == true);
            return ("Network cards, and the drivers Windows adds that act like one.", "furnished flats with lit windows are connected. Empty, dark ones aren't.",
                [($"{connected:N0}", "connected"), ($"{told.Count - connected:N0}", "not connected")], told);
        }
        if (Is(name, "Win32_DiskPartition"))
        {
            var letters = linked?.ToLookup(l => Named(l, "Antecedent"), l => Named(l, "Dependent"), StringComparer.OrdinalIgnoreCase);
            var told = residents.Select(r =>
            {
                var letter = letters == null ? "" : string.Join(", ", letters[Resident.Text(r["DeviceID"])].Order());
                var (type, disk, size) = (Resident.Text(r["Type"]).Split(": ")[^1], $"Disk {Resident.Text(r["DiskIndex"])}", Bytes(r["Size"] as ulong? ?? 0));
                if (type is "Unknown" or "") type = "Unknown type";
                return new Told(letter != "" ? letter : type, size, letter != "" ? $"{disk}, {type}" : disk, Sign: $"{disk}, {size}", Used: letters == null ? null : letter != "");
            }).ToList();
            var disks = residents.Select(r => Resident.Text(r["DiskIndex"])).Distinct().Count();
            var tiles = new List<(string, string)> { ($"{disks:N0}", disks == 1 ? "physical disk" : "physical disks") };
            if (letters != null) tiles.Add(($"{told.Count(t => t.Used == true):N0}", "with a drive letter"));
            return ("The sections that each physical disk is split into.", letters == null ? "a flat for each partition. The furniture means nothing." : "furnished flats with lit windows have a drive letter. Workrooms have none.", tiles, told);
        }
        if (Is(name, "Win32_LoadOrderGroup"))
        {
            const string about = "The groups that Windows starts its drivers and services in, one after another.", order = "the groups in loading order, from the ground up.";
            if (linked == null) return (about, order + " The furniture means nothing.", [], [.. residents.Select((r, n) => new Told(Title(r, n)))]);
            // Windows spells some names with other capitals here than in the group itself.
            var members = linked.ToLookup(l => Named(l, "GroupComponent"), StringComparer.OrdinalIgnoreCase);
            var counts = residents.Select(r => members[Resident.Text(r["Name"])].Count()).ToList();
            var told = residents.Select((r, n) => (r, n)).Select(x => (x.r, x.n, says: counts[x.n] switch { 0 => "No members", 1 => "1 member", var c => $"{c:N0} members" }))
                .Select(x => new Told(Title(x.r, x.n), x.says, "", counts[x.n] / (double)Math.Max(1, counts.Max()), x.says, counts[x.n] > 0)).ToList();
            var some = counts.Count(c => c > 0);
            return (about, order + " Furnished flats with lit windows have a driver or service in the group. Empty, dark ones have none.", [($"{some:N0}", "with members"), ($"{counts.Count - some:N0}", "with none")], told);
        }
        return null;
    }

    static readonly string[] Names = ["DisplayName", "FriendlyName", "Name", "Caption", "DeviceID", "InstanceID"];

    public static string Title(Resident r, int number)
    {
        // The operating system's name goes on with its folder and its partition.
        string? Best(IEnumerable<string> properties) => properties.Select(p => Resident.Text(r[p]).Split('|')[0].Trim()).FirstOrDefault(t => t != "");
        return Best(Names) ?? Best(r.Keys) ?? $"Number {number + 1}";
    }

    // As Windows' Explorer shows a size: 1 KB is 1,024 bytes, and there are three figures, cut off and not rounded.
    public static string Bytes(decimal n)
    {
        if (n < 1024) return $"{n:0} bytes";
        var unit = -1;
        while (n >= 1024 && unit < 4) (n, unit) = (n / 1024, unit + 1);
        var places = n < 10 ? 2 : n < 100 ? 1 : 0;
        var cut = new[] { 1, 10, 100 }[places];
        return (Math.Floor(n * cut) / cut).ToString("F" + places, CultureInfo.CurrentCulture) + " " + new[] { "KB", "MB", "GB", "TB", "PB" }[unit];
    }
}

// A disk, from either class that has them. Full is a share, or null when nothing can be said, such as with no disk in the drive.
sealed record Disk(double? Full, ulong Size, ulong Free, string Label, bool Far)
{
    static (string size, string label, string about)? Fields(string name) => name.ToLowerInvariant() switch
    {
        "win32_logicaldisk" => ("Size", "VolumeName", "The drives you see in File Explorer, on this device and over the network."),
        "win32_volume" => ("Capacity", "Label", "The parts of this device's disks that hold files, with or without a drive letter."),
        _ => null
    };
    public static bool Has(string name) => Fields(name) != null;
    public static string About(string name) => Fields(name)!.Value.about;

    public static Disk? Of(string name, Resident r)
    {
        if (Fields(name) is not { } f) return null;
        var (size, free) = (r[f.size] as ulong? ?? 0, r["FreeSpace"] as ulong?);
        double? full = size > 0 && free is { } left ? Math.Clamp(1 - left / (double)size, 0, 1) : null;
        return new Disk(full, full == null ? 0 : size, full == null ? 0 : free!.Value, Resident.Text(r[f.label]).Trim(), r["DriveType"] is uint and 4);
    }

    public Told Tell(string title)
    {
        var far = Far ? "Network, " : "";
        if (Full is not { } full) return Far ? new Told(title, "Not connected", "Network", null, "Network, not connected") : new Told(title, "Nothing in it", "", null, "Nothing in it");
        // Never 100% while there's room left.
        var says = $"{(Free > 0 ? Math.Min(99, Math.Round(full * 100)) : 100)}% full";
        return new Told(title, says, $"{far}{Story.Bytes(Free)} free of {Story.Bytes(Size)}", full, $"{far}{says}, {Story.Bytes(Free)} free");
    }
}
