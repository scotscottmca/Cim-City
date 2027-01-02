using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// By class count, and never by name (statement 8).
enum Kind { Village, Town, City }

// A class's building: its plot, and the road tile it faces. The computer's own is a tower.
sealed record Building(string Class, Cell At, Cell Front, bool Tower = false);

// Its spare plots are parks, until a class that's new takes one.
sealed record District(string Name, IReadOnlyList<Building> Buildings, IReadOnlyList<Cell> Parks);

// Gates are the road tiles where a road from elsewhere comes in.
sealed record Settlement(Town Town, Kind Kind, Cell Centre, IReadOnlyList<District> Districts, IReadOnlyList<Cell> Gates);

// The whole device as a map: where every settlement, district, road and building is. Nothing here draws, and nothing here
// depends on Godot. The same namespaces, classes and device always give the same map (statement 15).
sealed class CityMap
{
    public required IReadOnlyList<Settlement> Settlements { get; init; }
    public required IReadOnlySet<Cell> Roads { get; init; }

    // The classes that were deleted since the map was laid out (statement 63). Their buildings are still in their district, and this is the one place that says they're
    // gone: each of these plots is a park now, or will be once the garbage truck has been.
    public HashSet<Building> Removed { get; } = [];

    // The classes that came while the app was running, in that order. Each is in its district's buildings too, so the whole map grows with it.
    public IReadOnlyList<(Settlement Place, District District, Building Building)> Added => _added;
    readonly List<(Settlement, District, Building)> _added = [];

    public Building? Of(string ns, string name) => Settlements.Where(s => Is(s.Town.Path, ns)).SelectMany(s => s.Districts).SelectMany(d => d.Buildings).FirstOrDefault(b => Is(b.Class, name));
    static bool Is(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    // A class that's new takes the plot that Settle gives it at the next launch, or the next one after it that's still a park (statement 15). Null when
    // its district has none left, or when it's there already. Only on Godot's thread: everything that has the map sees it change.
    public Building? Grow(string ns, string name)
    {
        if (Settlements.FirstOrDefault(s => Is(s.Town.Path, ns)) is not { Town.Problem: null } place || place.Town.Classes.Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
        ((List<string>)place.Town.Classes).Add(name);
        var subject = Subjects.Of(name);
        var district = place.Districts.FirstOrDefault(d => d.Name == subject) ?? place.Districts.FirstOrDefault(d => d.Name == Subjects.General) ?? place.Districts.MaxBy(d => d.Parks.Count(Sights.Free.Contains));
        if (district == null || !district.Parks.Any(Sights.Free.Contains)) return null;
        var plots = district.Buildings.Select(b => b.At).Concat(district.Parks).Order().ToList();
        var n = (int)(Dice.Seed(0, name) % (ulong)plots.Count);
        while (!Sights.Free.Contains(plots[n])) n = (n + 1) % plots.Count;
        var building = new Building(name, plots[n], Front(plots[n], Roads));
        var buildings = (List<Building>)district.Buildings;
        buildings.Insert(buildings.Count(b => b.At.CompareTo(building.At) < 0), building);   // in the order that Settle has them in
        ((List<Cell>)district.Parks).Remove(building.At);
        Sights.Take(building.At);
        _added.Add((place, district, building));
        return building;
    }

    // The taxi ranks and the districts' boards.
    public Sights Sights { get => _sights ??= new Sights(this); init => _sights = value; }   // a saved city brings its own
    Sights? _sights;

    // The railway between the settlements (#87).
    public Rails Rails { get; init; } = Rails.None;

    // The way a straight piece of road runs, north to south (0) or west to east (1), or null for a bend, a crossing or an end.
    public int? Runs(Cell c) => Runs(Roads, c);
    static int? Runs(IReadOnlySet<Cell> roads, Cell c) => Enumerable.Range(0, 4).Where(w => roads.Contains(c + Cell.Ways[w])).Sum(w => 1 << w) switch { 0b0101 => 0, 0b1010 => 1, _ => null };

    // The class that stands for the computer itself. In a city it has a tower, in the centre and in no subject's district (statement 12).
    public const string Computer = "Win32_ComputerSystem", Centre = "City Centre";

    public static Kind KindOf(int classes) => classes >= 500 ? Kind.City : classes >= 50 ? Kind.Town : Kind.Village;

    // The same for two maps only when they're the same. It goes in the log, so it's a hash and tells nothing about the device.
    public string Fingerprint()
    {
        var text = new StringBuilder();
        foreach (var s in Settlements)
            foreach (var d in s.Districts)
            {
                text.Append(s.Town.Path).Append('|').Append(d.Name).Append('\n');
                foreach (var b in d.Buildings) text.Append(b.Class).Append(b.At).Append(b.Front).Append('\n');
            }
        foreach (var r in Roads.Order()) text.Append(r);
        foreach (var (c, joins) in Rails.Track.OrderBy(t => t.Key)) text.Append(c).Append(joins);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..12];
    }

    // One settlement before it has a place on the map: everything is relative to its own centre.
    sealed record Plan(Town Town, List<District> Districts, HashSet<Cell> Roads, IReadOnlyList<Cell> Gates, int West, int North, int East, int South);

    // device is Dice.Device's hash.
    public static CityMap Lay(IReadOnlyList<Town> towns, ulong device, CancellationToken stop = default)
    {
        // The tower is in one place, also when other namespaces have the class too: Windows keeps a copy in each language, such as in root\cimv2\ms_409.
        // That's the class's own namespace, or else the city with it that's nearest the root.
        bool IsOwn(int n) => towns[n].Path.Equals(@"root\cimv2", StringComparison.OrdinalIgnoreCase);
        var tower = Enumerable.Range(0, towns.Count).Where(n => (IsOwn(n) || KindOf(towns[n].Classes.Count) == Kind.City) && towns[n].Classes.Contains(Computer, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(IsOwn).ThenBy(n => towns[n].Path.Count(c => c == '\\')).ThenBy(n => towns[n].Path, StringComparer.OrdinalIgnoreCase).Append(-1).First();
        var plans = new Plan[towns.Count];
        System.Threading.Tasks.Parallel.For(0, towns.Count, new() { CancellationToken = stop }, n => plans[n] = Draw(towns[n], device, n == tower));

        var at = Place(plans, device);
        var roads = new HashSet<Cell>();
        for (var n = 0; n < plans.Length; n++) foreach (var c in plans[n].Roads) roads.Add(c + at[n]);
        // Nothing but a road out crosses a settlement's own ground.
        var ground = new HashSet<Cell>();
        for (var n = 0; n < plans.Length; n++)
            for (var x = plans[n].West + 1; x < plans[n].East; x++)
                for (var y = plans[n].North + 1; y < plans[n].South; y++) ground.Add(at[n] + new Cell(x, y));
        var stations = Rails.Sites([.. towns.Select(t => t.Path)], at, [.. plans.Select((p, n) => p.Gates.Select(g => g + at[n]).ToList())], device);
        Join(plans, at, roads, ground, stations, stop);

        return new CityMap
        {
            Roads = roads,
            Rails = Rails.Lay(towns, stations, roads, ground, stop),
            Settlements = plans.Select((p, n) => new Settlement(p.Town with { Classes = p.Town.Classes.ToList() }, KindOf(p.Town.Classes.Count), at[n], p.Districts.Select(d => new District(d.Name,
                d.Buildings.Select(b => b with { At = b.At + at[n], Front = b.Front + at[n] }).ToList(), d.Parks.Select(c => c + at[n]).ToList())).ToList(), Entries(p, at[n], roads))).ToList()
        };
    }

    // Where a road from elsewhere comes in, on a straight piece of it by the first plot or the first street: a sign over the road stands there.
    static List<Cell> Entries(Plan p, Cell at, HashSet<Cell> roads)
    {
        var entries = new List<Cell>();
        var plots = p.Districts.SelectMany(d => d.Buildings.Select(b => b.At).Concat(d.Parks)).Select(c => c + at).ToHashSet();
        for (var g = 0; g < p.Gates.Count; g++)
        {
            Cell gate = p.Gates[g] + at, way = Cell.Ways[g];
            if (!roads.Contains(gate) || !Cell.Ways.Any(w => w != way * -1 && roads.Contains(gate + w))) continue;
            Cell? found = null;
            for (var n = 0; n < 20; n++)
            {
                var c = gate - way * n;
                if (roads.Contains(c) && Runs(roads, c) == g % 2) found = c;
                else if (found != null || n > 3) break;
                if (found != null && Cell.Ways.Any(w => plots.Contains(c + w))) break;
            }
            entries.Add(found ?? gate);
        }
        return entries;
    }

    // Room for a few more classes than there are, in steps: a class or two more or less leaves every street where it is.
    // Three at least: a plot for a taxi rank, one for a building of the city's own, and one for a class that's new.
    static int Room(int classes)
    {
        var room = 4;
        while (room < classes + 3) room += Math.Max(2, room / 8);
        return room;
    }

    static Plan Draw(Town town, ulong device, bool tower)
    {
        var seed = Dice.Seed(device, town.Path);
        var dice = new Dice(seed);
        var computer = !tower || KindOf(town.Classes.Count) != Kind.City ? null : town.Classes.FirstOrDefault(c => c.Equals(Computer, StringComparison.OrdinalIgnoreCase));
        var subjects = Subjects.Districts(town.Classes.Where(c => c != computer)).Select(d => (name: d.Key, classes: d.Value, room: Room(d.Value.Count))).ToList();
        var room = subjects.Sum(d => d.room) + (computer != null ? 1 : 0);
        var streets = new Streets(dice, room + 4);   // the four gates take a plot each
        var gates = streets.OpenGates();
        var plots = streets.Plots.OrderBy(streets.Out).ThenBy(c => c).Take(room).ToList();

        var used = plots.ToHashSet();
        var districts = new List<District>();
        if (computer != null)
        {
            // The first with a street to its south, where the viewer is: that's where its front and its gardens are.
            var way = Cell.Ways[2];
            var at = plots.First(c => streets.Roads.Contains(c + way));
            plots.Remove(at);
            districts.Add(new District(Centre, [new Building(computer, at, at + way, true)], []));
        }
        foreach (var (name, own) in Divide(plots, subjects.OrderBy(d => Dice.Seed(seed, d.name)).Select(d => (d.name, d.room)).ToList(), dice))
            districts.Add(Settle(name, subjects.First(d => d.name == name).classes, own, streets.Roads));
        districts.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

        // Streets that lead to nothing go.
        var ends = new Stack<Cell>(streets.Roads.Order());
        while (ends.TryPop(out var c))
        {
            if (!streets.Roads.Contains(c) || gates.Contains(c)) continue;
            var next = Cell.Ways.Select(w => c + w).Where(streets.Roads.Contains).ToList();
            if (next.Count > 1 || Cell.Ways.Any(w => used.Contains(c + w))) continue;
            streets.Roads.Remove(c);
            foreach (var r in next) ends.Push(r);
        }
        return new Plan(town, districts, streets.Roads, gates, gates.Min(c => c.X), gates.Min(c => c.Y), gates.Max(c => c.X), gates.Max(c => c.Y));
    }

    // Cuts the plots into compact neighbourhoods of exactly these sizes: in two across the longer side, and each part again.
    static IEnumerable<(string name, List<Cell> plots)> Divide(List<Cell> plots, List<(string name, int room)> districts, Dice dice)
    {
        if (districts.Count == 0) yield break;
        if (districts.Count == 1) { yield return (districts[0].name, plots); yield break; }
        int total = districts.Sum(d => d.room), first = 0, take = 0;
        while (first < districts.Count - 1 && (first == 0 || take + districts[first].room / 2 <= total / 2)) take += districts[first++].room;
        bool wide = plots.Max(c => c.X) - plots.Min(c => c.X) >= plots.Max(c => c.Y) - plots.Min(c => c.Y);
        var slope = dice.Share() * .8 - .4;   // not square to the streets
        var across = plots.OrderBy(c => wide ? c.X + slope * c.Y : c.Y + slope * c.X).ThenBy(c => c).ToList();
        foreach (var d in Divide(across[..take], districts[..first], dice)) yield return d;
        foreach (var d in Divide(across[take..], districts[first..], dice)) yield return d;
    }

    static Cell Front(Cell plot, IReadOnlySet<Cell> roads) => Cell.Ways.Select(w => plot + w).First(roads.Contains);

    // Windows' own classes get their plots first: what comes later is mostly another program's, and then it moves none of them.
    static bool IsWindows(string name) => name.StartsWith("Win32_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("CIM_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("MS", StringComparison.OrdinalIgnoreCase);

    // A class's plot comes from its own name, so a new class takes a park and the others stay where they are.
    static District Settle(string name, List<string> classes, List<Cell> plots, HashSet<Cell> roads)
    {
        plots.Sort();
        var taken = new string?[plots.Count];
        foreach (var (c, seed) in classes.Select(c => (c, seed: Dice.Seed(0, c))).OrderByDescending(c => IsWindows(c.c)).ThenBy(c => c.seed))
        {
            var n = (int)(seed % (ulong)plots.Count);
            while (taken[n] != null) n = (n + 1) % plots.Count;
            taken[n] = c;
        }
        var buildings = new List<Building>();
        var parks = new List<Cell>();
        for (var n = 0; n < plots.Count; n++)
        {
            if (taken[n] is { } c) buildings.Add(new Building(c, plots[n], Front(plots[n], roads)));
            else parks.Add(plots[n]);
        }
        return new District(name, buildings, parks);
    }

    // The biggest settlement first, and each next one near the namespace it's in, wherever there's room.
    static Cell[] Place(Plan[] plans, ulong device)
    {
        var at = new Cell[plans.Length];
        var placed = new List<int>();
        foreach (var n in Enumerable.Range(0, plans.Length).OrderByDescending(n => plans[n].Town.Classes.Count).ThenBy(n => plans[n].Town.Path, StringComparer.OrdinalIgnoreCase))
        {
            var p = plans[n];
            var dice = new Dice(Dice.Seed(device, "place " + p.Town.Path));
            var home = placed.Where(o => p.Town.Path.StartsWith(plans[o].Town.Path + "\\", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(o => plans[o].Town.Path.Length).Select(o => at[o]).FirstOrDefault();
            int gap = dice.Next(5, 12);
            double turn = dice.Share() * 2 * Math.PI;
            for (var far = 0.0; ; far += .4, turn += 2.4)   // outwards in a spiral
            {
                var c = home + new Cell((int)Math.Round(far * 1.3 * Math.Cos(turn)), (int)Math.Round(far * Math.Sin(turn)));
                if (placed.Any(o => c.X + p.West - gap <= at[o].X + plans[o].East && c.X + p.East + gap >= at[o].X + plans[o].West
                    && c.Y + p.North - gap <= at[o].Y + plans[o].South && c.Y + p.South + gap >= at[o].Y + plans[o].North)) continue;
                at[n] = c;
                break;
            }
            placed.Add(n);
        }
        return at;
    }

    // Joins every settlement: the shortest set of roads that reaches them all, and one more for every eight so there are ways round.
    static void Join(Plan[] plans, Cell[] at, HashSet<Cell> roads, HashSet<Cell> ground, Station[] stations, CancellationToken stop)
    {
        int Gap(int a, int b)
        {
            var x = Math.Max(at[a].X + plans[a].West - at[b].X - plans[b].East, at[b].X + plans[b].West - at[a].X - plans[a].East);
            var y = Math.Max(at[a].Y + plans[a].North - at[b].Y - plans[b].South, at[b].Y + plans[b].North - at[a].Y - plans[a].South);
            return Math.Max(x, 0) + Math.Max(y, 0);
        }
        var links = new List<(int a, int b)>();
        var joined = new List<int> { 0 };
        var rest = Enumerable.Range(1, plans.Length - 1).ToList();
        while (rest.Count > 0)
        {
            var (a, b) = joined.SelectMany(a => rest.Select(b => (a, b))).MinBy(l => (Gap(l.a, l.b), l.a, l.b));
            links.Add((a, b));
            joined.Add(b);
            rest.Remove(b);
        }
        links.AddRange(Enumerable.Range(0, plans.Length).SelectMany(a => Enumerable.Range(a + 1, plans.Length - a - 1).Select(b => (a, b)))
            .Where(l => !links.Contains(l) && !links.Contains((l.b, l.a))).OrderBy(l => Gap(l.a, l.b)).ThenBy(l => l).Take(plans.Length / 8).ToList());

        var (kept, across) = Rails.Kept(stations);
        kept.UnionWith(ground);
        var open = stations.Select(s => s.Front).ToHashSet();   // a station always has its road
        foreach (var (a, b) in links)
        {
            stop.ThrowIfCancellationRequested();
            var way = Way(plans[a], at[a], plans[b], at[b], roads, kept, across, 16) ?? Way(plans[a], at[a], plans[b], at[b], roads, kept, across, 400)
                ?? throw new InvalidOperationException($"no way from {plans[a].Town.Path} to {plans[b].Town.Path}");
            foreach (var c in way) roads.Add(c);
            open.Add(way[0]);
            open.Add(way[^1]);
        }

        // A road out that no road took ends nowhere, so it goes.
        for (var n = 0; n < plans.Length; n++)
        {
            var plots = plans[n].Districts.SelectMany(d => d.Buildings.Select(b => b.At).Concat(d.Parks)).Select(c => c + at[n]).ToHashSet();
            foreach (var gate in plans[n].Gates)
                for (var c = gate + at[n]; ;)
                {
                    var next = Cell.Ways.Select(w => c + w).Where(roads.Contains).ToList();
                    if (open.Contains(c) || next.Count != 1 || !roads.Contains(c) || Cell.Ways.Any(w => plots.Contains(c + w))) break;
                    roads.Remove(c);
                    c = next[0];
                }
        }
    }

    // The cheapest way between two settlements' gates: straight rather than winding, and along a road that's there already. across has the places where it may only go straight on, and which way.
    static List<Cell>? Way(Plan a, Cell atA, Plan b, Cell atB, HashSet<Cell> roads, HashSet<Cell> closed, Dictionary<Cell, int> across, int margin)
    {
        int west = Math.Min(a.West + atA.X, b.West + atB.X) - margin, east = Math.Max(a.East + atA.X, b.East + atB.X) + margin;
        int north = Math.Min(a.North + atA.Y, b.North + atB.Y) - margin, south = Math.Max(a.South + atA.Y, b.South + atB.Y) + margin;
        var ends = b.Gates.Select(g => g + atB).ToHashSet();
        var best = new Dictionary<(Cell c, int way), int>();
        var from = new Dictionary<(Cell c, int way), (Cell c, int way)>();
        var queue = new PriorityQueue<(Cell c, int way), (int cost, Cell c, int way)>();
        for (var g = 0; g < 4; g++) { var s = (a.Gates[g] + atA, g); best[s] = 0; queue.Enqueue(s, (0, s.Item1, g)); }
        while (queue.TryDequeue(out var s, out var p))
        {
            if (p.cost > best[s]) continue;
            if (ends.Contains(s.c))
            {
                var way = new List<Cell> { s.c };
                while (from.TryGetValue(s, out var before)) way.Add((s = before).c);
                way.Reverse();
                return way;
            }
            for (var w = 0; w < 4; w++)
            {
                if ((w + 2) % 4 == s.way) continue;
                Cell d = Cell.Ways[w], c = s.c + d, side = d.Turned();
                if (c.X < west || c.X > east || c.Y < north || c.Y > south || closed.Contains(c)) continue;
                if (across.ContainsKey(s.c) && w != s.way || across.TryGetValue(c, out var over) && w % 2 != over) continue;   // straight over the railway
                var there = roads.Contains(c);
                // Never two roads side by side: a road is one tile wide.
                if (!there || !roads.Contains(s.c))
                {
                    if (roads.Contains(c + side) && roads.Contains(s.c + side) || roads.Contains(c - side) && roads.Contains(s.c - side)) continue;
                    if (roads.Contains(c + d) && (roads.Contains(c + side) && roads.Contains(c + side + d) || roads.Contains(c - side) && roads.Contains(c - side + d))) continue;
                }
                var cost = p.cost + (there ? 4 : 10) + (w == s.way ? 0 : 25);
                if (best.TryGetValue((c, w), out var old) && old <= cost) continue;
                best[(c, w)] = cost;
                from[(c, w)] = s;
                queue.Enqueue((c, w), (cost, c, w));
            }
        }
        return null;
    }
}
