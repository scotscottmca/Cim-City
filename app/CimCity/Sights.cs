using System;
using System.Collections.Generic;
using System.Linq;

// A plot where taxis wait, and the road tile it faces.
sealed record Rank(Cell Plot, Cell Front);

// What the taxi tour (#86) needs on the map besides roads and buildings: the ranks it leaves from, and a board for each district. The gates over the
// roads into a namespace are in Settlement. No Godot here. The same city always has them in the same places.
sealed class Sights
{
    // One in every place that can be read, and one in every district of a city, on the spare plot nearest the middle of it.
    public IReadOnlyList<Rank> Ranks { get; }
    // The road tile whose kerb the board stands on, in the middle of the district.
    public IReadOnlyDictionary<District, Cell> Boards { get; }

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
                    // Towards the viewer, where there's a street on that side.
                    ranks.Add(new Rank(plot, new[] { 2, 1, 3, 0 }.Select(w => plot + Cell.Ways[w]).First(map.Roads.Contains)));
                }
        }
        (Ranks, Boards) = (ranks, boards);
    }

    static (double x, double y) Middle(IEnumerable<Cell> cells) => cells.ToList() is { Count: > 0 } all ? (all.Average(c => c.X), all.Average(c => c.Y)) : (0, 0);
    static double Far(Cell c, (double x, double y) to) => (c.X - to.x) * (c.X - to.x) + (c.Y - to.y) * (c.Y - to.y);
}
