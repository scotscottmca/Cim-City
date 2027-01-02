using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

// A settlement's railway station: its plot, the road tile it stands on, and the track along its platform. Out is the way from the road past the gate, and Along
// one of the two ways that the track runs.
sealed record Station(int Place, Cell Plot, Cell Front, Cell Track, int Out, int Along);

// The way from one station to the next one on a line, with both of their tracks in it. Home is where its train stands when it has nothing to do.
sealed record Run(Station Home, Station To, IReadOnlyList<Cell> Way);

// A line of the railway. The main line has a part for each namespace with others inside it, and those are its stations. An extra line has the namespaces that
// share some providers, which are in Providers.
sealed record RailLine(IReadOnlyList<int> Places, IReadOnlyList<Provider> Providers, IReadOnlyList<Run> Runs)
{
    public bool Main => Providers.Count == 0;
}

// The railway (statement 36): which settlements are joined comes from the namespaces alone, and the map only says where there's room for the track. A
// place is its number in the list of settlements. No Godot here. The same namespaces and the same map always give the same railway.
sealed class Rails
{
    public static readonly Rails None = new();
    public IReadOnlyList<Station> Stations { get; private init; } = [];   // one for each place, in the same order
    public IReadOnlyList<RailLine> Lines { get; private init; } = [];
    public IReadOnlyDictionary<Cell, int> Track => _track.Joins;
    public int Missing { get; private set; }   // there was no room for so many runs
    readonly Tracks _track = new();
    readonly Dictionary<(Cell, int pair), int> _owners = [];   // which line laid it first
    const int Extra = -1;

    // A railway that was laid before (#91), wherever this version would lay it.
    public static Rails Of(IReadOnlyList<Station> stations, IReadOnlyList<RailLine> lines)
    {
        if (stations.Count == 0) return None;
        var rails = new Rails { Stations = stations, Lines = lines };
        foreach (var r in lines.SelectMany(l => l.Runs)) rails._track.Lay(r.Way);
        rails.Note();
        return rails;
    }

    // The lines that use a tile, for the sign over it.
    public IEnumerable<RailLine> LinesAt(Cell c) => _users.TryGetValue(c, out var lines) ? lines : [];
    readonly Dictionary<Cell, List<RailLine>> _users = [];

    // ---------- what's joined ----------

    // The namespace that each one is in, or -1 for the top one. When that isn't on the map, it's the next one up, or the top.
    public static int[] Parents(IReadOnlyList<string> paths)
    {
        var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var n = 0; n < paths.Count; n++) index[paths[n]] = n;
        var top = Enumerable.Range(0, paths.Count).OrderBy(n => paths[n].Count(c => c == '\\')).ThenBy(n => paths[n], StringComparer.OrdinalIgnoreCase).Append(-1).First();
        return [.. paths.Select((path, n) =>
        {
            for (var end = path.LastIndexOf('\\'); end > 0; end = path.LastIndexOf('\\', end - 1)) if (index.TryGetValue(path[..end], out var parent)) return parent;
            return n == top ? -1 : top;
        })];
    }

    // The places that share a provider. Providers that serve the same places share a line too.
    public static IReadOnlyList<(IReadOnlyList<int> places, IReadOnlyList<Provider> providers)> Shared(IReadOnlyList<Town> towns) =>
        [.. Enumerable.Range(0, towns.Count).OrderBy(n => towns[n].Path, StringComparer.OrdinalIgnoreCase).SelectMany(n => towns[n].Providers.Where(p => p.Key != "").DistinctBy(p => p.Key).Select(p => (n, p)))
            .GroupBy(s => s.p.Key).Where(g => g.Count() > 1).Select(g => (places: g.Select(s => s.n).ToList(), g.OrderBy(s => s.p.Name, StringComparer.Ordinal).First().p))
            .GroupBy(s => string.Join(",", s.places)).Select(g => ((IReadOnlyList<int>)g.First().places, (IReadOnlyList<Provider>)[.. g.Select(s => s.p).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Key, StringComparer.Ordinal)]))
            .OrderBy(l => string.Join("|", l.Item1.Select(n => towns[n].Path)), StringComparer.OrdinalIgnoreCase)];

    // ---------- where it lies ----------

    // Where the stations stand, before there are any roads between the settlements: outside, at the gate nearest the place they belong to. The building is
    // beside the road, and the track runs along its far side and across that road.
    public static Station[] Sites(IReadOnlyList<string> paths, IReadOnlyList<Cell> centres, IReadOnlyList<IReadOnlyList<Cell>> gates, ulong device)
    {
        if (paths.Count < 2) return [];   // no train would ever go anywhere
        var parents = Parents(paths);
        return [.. paths.Select((path, n) =>
        {
            var dice = new Dice(Dice.Seed(device, "station " + path));
            var (any, side) = (dice.Next(4), dice.Next(2) * 2 + 1);
            var to = parents[n] < 0 ? gates[n][any] : centres[parents[n]];
            var g = Enumerable.Range(0, 4).MinBy(w => (Far(gates[n][w], to), w));
            Cell gate = gates[n][g], along = Cell.Ways[(g + side) % 4];
            return new Station(n, gate + along, gate, gate + along + Cell.Ways[g], g, (g + side) % 4);
        })];
    }
    static int Far(Cell a, Cell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    // What the roads have to leave alone: the plot and the platform, and the track on both sides of it, which a road may only go straight across.
    public static (HashSet<Cell> never, Dictionary<Cell, int> across) Kept(IEnumerable<Station> stations)
    {
        var (never, across) = (new HashSet<Cell>(), new Dictionary<Cell, int>());
        foreach (var s in stations)
        {
            never.Add(s.Plot);
            never.Add(s.Track);
            foreach (var far in new[] { -2, -1, 1, 2 }) across[s.Track + Cell.Ways[s.Along] * far] = s.Out % 2;
        }
        return (never, across);
    }

    // roads are all there are, closed is where no track can lie: the settlements' own ground.
    public static Rails Lay(IReadOnlyList<Town> towns, Station[] stations, IReadOnlySet<Cell> roads, IReadOnlySet<Cell> closed, CancellationToken stop)
    {
        if (stations.Length == 0) return None;
        // The main line leaves each station on the side away from the road, because the station's own train stands there. When that boxes a station in, the whole
        // railway is laid again without it: every place on the line matters more.
        Rails Try(bool clear)
        {
            var rails = new Rails { Stations = stations, Lines = new List<RailLine>() };
            rails.Lay(towns, roads, closed, (List<RailLine>)rails.Lines, clear, stop);
            return rails;
        }
        var first = Try(true);
        return first.Missing == 0 || Try(false) is var second && second.Missing >= first.Missing ? first : second;
    }

    void Lay(IReadOnlyList<Town> towns, IReadOnlySet<Cell> roads, IReadOnlySet<Cell> closed, List<RailLine> lines, bool clear, CancellationToken stop)
    {
        var parents = Parents([.. towns.Select(t => t.Path)]);
        const int margin = 12;   // for ways round the outermost places
        var map = new Finding(new(roads.Min(c => c.X) - margin, roads.Min(c => c.Y) - margin), new(roads.Max(c => c.X) + margin, roads.Max(c => c.Y) + margin));
        const int Closed = 1, Road = 2, OverNorthSouth = 4, OverEastWest = 8, Near = 16;
        var ground = new byte[map.Tiles];   // in an array, because every search asks for it all the time
        foreach (var c in roads) ground[map.Of(c)] = (byte)(Road | (Crosses(roads, c, 0) ? OverNorthSouth : Crosses(roads, c, 1) ? OverEastWest : 0));
        foreach (var c in closed.Concat(Stations.SelectMany(s => new[] { s.Plot, s.Front }))) if (map.Has(c)) ground[map.Of(c)] = Closed;
        var near = new Dictionary<Cell, (int place, int far)>();   // the track beside each platform, which others can only cross, and not right beside it
        foreach (var s in Stations)
            for (var far = -2; far <= 2; far++)
            {
                var c = s.Track + Cell.Ways[s.Along] * far;
                near[c] = (s.Place, Math.Abs(far));
                ground[map.Of(c)] |= Near;
            }
        var up = Enumerable.Repeat(-1, towns.Count).ToArray();     // the side on which the main line leaves for the place above. Everything else uses the other one.

        // The cheapest way for one line: along its own track, over new ground, and across others. An extra line also uses the main line's track where that's much shorter.
        List<Cell>? Find(int a, int b, int line, bool away)
        {
            int? Pass(Cell c, int came, int goes)
            {
                int on = ground[map.Of(c)];
                if ((came + 2) % 4 == goes || (on & Closed) != 0) return null;
                var straight = came == goes;
                if ((on & Near) != 0)
                {
                    var n = near[c];
                    if (n.place == a || n.place == b ? n.far == 0 || n.far == 1 && (!straight || came % 2 != Stations[n.place].Along % 2) : n.far < 2 || !straight || came % 2 == Stations[n.place].Along % 2) return null;
                }
                var road = (on & Road) != 0;
                if (road && !(straight && (on & (came % 2 == 0 ? OverNorthSouth : OverEastWest)) != 0)) return null;
                int joins = At(c), own = 0, pair = Pair((came + 2) % 4, goes);
                foreach (var p in One(joins)) if (_owners[(c, p)] == line) own |= p;
                var (others, turn) = (joins & ~own, straight ? 0 : 15);
                if ((own & pair) != 0) return 5;
                if (others == 0) return joins == 0 ? road ? 30 : 10 + turn : road ? null : 15 + turn;
                if (line == Extra && (others & pair) != 0) return 30;
                if (straight && !road && others == (came % 2 == 0 ? Tracks.EastWest : Tracks.NorthSouth) && (own & ~pair) == 0) return 20;
                return line == Extra && !road ? 50 : null;
            }
            var (from, to) = (Stations[a], Stations[b]);
            var ways = new[] { from.Along, (from.Along + 2) % 4 }.Where(w => away ? w == from.Along : line != Extra || w != up[a]);
            return map.Way(from.Track, ways, to.Track, Pass, w => w % 2 == to.Along % 2 && (w + 2) % 4 != up[b], 9);
        }

        Run? Join(int a, int b, int line)
        {
            stop.ThrowIfCancellationRequested();
            if (((line == Extra || !clear ? null : Find(a, b, line, true)) ?? Find(a, b, line, false)) is not { } way) { Missing++; return null; }
            _track.Lay(way);
            foreach (var (c, pair) in Tracks.Along(way)) _owners.TryAdd((c, pair), line);
            return new Run(Stations[a], Stations[b], way);
        }

        // The main line, from the top down. The nearest first, so that those further away can go along with them.
        var inside = Enumerable.Range(0, towns.Count).Where(n => parents[n] >= 0).ToLookup(n => parents[n]);
        var next = new Queue<int>(Enumerable.Range(0, towns.Count).Where(n => parents[n] < 0));
        while (next.TryDequeue(out var p))
        {
            var (places, runs) = (new List<int> { p }, new List<Run>());
            foreach (var n in inside[p].OrderBy(n => Far(Stations[n].Track, Stations[p].Track)).ThenBy(n => towns[n].Path, StringComparer.OrdinalIgnoreCase))
            {
                places.Add(n);
                next.Enqueue(n);
                if (Join(n, p, p) is not { } run) continue;
                up[n] = Tracks.Towards(run.Way[0], run.Way[1]);
                runs.Add(run);
            }
            if (places.Count > 1) lines.Add(new RailLine(places, [], runs));
        }
        // The extra ones: each place goes to the nearest that's on the line already. A train lives at every station but the top one.
        foreach (var (places, providers) in Shared(towns))
        {
            var (runs, on, left) = (new List<Run>(), new List<int> { places[0] }, places.Skip(1).ToList());
            while (left.Count > 0)
            {
                var (a, b) = left.SelectMany(a => on.Select(b => (a, b))).MinBy(l => (Far(Stations[l.a].Track, Stations[l.b].Track), towns[l.a].Path, towns[l.b].Path));
                if (Join(a, b, Extra) is { } run) runs.Add(parents[a] >= 0 ? run : new Run(run.To, run.Home, [.. run.Way.Reverse()]));
                on.Add(a);
                left.Remove(a);
            }
            lines.Add(new RailLine(places, providers, runs));
        }
        Note();
    }

    void Note()
    {
        foreach (var l in Lines)
            foreach (var c in l.Runs.SelectMany(r => r.Way).Distinct())
                if (_users.TryGetValue(c, out var all)) all.Add(l); else _users[c] = [l];
    }

    int At(Cell c) => _track.At(c);
    static IEnumerable<int> One(int joins) { for (var bit = 1; bit <= joins; bit <<= 1) if ((joins & bit) != 0) yield return bit; }
    static int Pair(int a, int b) => Tracks.Pair(a, b);

    // A straight piece of road that runs across this way.
    static bool Crosses(IReadOnlySet<Cell> roads, Cell c, int way) => roads.Contains(c + Cell.Ways[(way + 1) % 4]) && roads.Contains(c + Cell.Ways[(way + 3) % 4]) && !roads.Contains(c + Cell.Ways[way]) && !roads.Contains(c - Cell.Ways[way]);
}
