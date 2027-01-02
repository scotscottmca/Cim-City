using System;
using System.Collections.Generic;
using System.Linq;

// How anything drives on the roads: the way along them, in the right-hand lane, and where it is after a while. No Godot here.
static class Lanes
{
    public const float Lane = .17f;   // right of the middle of the road

    // The shortest way along the roads, with both ends in it, or null when there's none.
    public static List<Cell>? Way(CityMap map, Cell start, Cell end)
    {
        var from = new Dictionary<Cell, Cell> { [end] = end };
        var next = new Queue<Cell>([end]);
        while (next.TryDequeue(out var c) && c != start)
            foreach (var w in Cell.Ways)
                if (map.Roads.Contains(c + w) && from.TryAdd(c + w, c)) next.Enqueue(c + w);
        if (!from.ContainsKey(start)) return null;
        var way = new List<Cell> { start };
        while (way[^1] != end) way.Add(from[way[^1]]);
        return way;
    }

    // The road tile nearest to a place.
    public static Cell Nearest(CityMap map, Cell to) => map.Roads.Contains(to) ? to : map.Roads.MinBy(r => (Math.Abs(r.X - to.X) + Math.Abs(r.Y - to.Y), r));

    // The same way in the right-hand lane.
    public static List<(float x, float y)> Drive(List<Cell> way)
    {
        var points = new List<(float x, float y)>();
        for (var n = 0; n < way.Count; n++)
        {
            Cell at = way[n], side = new(0, 0);
            if (n > 0) side = (at - way[n - 1]).Turned();
            if (n < way.Count - 1 && (way[n + 1] - at).Turned() is var next && next != side) side += next;
            points.Add((at.X + side.X * Lane, at.Y + side.Y * Lane));
        }
        return points;
    }

    // Beside the road in front of a building, where a vehicle stands while its crew is at work there.
    public static (float x, float y) Parked(Cell front, Cell plot) => (front.X + (plot.X - front.X) * .2f, front.Y + (plot.Y - front.Y) * .2f);

    public static double Length(List<(float x, float y)> way) => way.Zip(way.Skip(1), Far).Sum();
    static double Far((float x, float y) a, (float x, float y) b) => Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));

    // A vehicle this far along. They all face south in their files.
    public static Piece On(int vehicle, List<(float x, float y)> way, double far)
    {
        var (n, turn) = (0, 0);
        for (; n < way.Count - 1; n++)
        {
            float x = way[n + 1].x - way[n].x, y = way[n + 1].y - way[n].y;
            turn = Math.Abs(x) > Math.Abs(y) ? x > 0 ? 3 : 1 : y > 0 ? 0 : 2;
            var length = Far(way[n], way[n + 1]);
            if (far < length) return new Piece(vehicle, turn, way[n].x + x * (float)(far / length), way[n].y + y * (float)(far / length));
            far -= length;
        }
        return new Piece(vehicle, turn, way[n].x, way[n].y);
    }
}
