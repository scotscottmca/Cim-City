// Saving a city to a file and reading it again (#91, statement 16). No Godot here.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class SavedTest
{
    string _dir = "";

    [BeforeTest] public void Before() => _dir = Directory.CreateTempSubdirectory("cimcity-saved-").FullName;
    [AfterTest] public void After() => Directory.Delete(_dir, true);

    static readonly ulong Device = Dice.Device("0f8fad5b-d9cb-469f-a165-70867728950e");
    static readonly Unreadable Denied = new(Mark.Fence, "Fenced off: you don't have permission", "no entry"), Failed = new(Mark.Roadworks, "Couldn't read: an error", "\"quoted\"\nand ünïcode");
    static readonly DateTimeOffset When = new(2027, 1, 2, 15, 30, 0, TimeSpan.FromHours(1));

    // What the other features add to a city: lines that follow from its classes, classes that came and went, the weather and the night.
    static List<Fact> Facts(CityMap map) => [.. map.Settlements[1].Town.Classes.Select((c, n) => new Fact(c, n > 2 && n % 3 > 0 ? "CIM_Thing" + n % 2 : null, n % 4 == 0 ? "Prov" + n % 3 : null))];
    static Saved Full(CityMap map)
    {
        var (place, facts, trams, metro) = (map.Settlements[1], Facts(map), new Trams(map), new Metro(map));
        trams.Add(place, facts);
        metro.Add(place, facts, trams.Stops);
        var homes = Buildings(map).Where(b => place.Districts.Any(d => d.Buildings.Contains(b))).ToDictionary(b => b.Class);
        var s = Of(map);
        return s with { Trams = trams.Lines, Metro = metro.Lines, Facts = facts.Where(f => homes.ContainsKey(f.Class) && (f.Parent ?? f.Provider) != null).ToDictionary(f => homes[f.Class]), Weather = new(Sky.Storm, new(95, 1000, 290)), Stood = s.Stood with { Day = false } };
    }
    static CityMap Linked(int classes = 90) => CityMap.Lay([new(@"root", ["A", "B"], null, null) { Providers = [new("Shared", "{1}", "shared.dll"), new("Own")] },
        new(@"root\cimv2", [CityMap.Computer, "CIM_Thing0", "CIM_Thing1", .. Enumerable.Range(0, classes).Select(n => "Win32_Thing" + n)], null, null) { Providers = [new("Shared", "{1}", "shared.dll"), new("Prov0", "{2}", "prov0.dll", "NetworkServiceHost")] }], Device);

    [TestCase]
    public void TheLinesTheWeatherAndTheNightComeBack()
    {
        var was = Full(Linked());
        AssertThat(was.Trams.Count > 1 && was.Metro.Count == 3 && was.Map.Rails.Lines.Any(l => !l.Main)).IsTrue();
        var now = Saved.Read(Write(was));
        AssertThat(now.Map.Fingerprint()).IsEqual(was.Map.Fingerprint());
        static string Named(Provider p) => $"{p.Name} {p.Id} {p.File} {p.Host}";
        static string Trains(Rails r) => string.Join("\n", r.Stations) + string.Join("\n", r.Lines.Select(l => $"{string.Join(",", l.Places)} {string.Join(",", l.Providers.Select(Named))} {string.Join("|", l.Runs.Select(w => $"{w.Home} {w.To} {string.Concat(w.Way)}"))}"));
        AssertThat(Trains(now.Map.Rails)).IsEqual(Trains(was.Map.Rails));
        foreach (var c in was.Map.Rails.Track.Keys) AssertThat(now.Map.Rails.LinesAt(c).Count()).IsEqual(was.Map.Rails.LinesAt(c).Count());
        static string Lines(Saved s) => string.Join("\n", s.Trams.Select(t => $"{t.Place.Town.Path} {t.Ancestor} {string.Join(",", t.Family)} {string.Join(",", t.Served)} {string.Concat(t.Stops)} {string.Join("|", t.Legs.Select(l => string.Concat(l)))}"))
            + string.Join("\n", s.Metro.Select(m => $"{m.Place.Town.Path} {Named(m.Provider)} {m.Street} {m.Side} {string.Join(",", m.Serves)} {string.Join(",", m.Ways)} {m.Colour}")) + string.Join("\n", s.Facts.OrderBy(f => f.Key.Class).Select(f => f.Value));
        AssertThat(Lines(now)).IsEqual(Lines(was));
        AssertThat(string.Join("|", now.Map.Settlements.SelectMany(s => s.Town.Providers).Select(Named))).IsEqual(string.Join("|", was.Map.Settlements.SelectMany(s => s.Town.Providers).Select(Named)));
        // The same rails in the streets, and each building's own lines.
        var (a, b) = (new Trams(was.Map), new Trams(now.Map));
        a.Add(was.Map.Settlements[1], Facts(was.Map));
        foreach (var t in now.Trams) b.Put(t);
        AssertThat(string.Join("|", b.Track.OrderBy(t => t.Key))).IsEqual(string.Join("|", a.Track.OrderBy(t => t.Key)));
        foreach (var h in Buildings(was.Map)) AssertThat(string.Join(",", b.LinesOf(h).Select(l => l.Ancestor))).IsEqual(string.Join(",", a.LinesOf(h).Select(l => l.Ancestor)));
        AssertThat($"{now.Weather.Text} {now.Weather.Water} {now.Stood.Water} {now.Stood.Day}").IsEqual($"{was.Weather.Text} {was.Weather.Water} {was.Weather.Water} False");
        // None of it is in a file from before, and then none of it is there.
        var lines = Text(Write(was)).Split('\n');
        var city = JsonNode.Parse(lines[1])!.AsObject();
        foreach (var k in new[] { "stations", "rails", "night", "air" }) AssertThat(city.Remove(k)).IsTrue();
        foreach (var k in new[] { "trams", "metro", "providers" }) AssertThat(city["places"]![1]!.AsObject().Remove(k)).IsTrue();
        var old = Saved.Read(Pack(lines[0] + "\n" + city));
        AssertThat(old.Trams.Count + old.Metro.Count + old.Map.Rails.Track.Count).IsEqual(0);
        AssertThat($"{old.Weather.Sky} {old.Weather.Load} {old.Stood.Day}").IsEqual("Clear  True");
    }

    // A new class on a former park, one that has no plot, one that's boarded up, and one that the garbage truck has taken away.
    [TestCase]
    public void WhatCameAndWentComesBack()
    {
        var map = Linked();
        var place = map.Settlements[1];
        var (first, free) = (map.Grow(@"root\cimv2", "Win32_Newcomer")!, map.Sights.Free.Count);
        while (place.Districts.Any(d => d.Parks.Any(map.Sights.Free.Contains)) && map.Grow(@"root\cimv2", "Win32_More" + free) != null) free++;
        for (var n = 0; n < 200 && map.Grow(@"root\cimv2", "Contoso_More" + n) != null; n++) { }
        var unhoused = place.Town.Classes.Except(Buildings(map).Select(b => b.Class)).Order().ToList();
        AssertThat(unhoused.Count).IsGreater(0);
        var (boarded, taken) = (map.Of(@"root\cimv2", "Win32_Thing5")!, map.Of(@"root\cimv2", "Win32_Thing6")!);
        map.Removed.UnionWith([boarded, taken]);
        var was = Full(map);
        foreach (var b in map.Removed) { ((Dictionary<Building, Tally>)was.Tallies).Remove(b); ((Dictionary<Building, Mark>)was.Stood.Marks).Remove(b); }
        was = was with { Stood = was.Stood with { Boarded = new HashSet<Building> { boarded } } };
        var file = Write(was);
        var now = Saved.Read(file);
        AssertThat(now.Map.Fingerprint()).IsEqual(map.Fingerprint());
        AssertThat(Buildings(now.Map).Contains(first)).IsTrue();
        AssertThat(now.Map.Sights.Free.SetEquals(map.Sights.Free)).IsTrue();
        AssertThat(now.Map.Removed.SetEquals([boarded, taken])).IsTrue();
        AssertThat(now.Stood.Boarded.Single() == boarded).IsTrue();
        // The list has what was in it.
        AssertThat(string.Join(" ", now.Map.Settlements[1].Town.Classes.Order())).IsEqual(string.Join(" ", place.Town.Classes.Where(c => c != boarded.Class && c != taken.Class).Order()));
        AssertThat(Saved.All(_dir).Single().Head!.Classes).IsEqual(Buildings(map).Count - 2);
    }

    // Each district has at least three spare plots: for a taxi rank, for a building of the city's own, and for a new class (#89). After a class has taken one,
    // the city opens with what is where as it was, and not as the longer list of classes would be laid out.
    [TestCase]
    public void TheSparePlotsAreAsTheyWereAfterGrowth()
    {
        string[] about = ["Service", "Disk", "Network", "Printer", "Process"];
        var map = CityMap.Lay([new("root", ["A", "B"], null, null), new(@"root\cimv2", [CityMap.Computer, .. Enumerable.Range(0, 150).Select(c => $"Win32_{about[c % 5]}{c}")], null, null)], Device);
        foreach (var d in map.Settlements.SelectMany(s => s.Districts)) AssertThat(d.Parks.Count).IsGreaterEqual(3);
        var free = map.Sights.Free.Count;
        var grown = about.Select(n => map.Grow(@"root\cimv2", $"Contoso_{n}New")).OfType<Building>().ToList();
        AssertThat(grown.Count).IsEqual(5);   // every district had one for it
        var now = Saved.Read(Write(Of(map))).Map;
        static string Plots(CityMap m) => string.Join("\n", m.Settlements.SelectMany(s => s.Districts).Select(d => $"{d.Name}: {string.Join(" ", d.Buildings.Select(b => $"{b.Class} {b.At}"))}; {string.Join(" ", d.Parks.Order())}"))
            + $"\n{string.Join(" ", m.Sights.Ranks.Select(r => r.Plot))}\n{string.Join(" ", m.Sights.Services.Select(s => $"{s.Duty} {s.Plot} {s.Front}"))}\n{string.Join(" ", m.Sights.Free.Order())}";
        AssertThat(Plots(now)).IsEqual(Plots(map));
        AssertThat(now.Sights.Free.Count).IsEqual(free - 5);
        AssertThat(grown.All(b => now.Of(@"root\cimv2", b.Class) == b)).IsTrue();
    }

    static List<Building> Buildings(CityMap map) => [.. map.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings)];

    static CityMap Lay(params int[] sizes) => CityMap.Lay([.. sizes.Select((n, i) => new Town(i == 0 ? @"root" : i == 1 ? @"root\cimv2" : $@"root\ns{i}",
        [.. Enumerable.Range(0, n).Select(c => c == 0 && i == 1 ? CityMap.Computer : $"{new[] { "Win32_NetworkAdapter", "Win32_Process", "Win32_Service", "Win32_Disk", "Thing" }[c % 5]}{c}")],
        n == 0 ? Denied : null, i == 2 ? Failed : null))], Device);

    // A class that came while the app was open stands in a park where this layout would never put it, and one that went has left a park.
    static CityMap Grown(CityMap map)
    {
        var (s, d) = map.Settlements.SelectMany(s => s.Districts.Select(d => (s, d))).First(x => x.d.Parks.Any(map.Sights.Free.Contains) && x.d.Buildings.Count > 5);
        var (at, gone) = (d.Parks.First(map.Sights.Free.Contains), d.Buildings[3]);
        var now = new District(d.Name, [.. d.Buildings.Where(b => b != gone), new Building("New_Class", at, Cell.Ways.Select(w => at + w).First(map.Roads.Contains))], [.. d.Parks.Where(p => p != at), gone.At]);
        var boards = map.Sights.Boards.ToDictionary(b => b.Key == d ? now : b.Key, b => b.Value);
        var towns = map.Settlements.Select(x => x != s ? x : s with { Districts = [.. s.Districts.Select(o => o == d ? now : o)] }).ToList();
        return new() { Settlements = towns, Roads = map.Roads, Sights = new Sights(towns, map.Sights.Ranks, boards, map.Sights.Services), Rails = map.Rails };
    }

    // Every kind of tally, mark and size.
    static Saved Of(CityMap map, string name = "My city")
    {
        var (tallies, sizes, marks) = (new Dictionary<Building, Tally>(), new Dictionary<Building, int>(), new Dictionary<Building, Mark>());
        foreach (var (b, n) in Buildings(map).Select((b, n) => (b, n)))
        {
            sizes[b] = Art.Size(new[] { 0, 1, 3, 9, 40, 150, 700, 2000 }[n % 8]);
            if (n % 7 == 1) tallies[b] = default;
            else if (n % 7 == 2) { tallies[b] = new(null, n % 2 == 0 ? Denied : Failed); marks[b] = tallies[b].Problem!.Mark; }
            else if (n % 7 != 3) tallies[b] = new(n * 13, null) { More = n % 5 == 0, Since = 99 };
        }
        return new(name, When, "1.2.3", $"{Device:x16}", map, tallies, new(sizes, marks, "TEST-PC"));
    }

    string Write(Saved s) => Saved.Write(_dir, s.Copy());

    [TestCase(false)]
    [TestCase(true)]
    public void ItComesBackAsItWas(bool grown)
    {
        var map = Lay(12, 620, 90, 0, 7);
        if (grown) map = Grown(map);
        var was = Of(map);
        var now = Saved.Read(Write(was));
        AssertThat(now.Map.Fingerprint()).IsEqual(map.Fingerprint());
        if (grown) AssertThat(CityMap.Lay([.. map.Settlements.Select(s => s.Town)], Device).Fingerprint()).IsNotEqual(map.Fingerprint());   // the seed alone wouldn't do
        AssertThat($"{now.Name}|{now.When:O}|{now.App}|{now.Device}|{now.Stood.Computer}").IsEqual($"My city|{When:O}|1.2.3|{Device:x16}|TEST-PC");
        var (a, b) = (Buildings(map), Buildings(now.Map));
        AssertThat(b.SequenceEqual(a)).IsTrue();   // the tower too
        AssertThat(b.Count(x => x.Tower)).IsEqual(1);
        AssertThat(b.All(x => now.Stood.Sizes[x] == was.Stood.Sizes[x])).IsTrue();
        AssertThat(now.Stood.Marks.Count == was.Stood.Marks.Count && was.Stood.Marks.All(m => now.Stood.Marks[m.Key] == m.Value)).IsTrue();
        AssertThat(now.Tallies.Count).IsEqual(was.Tallies.Count);
        foreach (var (who, t) in was.Tallies) AssertThat(now.Tallies[who].Equals(t) && now.Tallies[who].More == t.More).IsTrue();
        static string Told(CityMap m) => string.Join("\n", m.Settlements.Select(s => $"{s.Town.Path} {s.Kind} {s.Centre} {s.Town.Problem} {s.Town.InsideProblem} {string.Concat(s.Gates)} {string.Join("|", s.Districts.Select(d => d.Name + string.Concat(d.Parks) + (m.Sights.Boards.TryGetValue(d, out var c) ? $"board {c}" : "")))}"))
            + string.Join("", m.Sights.Ranks) + string.Join("", m.Sights.Services.Select(s => $"{s.Duty} {s.Place.Town.Path} {s.Plot} {s.Front}")) + string.Concat(m.Sights.Free.Order());
        AssertThat(Told(now.Map)).IsEqual(Told(map));
        // And once more, from what was read.
        AssertThat(Saved.Read(Write(now)).Map.Fingerprint()).IsEqual(map.Fingerprint());
    }

    // As big as a real device.
    [TestCase]
    public void AWholeDeviceIsSmallAndQuick()
    {
        var was = Of(Lay(12, 1281, 1479, 873, 678, 432, 402, 319, 318, 208, 151, 104, 51, 49, 45, 45, 40, 32, 25, 23, 21, 21, 18, 17, 14, 14, 13, 12, 12, 0, 1, 2, 900, 900, 30));
        AssertThat(Buildings(was.Map).Count).IsGreater(8500);
        Saved.Read(Write(was));   // the first time .NET has to get ready
        var time = System.Diagnostics.Stopwatch.StartNew();
        var copy = was.Copy();
        var copied = time.ElapsedMilliseconds;
        var file = Saved.Write(_dir, copy);
        var written = time.ElapsedMilliseconds;
        var now = Saved.Read(file);
        var read = time.ElapsedMilliseconds - written;
        Console.WriteLine($"{Buildings(was.Map).Count} classes: {new FileInfo(file).Length / 1024} KB, {copied} ms to copy, {written - copied} ms to write, {read} ms to read");
        AssertThat(now.Map.Fingerprint()).IsEqual(was.Map.Fingerprint());
        AssertThat(new FileInfo(file).Length).IsLess(1 << 20);
        AssertThat(copied).IsLess(300L);
        AssertThat(read).IsLess(1000L);
    }

    [TestCase]
    public void TheListHasTheNewestFirst()
    {
        AssertThat(Saved.All(Path.Combine(_dir, "nowhere")).Count).IsEqual(0);
        var s = Of(Lay(5));
        var old = Write(s with { Name = "old" });
        var same = Write(s with { Name = "  the\nsame second " + new string('x', 200) });
        AssertThat(same).IsNotEqual(old);
        Write(s with { Name = " ", When = When.AddDays(1) });
        File.WriteAllText(Path.Combine(_dir, "notes.cimcity"), "not a city");
        File.WriteAllText(Path.Combine(_dir, "other.txt"), "");
        var all = Saved.All(_dir);
        AssertThat(string.Join("|", all.Select(e => e.Head?.Name ?? e.Problem))).IsEqual("A city|" + ("the same second " + new string('x', 200))[..Saved.LongestName] + "|old|The file is damaged.");
        AssertThat(all[0].Head!.Classes).IsEqual(5);
        Saved.Delete(old);
        AssertThat(Saved.All(_dir).Count).IsEqual(3);
        AssertThat(Directory.GetFiles(_dir, "*.new").Length).IsEqual(0);
    }

    // The machine ID is nowhere in the file.
    [TestCase]
    public void TheFileHasTheHashOnly()
    {
        var text = Text(Write(Of(Lay(5))));
        AssertThat(text.Contains("0f8fad5b", StringComparison.OrdinalIgnoreCase)).IsFalse();
        AssertThat(text.Contains($"{Device:x16}")).IsTrue();
    }

    static string Text(string file)
    {
        using var zip = new GZipStream(new MemoryStream(File.ReadAllBytes(file)[32..]), CompressionMode.Decompress);
        using var all = new StreamReader(zip);
        return all.ReadToEnd();
    }

    string Pack(string text, string name = "changed.cimcity")
    {
        var file = Path.Combine(_dir, name);
        using var all = new MemoryStream();
        using (var zip = new GZipStream(all, CompressionLevel.Fastest, true)) zip.Write(Encoding.UTF8.GetBytes(text));
        File.WriteAllBytes(file, [.. SHA256.HashData(all.ToArray()), .. all.ToArray()]);
        return file;
    }

    static string Why(string file)
    {
        try { Saved.Read(file); return ""; }
        catch (BadCityException e) { return e.Message; }   // anything else fails the test
    }

    [TestCase]
    public void ATruncatedOrChangedFileIsNeverHalfACity()
    {
        var bytes = File.ReadAllBytes(Write(Of(Lay(12, 60))));
        var file = Path.Combine(_dir, "broken.cimcity");
        for (var n = 0; n < bytes.Length; n = n < bytes.Length - 10 ? Math.Min(n + bytes.Length / 60, bytes.Length - 10) : n + 1)   // and each of the last ones
        {
            File.WriteAllBytes(file, bytes[..n]);
            AssertThat($"{n} of {bytes.Length}: {Why(file)}").IsEqual($"{n} of {bytes.Length}: The file is damaged.");
            var other = bytes.ToArray();
            other[n] ^= 0x55;
            File.WriteAllBytes(file, other);
            AssertThat($"{n} of {bytes.Length}: {Why(file)}").IsEqual($"{n} of {bytes.Length}: The file is damaged.");
            Saved.All(_dir);
        }
        AssertThat(Why(Path.Combine(_dir, "gone.cimcity"))).StartsWith("The file can't be read: ");
    }

    [TestCase]
    public void ANewerFileSaysSo()
    {
        var lines = Text(Write(Of(Lay(12)))).Split('\n');
        var file = Pack("""{"format": 2, "things": [1]}""" + "\nwhatever");
        AssertThat(Why(file)).IsEqual("A newer version of CIM City saved it. Update CIM City to open it.");
        AssertThat(Saved.All(_dir).Single(e => e.File == file).Problem).StartsWith("A newer version");
        // What a later version adds without a new format is left out.
        var city = JsonNode.Parse(lines[1])!;
        city["canals"] = new JsonArray(1, 2);
        city["places"]![0]!["districts"]![0]!["buildings"]![0]!["boarded"] = true;
        city["services"]!.AsArray().Add(new JsonObject { ["duty"] = "Library", ["place"] = 0, ["x"] = 0, ["y"] = 0, ["way"] = 0 });
        AssertThat(Why(Pack(lines[0] + "\n" + city))).IsEqual("");
    }

    // Each of these would crash or hang something later on.
    [TestCase]
    public void AHostileFileIsTurnedAway()
    {
        var lines = Text(Write(Full(Linked()))).Split('\n');
        void Bad(string what, Action<JsonNode> change)
        {
            var city = JsonNode.Parse(lines[1])!;
            change(city);
            AssertThat($"{what}: {Why(Pack(lines[0] + "\n" + city))}").IsEqual($"{what}: The file is damaged.");
        }
        JsonNode Area(JsonNode c) => c["places"]![1]!["districts"]![0]!;
        JsonNode Home(JsonNode c, int n = 0) => Area(c)["buildings"]![n]!;
        Bad("no roads", c => c["roads"] = new JsonArray());
        Bad("half a cell", c => c["roads"]!.AsArray().RemoveAt(0));
        Bad("no places", c => c["places"] = new JsonArray());
        Bad("null", c => c["places"]![0] = null);
        Bad("no class", c => Home(c)["class"] = null);
        Bad("without one", c => Home(c).AsObject().Remove("class"));
        Bad("far away", c => Home(c)["x"] = int.MinValue);
        Bad("nowhere near a street", c => Home(c)["way"] = 7);
        Bad("two in one place", c => { foreach (var k in new[] { "x", "y", "way" }) Home(c)[k] = Home(c, 1)[k]!.DeepClone(); });
        Bad("below nothing", c => Home(c)["size"] = -1);
        Bad("less than nobody", c => Home(c)["count"] = -5);
        Bad("another mark", c => Home(c)["mark"] = "moat");
        Bad("one fewer", c => Area(c)["buildings"]!.AsArray().RemoveAt(0));
        Bad("a long name", c => Home(c)["class"] = new string('x', 20000));
        Bad("a gate on grass", c => c["places"]![1]!["gates"] = new JsonArray(15000, 15000));
        Bad("a service of no place", c => c["services"]![0]!["place"] = 99);
        Bad("a rank on no street", c => c["ranks"] = new JsonArray(15000, 15000, 0));
        Bad("text", c => c["roads"] = "roads");
        Bad("half a station", c => c["stations"]!.AsArray().RemoveAt(0));
        Bad("one station too few", c => { for (var n = 0; n < 4; n++) c["stations"]!.AsArray().RemoveAt(0); });
        Bad("a station on a road", c => c["stations"]![3] = ((int)c["stations"]![3]! + 1) % 4);
        Bad("a line to nowhere", c => c["rails"]![0]!["places"]![0] = 2);
        Bad("a run from nowhere", c => c["rails"]![0]!["runs"]![0]!["home"] = -1);
        Bad("a way off the compass", c => c["rails"]![0]!["runs"]![0]!["way"]!["to"] = "0192");
        Bad("a way off the map", c => c["rails"]![0]!["runs"]![0]!["way"]!["to"] = new string('1', 30_000));
        Bad("a way without an end", c => c["rails"]![0]!["runs"]![0]!["way"]!["to"] = string.Concat(Enumerable.Repeat("13", 600_000)));
        Bad("a tram on the grass", c => c["places"]![1]!["trams"]![0]!["legs"]![0]!["to"] = "0000000000000000000000000000000000000000000000");
        Bad("a tram for nobody", c => c["places"]![1]!["trams"]![0]!["family"]![0] = 9999);
        Bad("a tram without a way", c => c["places"]![1]!["trams"]![0]!["legs"] = new JsonArray());
        Bad("a metro line to nobody", c => c["places"]![1]!["metro"]![0]!["ways"]![1] = 9999);
        Bad("a metro line in a circle", c => c["places"]![1]!["metro"]![0]!["ways"] = new JsonArray(1, 2, 2, 1));
        Bad("a metro line without a colour", c => c["places"]![1]!["metro"]![0]!["colour"] = 12);
        Bad("more free memory than there is", c => c["air"]!["load"]!["free"] = 5000);
        Bad("weather that there isn't", c => c["air"]!["sky"] = "frogs");
        AssertThat(Why(Pack(lines[0] + "\n" + string.Concat(Enumerable.Repeat("[", 100000))))).IsEqual("The file is damaged.");
        AssertThat(Why(Pack(new string(' ', 200 << 20)))).IsEqual("The file is damaged.");   // 200 MB in a small file
        AssertThat(Why(Pack(""))).IsEqual("The file is damaged.");
        AssertThat(Why(Pack("{}\n{}"))).IsEqual("The file is damaged.");
        AssertThat(Why(Pack("[1]\n{}"))).IsEqual("The file is damaged.");
    }

    // A file stands where the folder should go.
    [TestCase]
    public void WhatCannotBeWrittenLeavesNothingBehind()
    {
        var taken = Path.Combine(_dir, "taken");
        File.WriteAllText(taken, "");
        AssertThrown(() => Saved.Write(taken, Of(Lay(5)).Copy())).IsInstanceOf<IOException>();
        AssertThat(Directory.GetFileSystemEntries(_dir).Length).IsEqual(1);
    }
}
