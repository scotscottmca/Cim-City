using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// One resident in the panel and on its sign. Share is how full or how busy it is, or null when there's no such thing.
sealed record Told(string Title, string Short = "", string Long = "", double? Share = null, string Sign = "");

// What the panel says about a class and its instances (#85). A few classes are known here, and any other says what it can. No Godot here.
sealed class Story
{
    public string About { get; } = "";
    public IReadOnlyList<(string Value, string Label)> Tiles { get; }
    public string Key { get; }   // what the inside of the building shows
    public IReadOnlyList<Told> Residents { get; }

    public Story(string name, IReadOnlyList<Resident> residents)
    {
        var tiles = new List<(string, string)> { ($"{residents.Count:N0}", residents.Count == 1 ? "instance" : "instances") };
        var titles = residents.Select((r, n) => Title(r, n)).ToList();
        if (Disk.Has(name))
        {
            About = Disk.About(name);
            Key = (residents.Count == 1 ? "one disk, with the whole house to itself, and" : "a room for each disk, with") + " a cardboard box for each tenth of it that's in use.";
            var disks = residents.Select(r => Disk.Of(name, r)!).ToList();
            if (disks.Any(d => d.Full != null)) tiles.AddRange([(Bytes(disks.Sum(d => (decimal)d.Size)), "in total"), (Bytes(disks.Sum(d => (decimal)d.Free)), "free")]);
            Residents = [.. disks.Select((d, n) => d.Tell(d.Label == "" ? titles[n] : $"{titles[n]}  {d.Label}"))];
        }
        else if (name.Equals("Win32_Processor", StringComparison.OrdinalIgnoreCase))
        {
            About = "The processor in this device.";
            Key = residents.Count == 1 ? "one resident, with the whole house to itself." : "a room for each processor.";
            var cores = residents.Sum(r => r["NumberOfCores"] as uint? ?? 0);
            if (cores > 0) tiles.Add(($"{cores:N0}", cores == 1 ? "core" : "cores"));
            if (residents.Max(r => r["MaxClockSpeed"] as uint? ?? 0) is > 0 and var fastest) tiles.Add(($"{fastest / 1000.0:F1} GHz", "top speed"));
            Residents = [.. residents.Select((r, n) => r["LoadPercentage"] is ushort busy ? new Told(titles[n], $"{busy}% busy", "", Math.Min(busy, (ushort)100) / 100.0, $"{busy}% busy") : new Told(titles[n]))];
        }
        else
        {
            Key = (residents.Count == 1 ? "one resident, with the whole house to itself." : "a room for each instance.") + " The furniture means nothing.";
            Residents = [.. titles.Select(t => new Told(t))];
        }
        Tiles = tiles;
    }

    static readonly string[] Names = ["DisplayName", "FriendlyName", "Name", "Caption", "DeviceID", "InstanceID"];

    static string Title(Resident r, int number)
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
