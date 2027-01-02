using System;
using System.Collections.Generic;
using System.Linq;

// Rails on the grid, for the railway and the trams alike: in each tile, which of its sides they join. A tile with more than one pair of sides has points, or
// two lines that cross. No Godot here.
sealed class Tracks
{
    // The pairs of sides, north first: a pair is a bit here.
    static readonly (int a, int b)[] Pairs = [(0, 2), (1, 3), (0, 3), (0, 1), (1, 2), (2, 3)];
    public static int Pair(int a, int b) => 1 << Array.FindIndex(Pairs, p => p == (Math.Min(a, b), Math.Max(a, b)));
    public const int NorthSouth = 1, EastWest = 2;

    readonly Dictionary<Cell, int> _joins = [];
    public IReadOnlyDictionary<Cell, int> Joins => _joins;
    public int At(Cell c) => _joins.GetValueOrDefault(c);

    // Lays rails along a way, whose ends run straight on.
    public void Lay(IReadOnlyList<Cell> way) { foreach (var (c, pair) in Along(way)) _joins[c] = At(c) | pair; }

    // The pair of sides that a way joins in each of its tiles. Where it turns back, none.
    public static IEnumerable<(Cell at, int pair)> Along(IReadOnlyList<Cell> way)
    {
        for (var n = 0; way.Count > 1 && n < way.Count; n++)
        {
            int back = n > 0 ? Towards(way[n], way[n - 1]) : (Towards(way[0], way[1]) + 2) % 4, on = n < way.Count - 1 ? Towards(way[n], way[n + 1]) : (back + 2) % 4;
            if (back != on) yield return (way[n], Pair(back, on));
        }
    }
    public static int Towards(Cell from, Cell to) => Array.IndexOf(Cell.Ways, to - from);

    // The models for a tile, which opens north and south when it's straight and north and west when it's a bend.
    public static IEnumerable<(int turn, bool bend)> Pieces(int joins)
    {
        for (var n = 0; n < Pairs.Length; n++) if ((joins & 1 << n) != 0) yield return n switch { 0 => (0, false), 1 => (1, false), 2 => (0, true), 3 => (1, true), 4 => (2, true), _ => (3, true) };
    }
}

// Finds ways over the grid for tracks, inside a rectangle. It keeps what it needs for that, because a big device has a hundred ways to find.
sealed class Finding
{
    readonly int _west, _north, _wide;
    readonly int[] _best, _seen;       // for a tile and the way it's entered
    readonly sbyte[] _before;          // the way that the tile before it was entered
    readonly PriorityQueue<(int at, int cost), (int cost, int at)> _queue = new();
    int _search;

    public Finding(Cell low, Cell high)
    {
        (_west, _north, _wide) = (low.X - 1, low.Y - 1, high.X - low.X + 3);
        Tiles = _wide * (high.Y - low.Y + 3);
        (_best, _seen, _before) = (new int[Tiles * 4], new int[Tiles * 4], new sbyte[Tiles * 4]);
    }

    public int Tiles { get; }
    public int Of(Cell c) => (c.Y - _north) * _wide + c.X - _west;   // its number, for lists of what's where
    public bool Has(Cell c) => c.X > _west && c.Y > _north && c.X < _west + _wide - 1 && Of(c) < Tiles - _wide;

    // The cheapest way from a tile to another, where pass says what it costs to go through a tile from one direction to another, or null where that can't be.
    // Both are directions of travel. It starts in one of these ways, and has to arrive in one of those. hurry is what a tile costs at least, or a bit more: then
    // the way isn't always the very cheapest, but it's found much sooner.
    public List<Cell>? Way(Cell start, IEnumerable<int> ways, Cell end, Func<Cell, int, int, int?> pass, Func<int, bool> arrives, int hurry)
    {
        _search++;
        _queue.Clear();
        void Reach(Cell c, int way, int cost, int before)
        {
            if (!Has(c)) return;
            var to = Of(c) * 4 + way;
            if (_seen[to] == _search && _best[to] <= cost) return;
            (_seen[to], _best[to], _before[to]) = (_search, cost, (sbyte)before);
            _queue.Enqueue((to, cost), (cost + (Math.Abs(c.X - end.X) + Math.Abs(c.Y - end.Y)) * hurry, to));
        }
        foreach (var w in ways) Reach(start + Cell.Ways[w], w, 0, -1);
        while (_queue.TryDequeue(out var s, out _))
        {
            if (s.cost > _best[s.at]) continue;
            var (c, came) = (new Cell(s.at / 4 % _wide + _west, s.at / 4 / _wide + _north), s.at % 4);
            if (c == end && arrives(came))
            {
                var way = new List<Cell>();
                for (var before = 0; before >= 0; came = before)
                {
                    way.Add(c);
                    before = _before[Of(c) * 4 + came];
                    c -= Cell.Ways[came];
                }
                way.Add(start);
                way.Reverse();
                return way;
            }
            for (var w = 0; w < 4; w++) if (pass(c, came, w) is { } cost) Reach(c + Cell.Ways[w], w, s.cost + cost, came);
        }
        return null;
    }
}

// A line to drive along, made from tiles: straight through them and round in the bends, as the rails lie.
sealed class Course
{
    readonly List<(double x, double y)> _points = [];
    readonly List<double> _far = [0];   // how far along each point is
    public double Length => _far[^1];

    // right is how far it keeps to the right of the middle, for two tracks side by side. from is the same for where it starts, when that's on another one.
    public Course(IReadOnlyList<Cell> way, double right = 0, double? from = null)
    {
        for (var n = 0; n < way.Count; n++)
        {
            Cell c = way[n], came = n > 0 ? c - way[n - 1] : way.Count > 1 ? way[1] - c : default, goes = n < way.Count - 1 ? way[n + 1] - c : came;
            if (came == goes)
            {
                var side = n == 0 ? from ?? right : right;
                Add(c.X - came.Y * side, c.Y + came.X * side);
                continue;
            }
            // A quarter of a circle round the corner that both sides share.
            double x = c.X + (goes.X - came.X) / 2.0, y = c.Y + (goes.Y - came.Y) / 2.0, far = goes == came.Turned() ? .5 - right : .5 + right;
            for (var k = 0; k <= 6; k++)
            {
                var turn = k / 6.0 * Math.PI / 2;
                Add(x - goes.X * far * Math.Cos(turn) + came.X * far * Math.Sin(turn), y - goes.Y * far * Math.Cos(turn) + came.Y * far * Math.Sin(turn));
            }
        }
    }

    // Straight from one point to the next.
    public Course(IEnumerable<(double x, double y)> points) { foreach (var (x, y) in points) Add(x, y); }

    void Add(double x, double y)
    {
        if (_points.Count > 0)
        {
            var far = Math.Sqrt((x - _points[^1].x) * (x - _points[^1].x) + (y - _points[^1].y) * (y - _points[^1].y));
            if (far < 1e-6) return;
            _far.Add(_far[^1] + far);
        }
        _points.Add((x, y));
    }

    // Before its start and after its end it goes straight on.
    public (double x, double y) At(double far)
    {
        if (_points.Count < 2) return _points[0];
        var n = Math.Clamp(_far.BinarySearch(far) is var found && found < 0 ? ~found : found, 1, _points.Count - 1);
        var u = (far - _far[n - 1]) / (_far[n] - _far[n - 1]);
        return (_points[n - 1].x + (_points[n].x - _points[n - 1].x) * u, _points[n - 1].y + (_points[n].y - _points[n - 1].y) * u);
    }

    // How far along the nearest of its points to a place is.
    public double Nearest(double x, double y) => _far[Enumerable.Range(0, _points.Count).MinBy(n => (_points[n].x - x) * (_points[n].x - x) + (_points[n].y - y) * (_points[n].y - y))];

    // A vehicle with its middle this far along. They all face south in their files, and turn clockwise from there. back is for one that looks the other way.
    public Piece On(int vehicle, double far, bool back = false, float up = 0)
    {
        const double reach = .15;
        var (behind, ahead) = (At(far - reach), At(far + reach));
        if (back) (behind, ahead) = (ahead, behind);
        double turn = Math.Atan2(behind.x - ahead.x, ahead.y - behind.y);
        var quarter = (int)Math.Round(turn / (Math.PI / 2));
        return new Piece(vehicle, (quarter + 4) % 4, (float)((behind.x + ahead.x) / 2), (float)((behind.y + ahead.y) / 2), (float)(turn - quarter * Math.PI / 2), up);
    }

    // Where something is after this long: it pulls out, goes at this speed and stops at the end.
    const double Off = 1.5;   // seconds to get up to speed, and to stop
    public static double Lasts(double length, double speed) => length > speed * Off ? length / speed + Off : 2 * Math.Sqrt(length * Off / speed);
    public static double Gone(double length, double speed, double time)
    {
        var lasts = Lasts(length, speed);
        if (time <= 0) return 0;
        if (time >= lasts) return length;
        if (time > lasts / 2) return length - Gone(length, speed, lasts - time);
        return time < Off ? speed / Off * time * time / 2 : speed * (time - Off / 2);
    }
}
