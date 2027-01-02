using System;
using System.Collections.Generic;
using System.Linq;

// A provider's station in a place: where its entrance stands, the buildings of the classes it answers for, and its line under them. Ways are the pieces of it, from
// the entrance outwards, each from one point to another by way of a third. Colour is its number in Metro.Colours.
sealed record MetroLine(Settlement Place, Provider Provider, Cell Street, int Side, IReadOnlyList<Building> Serves, IReadOnlyList<(int from, int to)> Ways, int Colour)
{
    // The entrance, and then each building.
    public (double x, double y) Point(int n) => n == 0 ? Metro.Over(Street, Side) : (Serves[n - 1].At.X, Serves[n - 1].At.Y);
}

// The metro under the streets (statement 35): a station for each WMI provider in a place, and a line from there to the building of every class that it answers
// for. It follows from what the classes say, which is read after the city is drawn: nothing else moves for it. No Godot here.
sealed class Metro(CityMap map)
{
    // Twelve that can be told apart on a dark ground, also by most people who see fewer colours: they differ in lightness too. Names are beside them anyway.
    public static readonly string[] Colours = ["#ff5a4f", "#4fb3ff", "#ffd23f", "#4fe08a", "#d98bff", "#ff9a3d", "#3fe0e0", "#ff8fc0", "#b6e04f", "#9fb0ff", "#e8c9a0", "#ffffff"];

    readonly List<MetroLine> _lines = [];
    readonly Dictionary<Building, MetroLine> _of = [];
    readonly HashSet<Cell> _taken = [.. map.Sights.Boards.Values, .. map.Settlements.SelectMany(s => s.Gates)];
    public IReadOnlyList<MetroLine> Lines => _lines;
    public MetroLine? Of(Building b) => _of.GetValueOrDefault(b);

    // An entrance stands on the pavement at a side of the street.
    public static (double x, double y) Over(Cell street, int side) => (street.X + Cell.Ways[side].X * .41, street.Y + Cell.Ways[side].Y * .41);

    // The stations and lines of one place. tramStops are where something stands already.
    public IReadOnlyList<MetroLine> Add(Settlement place, IReadOnlyList<Fact> facts, IReadOnlySet<Cell>? tramStops = null)
    {
        var homes = place.Districts.SelectMany(d => d.Buildings).ToDictionary(b => b.Class, StringComparer.OrdinalIgnoreCase);
        var known = place.Town.Providers.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var streets = homes.Values.SelectMany(b => Cell.Ways.Select(w => b.At + w)).Where(c => map.Runs(c) != null).ToHashSet();
        streets.ExceptWith(_taken);
        if (tramStops != null) streets.ExceptWith(tramStops);
        var made = new List<MetroLine>();
        foreach (var g in facts.Where(f => f.Provider is { Length: > 0 } && homes.ContainsKey(f.Class)).GroupBy(f => f.Provider!, StringComparer.OrdinalIgnoreCase)
            .Select(g => (provider: known.GetValueOrDefault(g.Key) ?? new Provider(g.Select(f => f.Provider!).Min(StringComparer.Ordinal)!), serves: g.Select(f => homes[f.Class]).Distinct().OrderBy(b => b.At).ToList()))
            .OrderByDescending(g => g.serves.Count).ThenBy(g => g.provider.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (streets.Count == 0) break;
            double x = g.serves.Average(b => b.At.X), y = g.serves.Average(b => b.At.Y);
            var street = streets.MinBy(c => ((c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y), c));
            streets.Remove(street);
            _taken.Add(street);
            // Towards the viewer, so that no building hides it.
            var line = new MetroLine(place, g.provider, street, map.Runs(street) == 0 ? 3 : 0, g.serves, [], made.Count % Colours.Length);
            line = line with { Ways = Joined([.. Enumerable.Range(0, g.serves.Count + 1).Select(line.Point)]) };
            made.Add(line);
            Put(line);
        }
        return made;
    }

    // Also for a line as it was before (#91).
    public void Put(MetroLine line)
    {
        _lines.Add(line);
        foreach (var b in line.Serves) _of[b] = line;
    }

    // The shortest line that reaches every point, from the first one outwards.
    static List<(int from, int to)> Joined((double x, double y)[] at)
    {
        var (ways, near, from) = (new List<(int, int)>(), new double[at.Length], new int[at.Length]);
        Array.Fill(near, double.MaxValue);
        near[0] = -1;
        for (int last = 0, n = 1; n < at.Length; n++)
        {
            var next = -1;
            for (var k = 1; k < at.Length; k++)
            {
                if (near[k] < 0) continue;
                double x = Math.Abs(at[k].x - at[last].x), y = Math.Abs(at[k].y - at[last].y), far = Math.Max(x, y) + Math.Min(x, y) * .41;
                if (far < near[k]) (near[k], from[k]) = (far, last);
                if (next < 0 || near[k] < near[next]) next = k;
            }
            ways.Add((from[next], next));
            near[next] = -1;
            last = next;
        }
        return ways;
    }

    // A piece of a line: on the slant first and then straight, as on a metro map.
    public static (double x, double y)[] Bent((double x, double y) a, (double x, double y) b)
    {
        double x = b.x - a.x, y = b.y - a.y, slant = Math.Min(Math.Abs(x), Math.Abs(y));
        return slant < .05 || Math.Abs(Math.Abs(x) - Math.Abs(y)) < .05 ? [a, b] : [a, (a.x + Math.Sign(x) * slant, a.y + Math.Sign(y) * slant), b];
    }

    // From the entrance to the end of the line that's furthest away: a train goes there and back.
    public static Course Longest(MetroLine line)
    {
        var (from, far) = (new Dictionary<int, int>(), new Dictionary<int, double> { [0] = 0 });
        foreach (var (a, b) in line.Ways)
        {
            var (p, q) = (line.Point(a), line.Point(b));
            (from[b], far[b]) = (a, far[a] + Math.Sqrt((p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y)));
        }
        var way = new List<int> { far.MaxBy(f => (f.Value, f.Key)).Key };
        while (way[^1] != 0) way.Add(from[way[^1]]);
        way.Reverse();
        return new Course(way.Zip(way.Skip(1)).SelectMany(w => Bent(line.Point(w.First), line.Point(w.Second))));
    }

    // The line under a place, or null: the nearest that's close enough.
    public static MetroLine? Under(IEnumerable<MetroLine> lines, double x, double y, double close)
    {
        var (best, near) = ((MetroLine?)null, close);
        foreach (var l in lines)
            foreach (var (a, b) in l.Ways)
            {
                var bent = Bent(l.Point(a), l.Point(b));
                for (var n = 1; n < bent.Length; n++)
                    if (Far(bent[n - 1], bent[n], x, y) is var far && far < near) (best, near) = (l, far);
            }
        return best;
    }
    static double Far((double x, double y) a, (double x, double y) b, double x, double y)
    {
        double dx = b.x - a.x, dy = b.y - a.y, u = Math.Clamp(((x - a.x) * dx + (y - a.y) * dy) / Math.Max(dx * dx + dy * dy, 1e-9), 0, 1);
        return Math.Sqrt(Math.Pow(a.x + dx * u - x, 2) + Math.Pow(a.y + dy * u - y, 2));
    }
}
