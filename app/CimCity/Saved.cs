using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

// How a city stands on the map apart from its layout: each building's size, which are closed off, and the name on the computer's tower.
sealed record Stood(IReadOnlyDictionary<Building, int> Sizes, IReadOnlyDictionary<Building, Mark> Marks, string Computer);

// Why a saved city can't be opened, in words for the user.
sealed class BadCityException(string message) : Exception(message);

// A city as it was at one moment (#91, statement 16): the layout itself and not its seed, so that a later version that lays cities out in another way still
// shows the same one. Device is Dice.Device's hash, never the machine ID. What's read from WMI is in it, so it's only ever written to %LOCALAPPDATA%, which
// doesn't roam (statement 54). No Godot here.
//
// The file is the SHA-256 of the rest, because gzip doesn't notice every change, and then gzip with two lines of JSON: the head, which is all that the list of cities needs, and the city. What a feature adds to the map goes in the
// second line as an optional property of City, Spot, Area or Home below: null when an older file doesn't have it, and ignored by an older app that doesn't
// know it. Only a change that an older app would show wrongly needs a new Format.
sealed record Saved(string Name, DateTimeOffset When, string App, string Device, CityMap Map, IReadOnlyDictionary<Building, Tally> Tallies, Stood Stood)
{
    public const int Format = 1, LongestName = 80;
    const string Ending = ".cimcity", Damaged = "The file is damaged.";
    // Far above any real city. 8,500 classes take under 2 MB unpacked.
    const int Packed = 16 << 20, Unpacked = 32 << 20, HeadSize = 16 << 10, Classes = 100_000, Roads = 1_000_000, Edge = 20_000, Longest = 10_000, Sum = SHA256.HashSizeInBytes;

    internal sealed record Head(int Format, string App, string Name, DateTimeOffset When, string Device, int Classes);
    // Places on the map are x and y after each other, and a plot's way to its street is one of Cell.Ways.
    internal sealed record City(string Computer, int[] Roads, Spot[] Places, int[] Ranks, Own[] Services);
    internal sealed record Spot(string Path, Kind Kind, int X, int Y, int[] Gates, Area[] Districts, Unreadable? Problem = null, Unreadable? InsideProblem = null);
    internal sealed record Area(string Name, Home[] Buildings, int[] Parks, int[]? Board = null);
    // Size is the number of instances that the size is from: the sizes themselves depend on the models. Without a Count or a Problem, and not Never, it wasn't counted yet.
    internal sealed record Home(string Class, int X, int Y, int Way, int Size, bool Tower = false, Mark? Mark = null, int? Count = null, bool More = false, bool Never = false, Unreadable? Problem = null);
    internal sealed record Own(string Duty, int Place, int X, int Y, int Way);

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
    };

    // ---------- to a file ----------

    // Everything as it is now. The city can go on changing while this is being written.
    internal (Head, City) Copy()
    {
        static int[] Flat(IEnumerable<Cell> cells) => [.. cells.SelectMany(c => new[] { c.X, c.Y })];
        static int Way(Cell plot, Cell front) => Array.IndexOf(Cell.Ways, front - plot);
        Home Of(Building b)
        {
            Tally? t = Tallies.TryGetValue(b, out var tally) ? tally : null;
            return new(b.Class, b.At.X, b.At.Y, Way(b.At, b.Front), Art.From(Stood.Sizes.GetValueOrDefault(b)), b.Tower, Stood.Marks.TryGetValue(b, out var m) ? m : null, t?.Count, t?.More == true, t is { Count: null, Problem: null }, t?.Problem);
        }
        var places = Map.Settlements.Select(s => new Spot(s.Town.Path, s.Kind, s.Centre.X, s.Centre.Y, Flat(s.Gates), [.. s.Districts.Select(d => new Area(d.Name, [.. d.Buildings.Select(Of)], Flat(d.Parks),
            Map.Sights.Boards.TryGetValue(d, out var board) ? [board.X, board.Y] : null))], s.Town.Problem, s.Town.InsideProblem)).ToArray();
        var order = Map.Settlements.ToList();
        return (new(Format, App, Called(Name), When, Device, places.Sum(p => p.Districts.Sum(d => d.Buildings.Length))),
            new(Stood.Computer, Flat(Map.Roads.Order()), places, [.. Map.Sights.Ranks.SelectMany(r => new[] { r.Plot.X, r.Plot.Y, Way(r.Plot, r.Front) })],
                [.. Map.Sights.Services.Select(s => new Own(s.Duty.ToString(), order.FindIndex(p => ReferenceEquals(p, s.Place)), s.Plot.X, s.Plot.Y, Way(s.Plot, s.Front)))]));
    }

    // One line, and no longer than fits.
    static string Called(string name)
    {
        name = string.Join(' ', new string([.. name.Select(c => char.IsControl(c) ? ' ' : c)]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name.Length > LongestName) name = name[..(char.IsHighSurrogate(name[LongestName - 1]) ? LongestName - 1 : LongestName)];
        return name == "" ? "A city" : name;
    }

    // Returns the new file. Throws IOException or UnauthorizedAccessException when it can't. Written beside its place and moved there, so a crash never leaves half a file.
    internal static string Write(string folder, (Head head, City city) copy)
    {
        Directory.CreateDirectory(folder);
        string Name(int n) => Path.Combine(folder, $"{copy.head.When.UtcDateTime:yyyyMMdd-HHmmss}{(n == 0 ? "" : $"-{n}")}{Ending}");
        var file = Enumerable.Range(0, int.MaxValue).Select(Name).First(f => !File.Exists(f));
        var part = file + ".new";
        try
        {
            using var all = new MemoryStream();
            using (var zip = new GZipStream(all, CompressionLevel.Optimal, true))
            {
                JsonSerializer.Serialize(zip, copy.head, Json);
                zip.WriteByte((byte)'\n');
                JsonSerializer.Serialize(zip, copy.city, Json);
            }
            var packed = all.ToArray();
            File.WriteAllBytes(part, [.. SHA256.HashData(packed), .. packed]);
            File.Move(part, file);
        }
        catch { try { File.Delete(part); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } throw; }
        return file;
    }

    // ---------- from a file ----------

    // One of the saved cities: its head, or why it can't be opened.
    internal sealed record Entry(string File, Head? Head, string? Problem);

    // The newest first, and those that can't be opened last.
    public static IReadOnlyList<Entry> All(string folder)
    {
        if (!Directory.Exists(folder)) return [];
        return [.. Directory.EnumerateFiles(folder, "*" + Ending).Select(f =>
        {
            try { return new Entry(f, HeadOf(Unpack(f, HeadSize)), null); }
            catch (BadCityException e) { return new Entry(f, null, e.Message); }
        }).OrderByDescending(e => e.Head?.When ?? DateTimeOffset.MinValue).ThenBy(e => e.File, StringComparer.OrdinalIgnoreCase)];
    }

    // All of a city, or a BadCityException that says why not: never a part of one. Whatever is in the file, nothing else is thrown.
    public static Saved Read(string file)
    {
        var bytes = Unpack(file, Unpacked + 1);
        if (bytes.Length > Unpacked) throw new BadCityException(Damaged);
        var head = HeadOf(bytes);
        try { return Build(head, JsonSerializer.Deserialize<City>(bytes.AsSpan(bytes.AsSpan().IndexOf((byte)'\n') + 1), Json)!); }
        catch (Exception e) when (e is not (BadCityException or OutOfMemoryException)) { throw new BadCityException(Damaged); }
    }

    public static void Delete(string file) => File.Delete(file);

    // At most this much of it, once the whole file is as it was written.
    static byte[] Unpack(string file, int most)
    {
        try
        {
            using var from = File.OpenRead(file);
            if (from.Length > Packed) throw new BadCityException(Damaged);
            var bytes = new byte[from.Length];
            from.ReadExactly(bytes);
            if (bytes.Length <= Sum || !SHA256.HashData(bytes.AsSpan(Sum)).AsSpan().SequenceEqual(bytes.AsSpan(0, Sum))) throw new BadCityException(Damaged);
            using var zip = new GZipStream(new MemoryStream(bytes, Sum, bytes.Length - Sum), CompressionMode.Decompress);
            using var all = new MemoryStream();
            var part = new byte[Math.Min(most, 64 << 10)];
            while (all.Length < most && zip.Read(part, 0, (int)Math.Min(part.Length, most - all.Length)) is var n and > 0) all.Write(part, 0, n);
            return all.ToArray();
        }
        catch (InvalidDataException) { throw new BadCityException(Damaged); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new BadCityException($"The file can't be read: {e.Message}"); }
    }

    static Head HeadOf(byte[] bytes)
    {
        try
        {
            var line = bytes.AsMemory(0, Math.Max(bytes.AsSpan(0, Math.Min(bytes.Length, HeadSize)).IndexOf((byte)'\n'), 0));
            // A newer head may have nothing else that we know.
            using var json = JsonDocument.Parse(line);
            if (json.RootElement.GetProperty("format").GetInt32() is var format && format > Format) throw new BadCityException("A newer version of CIM City saved it. Update CIM City to open it.");
            var head = json.RootElement.Deserialize<Head>(Json)!;
            if (format < 1 || head.Classes is < 0 or > Classes) throw new BadCityException(Damaged);
            return head with { Name = Called(head.Name) };
        }
        catch (Exception e) when (e is not (BadCityException or OutOfMemoryException)) { throw new BadCityException(Damaged); }
    }

    // Everything that the map, the taxi and the drawing count on is checked here.
    static Saved Build(Head head, City from)
    {
        static void Check(bool so) { if (!so) throw new BadCityException(Damaged); }
        static string Text(string s) { Check(s.Length <= Longest); return s; }
        static Unreadable? Why(Unreadable? u) => u == null ? null : new(u.Mark, Text(u.Sign), Text(u.Reason));
        static Cell At(int x, int y) { Check(Math.Max(Math.Abs((long)x), Math.Abs((long)y)) <= Edge); return new(x, y); }
        static List<Cell> Cells(int[] flat) { Check(flat.Length % 2 == 0); return [.. Enumerable.Range(0, flat.Length / 2).Select(n => At(flat[n * 2], flat[n * 2 + 1]))]; }

        Check(from.Roads.Length is > 0 and <= Roads * 2 && from.Places.Length > 0);
        var roads = Cells(from.Roads).ToHashSet();
        Cell Road(Cell c) { Check(roads.Contains(c)); return c; }
        Cell Front(Cell plot, int way) { Check(way is >= 0 and < 4); return Road(plot + Cell.Ways[way]); }
        var plots = new HashSet<Cell>();
        Cell Plot(Cell c) { Check(!roads.Contains(c) && plots.Add(c)); return c; }

        var (sizes, marks, tallies, boards, places) = (new Dictionary<Building, int>(), new Dictionary<Building, Mark>(), new Dictionary<Building, Tally>(), new Dictionary<District, Cell>(), new List<Settlement>());
        foreach (var s in from.Places)
        {
            var districts = new List<District>();
            foreach (var d in s.Districts)
            {
                var buildings = new List<Building>();
                foreach (var h in d.Buildings)
                {
                    var at = Plot(At(h.X, h.Y));
                    var b = new Building(Text(h.Class), at, Front(at, h.Way), h.Tower);
                    Check(h.Class != "" && h.Size >= 0 && h.Count is null or >= 0);
                    buildings.Add(b);
                    sizes[b] = Art.Size(h.Size);
                    if (h.Mark is { } mark) marks[b] = mark;
                    if (h.Never || h.Count != null || h.Problem != null) tallies[b] = new Tally(h.Count, Why(h.Problem)) { More = h.More };
                }
                var district = new District(Text(d.Name), buildings, [.. Cells(d.Parks).Select(Plot)]);
                districts.Add(district);
                if (d.Board is { } board) boards[district] = Road(Cells(board).Single());
            }
            places.Add(new Settlement(new Town(Text(s.Path), [.. districts.SelectMany(d => d.Buildings).Select(b => b.Class)], Why(s.Problem), Why(s.InsideProblem)), s.Kind, At(s.X, s.Y), districts, [.. Cells(s.Gates).Select(Road)]));
        }
        Check(sizes.Count == head.Classes && from.Ranks.Length % 3 == 0);
        var ranks = Enumerable.Range(0, from.Ranks.Length / 3).Select(n => At(from.Ranks[n * 3], from.Ranks[n * 3 + 1]) is var at ? new Rank(at, Front(at, from.Ranks[n * 3 + 2])) : null!).ToList();
        // One that only a newer version knows is a park here.
        var services = from.Services.Where(o => Enum.TryParse<Duty>(o.Duty, out _)).Select(o => At(o.X, o.Y) is var at ? new Service(Enum.Parse<Duty>(o.Duty), places[o.Place], at, Front(at, o.Way)) : null!).ToList();
        return new(head.Name, head.When, head.App, head.Device, new CityMap { Settlements = places, Roads = roads, Sights = new Sights(places, ranks, boards, services) }, tallies, new(sizes, marks, Text(from.Computer)));
    }
}
