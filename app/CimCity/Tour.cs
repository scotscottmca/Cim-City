using System;
using System.Collections.Generic;
using System.Linq;

enum StopAt { Root, Namespace, District, Class }

// Where the taxi stands, on or just before this road tile, and from when to when, in seconds.
sealed record Stop(StopAt Kind, Cell At, double From, double To);

// One moment of the tour: the taxi, what's in the middle of the view and how wide that is, and the stop whose sign is up, or -1.
readonly record struct Shot(Piece Taxi, float X, float Y, float Wide, int Stop);

// The taxi tour (#86, statements 31 to 33): from the rank nearest the camera along the roads to root, the namespace, the district and the class. The whole
// ride is worked out at the start, so it takes as long as it says, however slowly the city is drawn. No Godot here.
sealed class Tour
{
    public const double Longest = 25;     // seconds, for any class on any device
    public const double Pick = 1.2;       // the view goes to the rank before the taxi leaves
    const double Stand = 2, End = .8;     // at a stop, and in front of the class
    const double Speed = 3, Off = .8;     // tiles a second, where it isn't far, and the seconds that pulling out and stopping take
    static readonly double[] Most = [5.6, 5.6, 3.4, 2.4];   // seconds for the way to each stop. All of it together is the longest tour
    const float Near = 9, Highest = 100;  // how wide the view is at a stop, and at most where the taxi is fastest
    const float Lane = .17f;              // right of the middle of the road, as the crews' trucks
    const double Before = .35;            // it stops this far before a gate, and not under it
    const double Fine = .05;

    public Rank Rank { get; }
    public IReadOnlyList<Stop> Stops { get; }
    public double Length => Stops[^1].To;

    readonly (float x, float y, float wide) _from;
    readonly Building _to;
    readonly List<(double x, double y)> _points;
    readonly List<double> _far = [0];     // how far along each point is
    readonly double[] _at;                // how far along each stop is
    readonly Piece _waiting;

    // from is where the user looks now. still is for where Windows is set to show no animations: then it's one stop after another. Null when there's no way.
    public static Tour? Plan(CityMap map, (float x, float y, float wide) from, Building to, bool still)
    {
        var town = map.Settlements.FirstOrDefault(s => s.Districts.Any(d => d.Buildings.Contains(to)));
        var rank = map.Sights.Ranks.MinBy(r => (Math.Pow(r.Plot.X - from.x, 2) + Math.Pow(r.Plot.Y - from.y, 2), r.Plot));
        if (town == null || rank == null) return null;
        var district = town.Districts.First(d => d.Buildings.Contains(to));
        var stops = new List<(StopAt kind, IReadOnlyCollection<Cell> at)>();
        if (map.Settlements.FirstOrDefault(s => s.Town.Path.Equals("root", StringComparison.OrdinalIgnoreCase)) is { } root)
        {
            stops.Add((StopAt.Root, Into(map, root)));
            if (town != root) stops.Add((StopAt.Namespace, Into(map, town)));   // in root itself it's the same place
        }
        else stops.Add((StopAt.Namespace, Into(map, town)));
        stops.Add((StopAt.District, [map.Sights.Boards[district]]));
        stops.Add((StopAt.Class, [to.Front]));

        var way = new List<Cell> { rank.Front };
        var reached = new List<(StopAt kind, int tile)>();
        foreach (var (kind, at) in stops)
        {
            if (Way(map, way[^1], at) is not { } next) return null;
            way.AddRange(next.Skip(1));
            reached.Add((kind, way.Count - 1));
        }
        return new Tour(rank, way, reached, from, to, still);
    }

    // The gates of a place, or the road in the middle of the only one there is.
    static IReadOnlyCollection<Cell> Into(CityMap map, Settlement s) => s.Gates.Count > 0 ? s.Gates : [map.Roads.MinBy(r => (Math.Abs(r.X - s.Centre.X) + Math.Abs(r.Y - s.Centre.Y), r))];

    // The shortest way along the roads to the nearest of these.
    static List<Cell>? Way(CityMap map, Cell from, IReadOnlyCollection<Cell> to)
    {
        var before = new Dictionary<Cell, Cell> { [from] = from };
        var next = new Queue<Cell>([from]);
        while (next.TryDequeue(out var c))
        {
            if (to.Contains(c))
            {
                var way = new List<Cell> { c };
                while (way[^1] != from) way.Add(before[way[^1]]);
                way.Reverse();
                return way;
            }
            foreach (var w in Cell.Ways) if (map.Roads.Contains(c + w) && before.TryAdd(c + w, c)) next.Enqueue(c + w);
        }
        return null;
    }

    Tour(Rank rank, List<Cell> way, List<(StopAt kind, int tile)> stops, (float, float, float) from, Building to, bool still)
    {
        (Rank, _from, _to, _waiting) = (rank, from, to, Scenery.Rank(rank).Last());
        (_points, var tiles) = Drive(rank, _waiting, way);
        for (var n = 1; n < _points.Count; n++) _far.Add(_far[^1] + Far(_points[n - 1], _points[n]));
        _at = new double[stops.Count];
        var plan = new List<Stop>();
        double at = 0, time = still ? 0 : Pick;
        for (var n = 0; n < stops.Count; n++)
        {
            var (kind, tile) = stops[n];
            _at[n] = Math.Max(at, _far[tiles[tile]] - (kind is StopAt.Root or StopAt.Namespace ? Before : 0));
            var far = _at[n] - at;
            var most = Most[kind == StopAt.Class ? 3 : kind == StopAt.District ? 2 : 0];
            if (!still && (far > .01 || kind == StopAt.Class)) time += Math.Min(most, Off + far / Speed);
            plan.Add(new Stop(kind, way[tile], time, time += kind == StopAt.Class ? End : Stand));
            at = _at[n];
        }
        Stops = plan;
    }

    // The way as points to drive over: off the rank, then in the right-hand lane, with the corners rounded. And which of them belongs to each tile.
    static (List<(double x, double y)> points, int[] tiles) Drive(Rank rank, Piece taxi, List<Cell> way)
    {
        var raw = new List<(double x, double y, int tile)>();
        // Out of the rank the way it faces, over the pavement in front.
        Cell out_ = rank.Front - rank.Plot, ahead = out_.Turned() * -1;
        raw.Add((taxi.X, taxi.Y, -1));
        raw.Add((taxi.X + ahead.X * .13, taxi.Y + ahead.Y * .13, -1));
        var first = way.Count > 1 ? way[1] - way[0] : ahead;
        if (first != ahead) raw.Add((rank.Plot.X + ahead.X * .36 + out_.X * .7, rank.Plot.Y + ahead.Y * .36 + out_.Y * .7, -1));
        for (var n = 0; n < way.Count; n++)
        {
            Cell c = way[n], came = n > 0 ? c - way[n - 1] : first, goes = n < way.Count - 1 ? way[n + 1] - c : came, right = came.Turned();
            if (n == 0)
            {
                // Where it joins its lane: before the end of the tile, but not behind itself.
                var on = first == ahead ? .45 : first == ahead * -1 ? 0 : .3;
                raw.Add((c.X + right.X * Lane + first.X * on, c.Y + right.Y * Lane + first.Y * on, n));
            }
            else if (goes == came * -1)   // it turns round
            {
                raw.Add((c.X + right.X * Lane + came.X * .12, c.Y + right.Y * Lane + came.Y * .12, n));
                raw.Add((c.X - right.X * Lane + came.X * .12, c.Y - right.Y * Lane + came.Y * .12, -1));
            }
            else
            {
                var side = goes == came ? right : right + goes.Turned();
                raw.Add((c.X + side.X * Lane, c.Y + side.Y * Lane, n));
            }
        }
        var points = new List<(double x, double y)> { (raw[0].x, raw[0].y) };
        var tiles = new int[way.Count];
        for (var n = 1; n < raw.Count; n++)
        {
            var (x, y, tile) = raw[n];
            if (n < raw.Count - 1)
            {
                (double x, double y) a = (raw[n - 1].x - x, raw[n - 1].y - y), b = (raw[n + 1].x - x, raw[n + 1].y - y);
                double la = Math.Sqrt(a.x * a.x + a.y * a.y), lb = Math.Sqrt(b.x * b.x + b.y * b.y);
                if (la > 1e-6 && lb > 1e-6 && Math.Abs(a.x * b.y - a.y * b.x) / (la * lb) > .01)
                {
                    var cut = Math.Min(.3, Math.Min(la, lb) * .49);
                    a = (a.x / la * cut, a.y / la * cut);
                    b = (b.x / lb * cut, b.y / lb * cut);
                    const int steps = 8;
                    for (var k = 0; k <= steps; k++)
                    {
                        double u = k / (double)steps, p = (1 - u) * (1 - u), q = u * u;
                        points.Add((x + a.x * p + b.x * q, y + a.y * p + b.y * q));
                        if (k == steps / 2 && tile >= 0) tiles[tile] = points.Count - 1;
                    }
                    continue;
                }
            }
            points.Add((x, y));
            if (tile >= 0) tiles[tile] = points.Count - 1;
        }
        return (points, tiles);
    }

    static double Far((double x, double y) a, (double x, double y) b) => Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));

    (double x, double y) Place(double far)
    {
        far = Math.Clamp(far, 0, _far[^1]);
        var n = _far.BinarySearch(far);
        if (n >= 0) return _points[n];
        n = ~n;
        var u = (far - _far[n - 1]) / (_far[n] - _far[n - 1]);
        return (_points[n - 1].x + (_points[n].x - _points[n - 1].x) * u, _points[n - 1].y + (_points[n].y - _points[n - 1].y) * u);
    }

    Piece Taxi(double far)
    {
        if (far <= 0) return _waiting;
        var (at, back, on) = (Place(far), Place(far - .06), Place(far + .06));
        // It faces south in its file, and turns clockwise from there.
        var turn = Math.Atan2(back.x - on.x, on.y - back.y);
        var quarter = (int)Math.Round(turn / (Math.PI / 2));
        return _waiting with { Turn = (quarter + 4) % 4, Round = (float)(turn - quarter * Math.PI / 2), X = (float)at.x, Y = (float)at.y, Up = OnPlot(at) ? _waiting.Up : 0 };
    }

    bool OnPlot((double x, double y) at) => Math.Max(Math.Abs(at.x - Rank.Plot.X), Math.Abs(at.y - Rank.Plot.Y)) < .62;   // and on the pavement in front of it

    // Every place it drives over, close together: for the tests.
    public IEnumerable<Piece> Track => Enumerable.Range(0, (int)(_far[^1] / Fine) + 1).Select(n => Taxi(n * Fine));

    static double Ease(double x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
    static float Between(float a, float b, double u) => a * MathF.Pow(b / a, (float)u);   // for how wide the view is

    public Shot At(double time)
    {
        time = Math.Clamp(time, 0, Length);
        var n = 0;
        while (n < Stops.Count - 1 && time >= Stops[n].To) n++;
        double left = n > 0 ? Stops[n - 1].To : Stops[0].From > 0 ? Pick : 0, start = n > 0 ? _at[n - 1] : 0;
        if (n == 0 && time < left)
        {
            var u = Ease(time / Pick);
            return new Shot(_waiting, (float)(_from.x + (_waiting.X - _from.x) * u), (float)(_from.y + (_waiting.Y - _from.y) * u), Between(_from.wide, Near, u), -1);
        }
        if (time >= Stops[n].From) return Seen(n, _at[n], Near, 1, n);
        {
            // Slowly out and slowly in, and as fast as it has to be between, from higher up.
            double u = (time - left) / (Stops[n].From - left), far = _at[n] - start, mean = far / (Stops[n].From - left);
            var high = Math.Clamp((float)(mean * 1.3), Near, Highest);
            return Seen(n, start + far * u * u * u * (u * (u * 6 - 15) + 10), Between(Near, high, 4 * u * (1 - u)), Ease(u * 2 - 1), u < .5 ? n - 1 : n);
        }
    }

    // The view keeps to the middle of the stretch of road round the taxi, so that it doesn't jerk round every corner. At the end it's at the building.
    Shot Seen(int leg, double far, float wide, double arrived, int stop)
    {
        double x = 0, y = 0, reach = (wide - Near) * .15;
        const int each = 6;
        for (var k = -each; k <= each; k++) { var p = Place(far + reach * k / each); (x, y) = (x + p.x, y + p.y); }
        (x, y) = (x / (each * 2 + 1), y / (each * 2 + 1));
        if (Stops[leg].Kind == StopAt.Class) (x, y) = (x + (_to.At.X - x) * arrived, y + (_to.At.Y - y) * arrived);
        return new Shot(Taxi(far), (float)x, (float)y, wide, stop);
    }
}
