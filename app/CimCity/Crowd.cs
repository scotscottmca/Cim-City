using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// What a filter asks of one property.
enum Test { Is, IsNot, Contains, More, Less }

// One filter of a question.
sealed record Condition(string Property, Test Test, string Value)
{
    public static readonly string[] Words = ["is", "is not", "contains", "more than", "less than"];   // in the order of Test
    public string Text => $"{Property} {Words[(int)Test]} {(Value == "" ? "empty" : Value)}";
}

// Instances that have a value in common, by their numbers. Weight is what they add up to, or how many they are.
sealed record Group(string Name, IReadOnlyList<int> Members, decimal Weight);

// A class with 100 instances or more (#85): what they have in common, which are off, which are worth a look, and what a question finds.
// A short list of classes is known here, and any other says what it can. No Godot here.
sealed class Crowd
{
    sealed record Known(string About, string One, string Many, string By)
    {
        public Func<Resident, bool>? Off, Look;
        public string OffSays = "", LookSays = "";
        public Func<Resident, string> Problem = _ => "";
        public string? Weigh;   // in bytes
        public string WeighSays = "";
        public (string Label, Func<Resident, bool> Is)[] Count = [];
        public Dictionary<string, Func<object?, string>> Values = [];   // numbers that mean something
    }

    static readonly Known Other = new("", "instance", "instances", "");
    static uint Number(object? value) => value switch { uint u => u, ushort s => s, int i and >= 0 => (uint)i, byte b => b, _ => 0 };
    static Func<object?, string> Meaning(params (uint Number, string Text)[] all) => v => v == null ? "" : all.Where(a => a.Number == Number(v)).Select(a => a.Text).FirstOrDefault() ?? Resident.Text(v);
    static bool Is(object? value, string text) => Resident.Text(value).Equals(text, StringComparison.OrdinalIgnoreCase);

    static Known Runs(string about, string one, string many) => new(about, one, many, "StartMode")
    {
        Off = r => !Is(r["State"], "Running"), OffSays = "aren't running",
        // 1077 only means that nothing has started it since Windows did.
        Look = r => !Is(r["State"], "Running") && Number(r["ExitCode"]) is not (0 or 1077), LookSays = "stopped with an error", Problem = r => $"Error {Resident.Text(r["ExitCode"])}",
        Count = [("running", r => Is(r["State"], "Running")), ("not running", r => !Is(r["State"], "Running"))]
    };

    static readonly Dictionary<string, Known> All = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Win32_Process"] = new("The programs running now.", "process", "processes", "Name")
        {
            Look = r => r["WorkingSetSize"] is ulong and > 1UL << 30, LookSays = "use over 1 GB each", Problem = r => Story.Bytes(r["WorkingSetSize"] as ulong? ?? 0),
            Weigh = "WorkingSetSize", WeighSays = "memory in use"
        },
        ["Win32_Thread"] = new("The separate jobs that each program has under way.", "thread", "threads", ByProgram)
        {
            Count = [("waiting", r => Number(r["ThreadState"]) == 5), ("running", r => Number(r["ThreadState"]) == 2)],
            Values = { ["ThreadState"] = Meaning((0, "Initialized"), (1, "Ready"), (2, "Running"), (3, "Standby"), (4, "Terminated"), (5, "Waiting"), (6, "Transition"), (7, "Unknown")) }
        },
        ["Win32_PnPEntity"] = new("The devices that Windows knows, real ones and virtual ones.", "device", "devices", "PNPClass")
        {
            Off = r => Number(r["ConfigManagerErrorCode"]) == 22, OffSays = "are switched off",
            Look = r => Number(r["ConfigManagerErrorCode"]) is not (0 or 22), LookSays = "have a problem, such as no driver",
            Problem = r => Number(r["ConfigManagerErrorCode"]) switch { 28 => "No driver", 45 => "Not connected", var n => $"Problem code {n}" },
            Count = [("with a problem", r => Number(r["ConfigManagerErrorCode"]) is not (0 or 22))]
        },
        ["Win32_Service"] = Runs("The programs that Windows runs in the background.", "service", "services"),
        ["Win32_SystemDriver"] = Runs("The drivers that Windows can load.", "driver", "drivers"),
        ["MSFT_NetFirewallRule"] = new("What Windows Firewall lets in and out of this device.", "rule", "rules", "Direction")
        {
            Off = r => Number(r["Enabled"]) == 2, OffSays = "are switched off",
            Count = [("switched on", r => Number(r["Enabled"]) == 1), ("switched off", r => Number(r["Enabled"]) == 2)],
            Values =
            {
                ["Direction"] = Meaning((1, "Inbound"), (2, "Outbound")), ["Enabled"] = Meaning((1, "Yes"), (2, "No")), ["Action"] = Meaning((0, "Not configured"), (2, "Allow"), (4, "Block")),
                ["Profiles"] = v => v == null ? "" : Number(v) switch { 0 => "Any: Domain, Private, Public", > 7 => Resident.Text(v), var n => string.Join(", ", new[] { "Domain", "Private", "Public" }.Where((_, bit) => (n >> bit & 1) == 1)) }
            }
        }
    };

    const string ByProgram = "Process name";   // not a property: it's looked up
    const int Few = 40;                        // kinds, for a class nobody knows: with more, the signs say too little

    // The class that says what an instance belongs to.
    public static string? Needs(string name) => name.Equals("Win32_Thread", StringComparison.OrdinalIgnoreCase) ? "Win32_Process" : null;

    readonly string _name;
    readonly Known _known;
    readonly Dictionary<string, object?[]> _columns = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Resident> Residents { get; }
    public IReadOnlyList<string> Properties { get; }   // that any of them has a value in
    public IReadOnlyList<string> Ways { get; }         // the properties that they can be sorted by
    public string? By { get; }                         // the one that tells most, or null when they have nothing in common
    public string About { get; }
    public bool[] Off { get; }
    public bool[] Look { get; }

    // linked is what's in the class that Needs names, or null when it couldn't be read. cut is whether there are more instances than these.
    public Crowd(string name, IReadOnlyList<Resident> residents, IReadOnlyList<Resident>? linked = null, bool cut = false)
    {
        (_name, Residents, _known) = (name, residents, All.GetValueOrDefault(name) ?? Other);
        About = $"{_known.About}{(cut ? $" Only the first {residents.Count:N0} instances were read. There are more." : "")}".Trim();
        Off = [.. residents.Select(r => _known.Off?.Invoke(r) == true)];
        Look = [.. residents.Select(r => _known.Look?.Invoke(r) == true)];
        var names = residents.Take(50).SelectMany(r => r.Properties.Select(p => p.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (linked != null && Needs(name) != null)
        {
            var programs = linked.GroupBy(p => Resident.Text(p["Handle"])).ToDictionary(g => g.Key, g => Resident.Text(g.First()["Name"]));
            _columns[ByProgram] = [.. residents.Select(r => (object?)programs.GetValueOrDefault(Resident.Text(r["ProcessHandle"]), ""))];
            names.Insert(0, ByProgram);
        }
        Properties = [.. names.Where(p => Column(p).Any(v => Resident.Text(v) != ""))];

        var (ways, best) = (new List<string>(), (Way: (string?)null, Score: -1.0));
        foreach (var p in Properties)
        {
            var kinds = Column(p).GroupBy(v => Said(p, v), StringComparer.OrdinalIgnoreCase).Select(g => (g.Key, Count: g.Count())).ToList();
            if (kinds.Count < 2 || kinds.Count > Math.Max(Few, residents.Count / 2) || kinds.Count == residents.Count) continue;
            ways.Add(p);
            // The one that tells most: even groups, in words, that everyone is in.
            var score = kinds.Sum(k => -k.Count / (double)residents.Count * Math.Log2(k.Count / (double)residents.Count));
            score *= (Column(p).FirstOrDefault(v => v != null) is string ? 1.5 : 1) * (1 - kinds.Where(k => k.Key == "").Sum(k => k.Count) / (double)residents.Count);
            if (kinds.Count > Few) score /= 100;
            if (score > best.Score) best = (p, score);
        }
        Ways = ways;
        By = ways.FirstOrDefault(w => w.Equals(_known.By, StringComparison.OrdinalIgnoreCase)) ?? (_known.By == ByProgram && ways.Contains("ProcessHandle") ? "ProcessHandle" : best.Way);
    }

    // A property's value in every instance. The instances of a class have their properties in the same order.
    object?[] Column(string property)
    {
        if (_columns.TryGetValue(property, out var column)) return column;
        var at = Residents.Count == 0 ? -1 : Residents[0].Properties.ToList().FindIndex(p => p.Name.Equals(property, StringComparison.OrdinalIgnoreCase));
        return _columns[property] = [.. Residents.Select(r => at >= 0 && at < r.Properties.Count && r.Properties[at].Name.Equals(property, StringComparison.OrdinalIgnoreCase) ? r.Properties[at].Value : r[property])];
    }

    string Said(string property, object? value) => _known.Values.TryGetValue(property, out var meaning) ? meaning(value) : Resident.Text(value).Trim();

    // The biggest first. Only those that match, when there's a question.
    public IReadOnlyList<Group> Groups(string? by, bool[]? match = null)
    {
        var some = Enumerable.Range(0, Residents.Count).Where(i => match == null || match[i]);
        if (by == null) return some.ToList() is { Count: > 0 } all ? [new Group($"All {_known.Many}", all, Weigh(all))] : [];
        var column = Column(by);
        return [.. some.GroupBy(i => Said(by, column[i]), StringComparer.OrdinalIgnoreCase).Select(g => (g.Key, All: g.ToList()))
            .Select(g => new Group(g.Key == "" ? $"No {by}" : Short(g.Key), g.All, Weigh(g.All))).OrderByDescending(g => g.Members.Count).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)];
    }

    static string Short(string text)
    {
        var line = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length > 80 ? line[..80] + "..." : line;
    }

    decimal Weigh(IReadOnlyList<int> members)
    {
        if (_known.Weigh == null) return members.Count;
        var column = Column(_known.Weigh);
        return members.Sum(i => column[i] as ulong? ?? 0m);
    }

    string Count(int n) => $"{n:N0} {(n == 1 ? _known.One : _known.Many)}";

    // On a group's sign and in its row.
    public string Says(Group g) => _known.Weigh == null ? Count(g.Members.Count) : Story.Bytes(g.Weight) + (g.Members.Count == 1 ? "" : ", " + Count(g.Members.Count));
    public string InRow(Group g) => _known.Weigh == null ? $"{g.Members.Count:N0}" : Story.Bytes(g.Weight) + (g.Members.Count == 1 ? "" : $"  × {g.Members.Count:N0}");
    public string Problem(int who) => _known.Problem(Residents[who]);
    public string Title(int who) => _name.Equals("Win32_Thread", StringComparison.OrdinalIgnoreCase)
        ? $"{(_columns.TryGetValue(ByProgram, out var programs) && programs[who] is string and not "" and var p ? p : "Process " + Resident.Text(Residents[who]["ProcessHandle"]))}, thread {Resident.Text(Residents[who]["Handle"])}"
        : Short(Story.Title(Residents[who], who));
    // What tells an instance from the others in a list.
    public string Beside(int who, string? by) => _known.Weigh != null ? Story.Bytes(Column(_known.Weigh)[who] as ulong? ?? 0) : by != null ? Short(Said(by, Column(by)[who])) : "";

    public IReadOnlyList<(string Value, string Label)> Tiles(string? by)
    {
        var tiles = new List<(string, string)> { ($"{Residents.Count:N0}", Residents.Count == 1 ? "instance" : "instances") };
        foreach (var (label, holds) in _known.Count) tiles.Add(($"{Residents.Count(holds):N0}", label));
        if (by != null && tiles.Count < 3) tiles.Add(($"{Groups(by).Count:N0}", by.Equals("Name", StringComparison.OrdinalIgnoreCase) ? "different names" : $"kinds of {by}"));
        if (_known.Weigh != null) tiles.Add((Story.Bytes(Weigh([.. Enumerable.Range(0, Residents.Count)])), _known.WeighSays));
        return tiles;
    }

    public string RowsTitle(string? by) => by == null ? "" : _known.Weigh != null ? $"Most {_known.WeighSays} ({_known.Weigh}), added up by {by}" : $"Most {_known.Many}, by {by}";

    // What the inside of the building shows.
    public string Key(Shop shop)
    {
        var thing = shop.IsWarehouse ? "box" : "product";
        var text = $"one {thing} for {(shop.Each == 1 ? $"each {_known.One}" : $"every {shop.Each:N0} {_known.Many}")}{(shop.By == null ? "" : $", shelved by {shop.By}")}.";
        if (_known.Off != null && Off.Any(o => o)) text += $" Empty boxes {_known.OffSays}.";
        var (all, floor) = (Look.Count(l => l), shop.OnTheFloor);
        if (all > 0) text += $" Cardboard boxes on the floor {_known.LookSays}.{(all > floor ? $" {all - floor:N0} more are on the shelves." : "")}";
        if (_known == Other || shop.IsWarehouse) text += shop.IsWarehouse ? " Dark and light only tell neighbours apart." : " The kind of product only tells neighbours apart.";
        return text;
    }

    // ---------- the question ----------

    // Which instances every one of the filters holds for.
    public bool[] Matching(IReadOnlyList<Condition> asked)
    {
        var match = new bool[Residents.Count];
        Array.Fill(match, true);
        foreach (var c in asked)
        {
            var column = Column(c.Property);
            for (var i = 0; i < match.Length; i++) match[i] &= Holds(c, column[i]);
        }
        return match;
    }

    bool Holds(Condition c, object? value)
    {
        const StringComparison any = StringComparison.OrdinalIgnoreCase;
        var said = Said(c.Property, value);
        return c.Test switch
        {
            Test.Is => said.Equals(c.Value, any) || Resident.Text(value).Equals(c.Value, any),
            Test.IsNot => !said.Equals(c.Value, any) && !Resident.Text(value).Equals(c.Value, any),
            Test.Contains => said.Contains(c.Value, any),
            _ => Compare(value, c.Value) is { } way && (c.Test == Test.More ? way > 0 : way < 0)
        };
    }

    static int? Compare(object? value, string with) => value switch
    {
        null => null,
        DateTime d => Date(with) is { } day ? d.CompareTo(day) : null,
        _ => Amount(Resident.Text(value)) is { } a && Amount(with) is { } b ? a.CompareTo(b) : null
    };

    static DateTime? Date(string text) => DateTime.TryParse(text, CultureInfo.CurrentCulture, out var d) ? d : null;

    // 1 GB is as good as 1073741824.
    static decimal? Amount(string text)
    {
        text = text.Trim();
        var unit = Array.FindIndex(new[] { "KB", "MB", "GB", "TB" }, u => text.EndsWith(u, StringComparison.OrdinalIgnoreCase));
        if (unit >= 0) text = text[..^2];
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out n) ? Math.Clamp(n, -1e15m, 1e24m) * (unit < 0 ? 1 : 1L << 10 * (unit + 1)) : null;
    }

    // Why a filter can't be asked, or null when it can.
    public static string? Wrong(Condition c) => c.Test switch
    {
        Test.Is or Test.IsNot => null,
        Test.Contains => c.Value == "" ? "Type what to look for." : null,
        _ => Amount(c.Value) == null && Date(c.Value) == null ? "Type a number, such as 100 or 1 GB, or a date." : null
    };
}
