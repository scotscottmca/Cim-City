using System;
using System.Collections.Generic;
using System.Linq;

// A tram line: the CIM_* class that it starts at, every class in the same namespace that inherits from it and from no CIM_* class in between, and those of them
// that have a stop nearby. Legs are the ways it drives, one after another: it turns back where one ends.
sealed record TramLine(Settlement Place, string Ancestor, IReadOnlyList<Building> Family, IReadOnlyList<Building> Served, IReadOnlyList<Cell> Stops, IReadOnlyList<IReadOnlyList<Cell>> Legs);

// The trams (statement 37): one line for each of the biggest families of classes in a place, along the streets from the ancestor to its descendants. They follow
// from what the classes say they inherit from, which is read after the city is drawn: nothing else moves for them. No Godot here. The same classes on the same
// map always give the same lines.
sealed class Trams(CityMap map)
{
    public const int Least = 3, Most = 10, Reach = 2;   // descendants in a family, stops on a line, and tiles from a stop to a building it's for
    static int LinesIn(Kind kind) => kind switch { Kind.City => 5, Kind.Town => 3, _ => 1 };

    readonly List<TramLine> _lines = [];
    readonly Tracks _track = new();
    readonly Dictionary<Cell, List<TramLine>> _users = [];
    readonly Dictionary<Building, List<TramLine>> _of = [];
    readonly HashSet<Cell> _stops = [];
    public IReadOnlyList<TramLine> Lines => _lines;
    public IReadOnlyDictionary<Cell, int> Track => _track.Joins;
    public IReadOnlySet<Cell> Stops => _stops;
    public IReadOnlyList<TramLine> LinesAt(Cell c) => _users.TryGetValue(c, out var lines) ? lines : [];
    public IReadOnlyList<TramLine> LinesOf(Building b) => _of.TryGetValue(b, out var lines) ? lines : [];   // it starts there, or is in the family

    // The families of a namespace, the biggest first: each CIM_* class with the others that descend from it. A class belongs to the nearest CIM_* class above it.
    public static IReadOnlyList<(string ancestor, IReadOnlyList<string> family)> Families(IReadOnlyList<Fact> facts)
    {
        var parents = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var named = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // as the class itself spells it, and not those that inherit from it
        foreach (var f in facts) (parents[f.Class], named[f.Class]) = (f.Parent, f.Class);
        static bool Cim(string name) => name.StartsWith("CIM_", StringComparison.OrdinalIgnoreCase);
        string? Above(string name)
        {
            var up = parents[name];
            for (var n = 0; up != null && !Cim(up) && n < 50; n++) up = parents.GetValueOrDefault(up);
            return up;
        }
        return [.. parents.Keys.Where(n => !Cim(n)).Select(n => (n, above: Above(n))).Where(c => c.above != null && parents.ContainsKey(c.above)).GroupBy(c => named[c.above!], c => c.n)
            .Select(g => (g.Key, (IReadOnlyList<string>)[.. g.Order(StringComparer.OrdinalIgnoreCase)])).Where(f => f.Item2.Count >= Least).OrderByDescending(f => f.Item2.Count).ThenBy(f => f.Key, StringComparer.OrdinalIgnoreCase)];
    }

    // Lays the lines of one place, and returns them.
    public IReadOnlyList<TramLine> Add(Settlement place, IReadOnlyList<Fact> facts)
    {
        var homes = place.Districts.SelectMany(d => d.Buildings).ToDictionary(b => b.Class, StringComparer.OrdinalIgnoreCase);
        var streets = homes.Values.SelectMany(b => Cell.Ways.Select(w => b.At + w)).Where(map.Roads.Contains).ToHashSet();
        var made = new List<TramLine>();
        // Where a stop can be: on a straight piece, and where no sign stands.
        var taken = map.Sights.Boards.Values.Concat(place.Gates).Concat(_stops).ToHashSet();
        var straight = streets.Where(c => map.Runs(c) != null && !taken.Contains(c)).Order().ToList();
        foreach (var (ancestor, names) in Families(facts))
        {
            if (made.Count == LinesIn(place.Kind)) break;
            var family = names.Where(homes.ContainsKey).Select(n => homes[n]).ToList();
            if (family.Count < Least || straight.Count == 0 || !homes.TryGetValue(ancestor, out var first)) continue;
            if (Lay(place, ancestor, first, family, straight) is { } line) made.Add(line);
        }
        foreach (var l in made) Note(l, homes[l.Ancestor]);
        return made;
    }

    // A line as it lay before (#91), wherever this version would lay it.
    public void Put(TramLine line)
    {
        foreach (var l in line.Legs) _track.Lay(l);
        Note(line, line.Place.Districts.SelectMany(d => d.Buildings).FirstOrDefault(b => b.Class.Equals(line.Ancestor, StringComparison.OrdinalIgnoreCase)));
    }

    void Note(TramLine l, Building? first)
    {
        _lines.Add(l);
        _stops.UnionWith(l.Stops);
        foreach (var c in l.Legs.SelectMany(w => w).Distinct()) { if (_users.TryGetValue(c, out var all)) all.Add(l); else _users[c] = [l]; }
        foreach (var b in first == null ? l.Family : l.Family.Append(first)) { if (_of.TryGetValue(b, out var all)) all.Add(l); else _of[b] = [l]; }
    }

    static int Far(Cell a, Cell b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    TramLine? Lay(Settlement place, string ancestor, Building first, List<Building> family, List<Cell> straight)
    {
        var can = straight.ToHashSet();
        // It starts at the ancestor. Then a stop wherever it brings the most of the family that have none yet.
        var start = straight.MinBy(c => (Math.Abs(c.X - first.At.X) + Math.Abs(c.Y - first.At.Y), c));
        var (stops, served, left) = (new List<Cell>(), family.Where(b => Far(b.At, start) <= Reach).ToList(), family.Where(b => Far(b.At, start) > Reach).ToList());
        while (left.Count > 0 && stops.Count < Most - 1)
        {
            var at = left.SelectMany(b => Around(b.At)).GroupBy(c => c).MinBy(g => (-g.Count(), g.Key))?.Key;
            if (at is not { } stop) break;
            stops.Add(stop);
            served.AddRange(left.Where(b => Far(b.At, stop) <= Reach));
            left.RemoveAll(b => Far(b.At, stop) <= Reach);
        }
        if (stops.Count == 0) return null;   // they're all next door

        // From each stop to the nearest that's left, along the streets, and rather on than back.
        var bounds = straight.Concat(place.Gates).ToList();
        var find = new Finding(new(bounds.Min(c => c.X) - 1, bounds.Min(c => c.Y) - 1), new(bounds.Max(c => c.X) + 1, bounds.Max(c => c.Y) + 1));
        var (order, legs, leg, way) = (new List<Cell> { start }, new List<IReadOnlyList<Cell>>(), new List<Cell> { start }, -1);
        while (stops.Count > 0)
        {
            var (at, next) = (order[^1], stops.MinBy(c => (Math.Abs(c.X - order[^1].X) + Math.Abs(c.Y - order[^1].Y), c)));
            stops.Remove(next);
            var ways = Enumerable.Range(0, 4).Where(w => map.Roads.Contains(at + Cell.Ways[w]) && (way < 0 || w != (way + 2) % 4));
            if (find.Way(at, ways, next, Pass, _ => true, 8) is not { } found) continue;
            order.Add(next);
            for (var n = 1; n < found.Count; n++)
            {
                if (leg.Count > 1 && found[n] == leg[^2]) { legs.Add(leg); leg = [found[n - 1]]; }
                leg.Add(found[n]);
            }
            way = Tracks.Towards(found[^2], found[^1]);
        }
        if (order.Count < 2) return null;
        legs.Add(leg);
        foreach (var l in legs) _track.Lay(l);
        return new TramLine(place, ancestor, family, served, order, legs);

        IEnumerable<Cell> Around(Cell c)
        {
            for (var x = -Reach; x <= Reach; x++) for (var y = -Reach; y <= Reach; y++) if (can.Contains(c + new Cell(x, y))) yield return c + new Cell(x, y);
        }

        int? Pass(Cell c, int came, int goes)
        {
            if (!map.Roads.Contains(c + Cell.Ways[goes])) return null;
            if ((came + 2) % 4 == goes) return map.Runs(c) != null || Cell.Ways.Count(w => map.Roads.Contains(c + w)) == 1 ? 250 : null;   // not in the middle of a crossing
            return (_track.At(c) & Tracks.Pair((came + 2) % 4, goes)) != 0 ? 7 : came == goes ? 10 : 13;
        }
    }
}
