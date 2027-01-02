using System;
using System.Collections.Generic;
using System.Linq;

// A plot where taxis wait, and the road tile it faces.
sealed record Rank(Cell Plot, Cell Front);

// What the city itself has a building for (statements 23 to 27, 61 and 63). The order is the order in which a place gets them.
enum Duty { Water, Yard, Hospital, Police, Fire, Garbage }

// One of those: its plot, and the road tile it faces.
sealed record Service(Duty Duty, Settlement Place, Cell Plot, Cell Front);

// What's on the map besides roads and the buildings of classes: the ranks that the taxi tour (#86) leaves from, a board for each district, and the city's own
// services. The gates over the roads into a namespace are in Settlement. No Godot here. The same city always has them in the same places.
sealed class Sights
{
    // One in every place that can be read, and one in every district of a city, on the spare plot nearest the middle of it.
    public IReadOnlyList<Rank> Ranks { get; }
    // The road tile whose kerb the board stands on, in the middle of the district.
    public IReadOnlyDictionary<District, Cell> Boards { get; }

    // On spare plots nearest the centre: all of them in the biggest place, and all but the water tower in every other city and town that has room. A new class
    // needs a plot too: they take half of them at most outside the biggest place, and everywhere they leave one in each district that has two or more.
    public IReadOnlyList<Service> Services { get; }

    // The one that serves a place on the map, or null where the whole map has none.
    public Service? Nearest(Duty duty, Cell to) => Services.Where(s => s.Duty == duty).MinBy(s => (Far(s.Plot, (to.X, to.Y)), s.Plot));

    // The spare plots that nothing stands on but trees.
    public IReadOnlySet<Cell> Free => _free;
    readonly HashSet<Cell> _free;
    internal void Take(Cell plot) => _free.Remove(plot);   // for a class that's new

    public Sights(CityMap map)
    {
        var ranks = new List<Rank>();
        var boards = new Dictionary<District, Cell>();
        var taken = map.Settlements.SelectMany(s => s.Gates).ToHashSet();
        foreach (var s in map.Settlements)
        {
            foreach (var d in s.Districts.Where(d => d.Buildings.Count > 0))
            {
                var middle = Middle(d.Buildings.Select(b => b.At));
                var beside = d.Buildings.Select(b => b.At).Concat(d.Parks).SelectMany(p => Cell.Ways.Select(w => p + w)).Where(c => map.Roads.Contains(c) && !taken.Contains(c)).Distinct().ToList();
                // On a straight piece of road, if there's one: at a crossroads it would stand on the crossing.
                var at = beside.Count == 0 ? d.Buildings[0].Front : beside.OrderBy(c => map.Runs(c) == null).ThenBy(c => Far(c, middle)).ThenBy(c => c).First();
                boards[d] = at;
                taken.Add(at);
            }
            if (s.Town.Problem != null) continue;
            foreach (var parks in s.Kind == Kind.City ? s.Districts.Select(d => (d.Parks, middle: Middle(d.Buildings.Select(b => b.At)))) : [(s.Districts.SelectMany(d => d.Parks).ToList(), (s.Centre.X, s.Centre.Y))])
                if (parks.Parks.Count > 0)
                {
                    var plot = parks.Parks.OrderBy(c => Far(c, parks.middle)).ThenBy(c => c).First();
                    ranks.Add(new Rank(plot, Facing(plot)));
                }
        }
        (Ranks, Boards) = (ranks, boards);

        var services = new List<Service>();
        var used = ranks.Select(r => r.Plot).ToHashSet();
        var biggest = map.Settlements.Where(s => s.Town.Problem == null).MaxBy(s => s.Town.Classes.Count);
        foreach (var s in map.Settlements.Where(s => s.Town.Problem == null && (s == biggest || s.Kind != Kind.Village)))
        {
            var free = s.Districts.SelectMany(d => d.Parks).Where(c => !used.Contains(c)).OrderBy(c => Far(c, (s.Centre.X, s.Centre.Y))).ThenBy(c => c).ToList();
            var kept = s.Districts.Where(d => d.Parks.Count > 1).Select(d => free.FindLast(d.Parks.Contains)).ToHashSet();
            foreach (var (duty, plot) in Enum.GetValues<Duty>().Where(d => d != Duty.Water || s == biggest).Zip(free.Where(c => !kept.Contains(c)).Take(s == biggest ? free.Count : (free.Count + 1) / 2)))
            {
                services.Add(new Service(duty, s, plot, Facing(plot)));
                used.Add(plot);
            }
        }
        (Services, _free) = (services, Spare(map.Settlements, ranks, services));

        // Towards the viewer, where there's a street on that side.
        Cell Facing(Cell plot) => new[] { 2, 1, 3, 0 }.Select(w => plot + Cell.Ways[w]).First(map.Roads.Contains);
    }

    // As they were when a city was saved (#91), wherever this version would put them.
    public Sights(IReadOnlyList<Settlement> places, IReadOnlyList<Rank> ranks, IReadOnlyDictionary<District, Cell> boards, IReadOnlyList<Service> services) =>
        (Ranks, Boards, Services, _free) = (ranks, boards, services, Spare(places, ranks, services));

    static HashSet<Cell> Spare(IReadOnlyList<Settlement> places, IReadOnlyList<Rank> ranks, IReadOnlyList<Service> services)
    {
        var used = ranks.Select(r => r.Plot).Concat(services.Select(s => s.Plot)).ToHashSet();
        return places.SelectMany(s => s.Districts).SelectMany(d => d.Parks).Where(c => !used.Contains(c)).ToHashSet();
    }

    static (double x, double y) Middle(IEnumerable<Cell> cells) => cells.ToList() is { Count: > 0 } all ? (all.Average(c => c.X), all.Average(c => c.Y)) : (0, 0);
    static double Far(Cell c, (double x, double y) to) => (c.X - to.x) * (c.X - to.x) + (c.Y - to.y) * (c.Y - to.y);
}
