using System;
using System.Collections.Generic;
using System.Linq;

// Cars that go from one building to another and back, so many a second in all. Goods go by truck.
readonly record struct Flow(Building From, Building To, double Rate, bool Goods = false);

enum Signal { Red, Amber, Green }

// The lamp that's lit at the head of a traffic light: where it is, in tiles.
readonly record struct Lamp(Signal Signal, float X, float Y, float Up);

// The cars on the roads (statements 21 and 22): they keep their distance, give way, stop at red lights and go at a pace a person can watch. Only what's near the
// view is there. It goes in steps of a fixed length, so the same flows and the same view always give the same cars. No Godot here.
sealed class Traffic(CityMap map, ulong seed = 3)
{
    public const int Most = 150;
    public const double Speed = 2, Step = .05;                    // tiles a second, and seconds
    public const double Go = 6, Amber = 1, Clear = 1, Cycle = 2 * (Go + Amber + Clear);   // how long a light is green, and then amber, and then red on all sides
    const double Turning = 1.4, Gains = 3, Brakes = 6, Gap = .07, Ahead = .35, Patience = 60, Out = .4;
    const float Kerb = .2f, Ease = .16f;                         // from the lane to the kerb, and how much of a corner is cut

    // A way from one building to another, and where on it a car can stand at the kerb.
    sealed class Route(CityMap map, List<Cell> cells)
    {
        public readonly List<Cell> Cells = cells;
        public readonly List<(float x, float y)> Points = Halves(cells);
        public readonly bool[] Crossing = [.. cells.Select(c => Ways(map, c) > 2)];
        public Cell Heading(int n) => n < Cells.Count - 1 ? Cells[n + 1] - Cells[n] : Cells[n] - Cells[n - 1];
        public Cell From(int n) => n > 0 ? Cells[n] - Cells[n - 1] : Heading(0);
        public bool Turns(int n) => From(n) != Heading(n);
        // The first and the last few tiles, where they're straight.
        public readonly int[] Starts = [.. Enumerable.Range(0, Math.Min(3, cells.Count - 1)).TakeWhile(n => n == 0 || Ways(map, cells[n]) == 2).Where(n => map.Runs(cells[n]) != null)];
        public readonly int[] Ends = [.. Enumerable.Range(0, Math.Min(3, cells.Count - 1)).TakeWhile(n => n == 0 || Ways(map, cells[^(n + 1)]) == 2).Select(n => cells.Count - 1 - n).Where(n => map.Runs(cells[n]) != null)];
    }

    internal sealed class Car
    {
        internal object Way = null!;
        public int Model, Start = -1, End;      // Start: it pulled out from the kerb there. End: where it stops
        public double S, Before, V, Waited, Rests, Half;   // S: how many tiles along its way. Half: of its length
        public bool AtKerb, Parked, Leaving, Turned;   // out of the lane, there for good, gone with the next step, and it has looked for room at the kerb
        public bool Kerb;                        // that kerb is its own
        internal readonly List<int> Holds = [];  // the crossings it may be on
    }

    readonly Dice _dice = new(seed);
    readonly Dictionary<(Building, Building), Route?> _ways = [];
    readonly List<Car> _cars = [];
    readonly Dictionary<(Cell, Cell), List<Car>> _lanes = [];        // who is between two tiles
    readonly Dictionary<Cell, List<(Car car, Cell from, Cell to)>> _held = [];
    readonly HashSet<(Cell, Cell)> _kerbs = [];                      // the tile, and which way the cars there face
    HashSet<(Cell, Cell)> _shut = [];
    readonly List<(Route way, double rate, bool goods, List<(int a, int b)> parts)> _streams = [];
    (float x, float y, float half) _view, _filled;
    IReadOnlyList<Flow> _flows = [];
    bool _stale, _unknown;   // the flows or the view are new, and there can be ways that haven't been worked out
    double _left, _stood;

    public double Now { get; private set; }

    // Nothing moves when Windows is set to show no animations: the cars stand still in the streets, as many as there would be, and are put there anew every half a minute.
    public bool Still { get; init; }

    // The halves of the road that are closed while a crew works there: the tile, and the plot on that side.
    public Func<IEnumerable<(Cell front, Cell plot)>> Shut { get; init; } = () => [];

    public IReadOnlyList<Flow> Flows { set { _flows = value; _stale = _unknown = true; } }

    internal IReadOnlyList<Car> Cars => _cars;
    internal (float x, float y) Where(Car c) => Place(c, c.S);

    // Where the user looks, and how many tiles there are from one side of the view to the other.
    public void Look(float x, float y, float wide)
    {
        var half = Math.Min(wide * .8f + 4, 70);
        if (Math.Abs(x - _view.x) < 2 && Math.Abs(y - _view.y) < 2 && Math.Abs(half - _view.half) < 2) return;
        _view = (x, y, half);
        _stale = true;
    }

    static bool Near((float x, float y, float half) view, Cell c, float more = 0) => Math.Abs(c.X - view.x) <= view.half + more && Math.Abs(c.Y - view.y) <= view.half + more;

    // ---------- lights ----------

    static int Ways(CityMap map, Cell c) => Cell.Ways.Count(w => map.Roads.Contains(c + w));
    public static bool HasLights(CityMap map, Cell c) => map.Roads.Contains(c) && Ways(map, c) == 4;

    // What a car sees that drives this way onto a crossroads. Two crossroads next to each other change together, so that nobody has to wait between them.
    public Signal LightAt(Cell c, Cell heading) => LightAt(c, heading, Now);
    readonly Dictionary<Cell, double> _offsets = [];
    Signal LightAt(Cell c, Cell heading, double now)
    {
        if (!_offsets.TryGetValue(c, out var offset))
        {
            var first = c;
            while (HasLights(map, first + Cell.Ways[0]) || HasLights(map, first + Cell.Ways[3])) first += HasLights(map, first + Cell.Ways[0]) ? Cell.Ways[0] : Cell.Ways[3];
            _offsets[c] = offset = Dice.Seed(5, first.ToString()) % 160 / 10.0;
        }
        var t = (now + offset + (heading.X == 0 ? 0 : Cycle / 2)) % Cycle;
        return t < Go ? Signal.Green : t < Go + Amber ? Signal.Amber : Signal.Red;
    }

    public IEnumerable<(Cell at, Cell heading, Signal light)> Lights
    {
        get
        {
            if (_crossroads == null) _crossroads = [.. map.Roads.Where(c => Ways(map, c) == 4).Order()];
            foreach (var c in _crossroads) if (Near(_view, c)) foreach (var w in Cell.Ways) yield return (c, w, LightAt(c, w));
        }
    }
    List<Cell>? _crossroads;

    // ---------- the cars ----------

    public void Advance(double seconds)
    {
        if (Still)
        {
            while (Prepare()) { }
            if ((_stood -= seconds) > 0 && _filled == _view && (_cars.Count > 0 || _streams.Count == 0)) return;
            _stood = 30;
            Empty();
            Fill(default);
            _filled = _view;
            return;
        }
        for (_left = Math.Min(_left + seconds, 1); _left > Step - 1e-9; _left -= Step) { Prepare(); Next(); }
    }

    // What the flows come to on the roads in view. One way is worked out at a time, because on a big map that takes a few milliseconds. True when there can be more.
    bool Prepare()
    {
        var looked = false;
        if (_unknown) foreach (var f in _flows)
            foreach (var pair in new[] { (f.From, f.To), (f.To, f.From) })
            {
                if (_ways.ContainsKey(pair) || looked) continue;
                _ways[pair] = Way(pair.Item1, pair.Item2);
                looked = _stale = true;
            }
        _unknown = looked;
        if (!_stale) return false;
        _stale = false;
        _streams.Clear();
        var cars = 0.0;
        foreach (var f in _flows)
            foreach (var pair in new[] { (f.From, f.To), (f.To, f.From) })
            {
                if (_ways.GetValueOrDefault(pair) is not { } way) continue;
                var parts = new List<(int a, int b)>();
                for (var n = 0; n < way.Cells.Count; n++)
                {
                    if (!Near(_view, way.Cells[n])) continue;
                    if (parts.Count > 0 && parts[^1].b == n - 1) parts[^1] = (parts[^1].a, n); else parts.Add((n, n));
                }
                if (parts.Count == 0) continue;
                _streams.Add((way, f.Rate / 2, f.Goods, parts));
                cars += f.Rate / 2 / Speed * parts.Sum(p => p.b - p.a + 1);
            }
        // Too many for the view: all of them less, so that the busiest stays the busiest.
        if (cars > Most) for (var n = 0; n < _streams.Count; n++) _streams[n] = _streams[n] with { rate = _streams[n].rate * Most / cars };
        if (!Still && _filled != _view) { var before = _filled; _filled = _view; Fill(before); }
        return looked;
    }

    // Without the crossings at its ends: nobody can stop there.
    Route? Way(Building from, Building to)
    {
        if (from == to || Lanes.Way(map, from.Front, to.Front) is not { } cells) return null;
        while (cells.Count > 0 && Ways(map, cells[0]) > 2) cells.RemoveAt(0);
        while (cells.Count > 0 && Ways(map, cells[^1]) > 2) cells.RemoveAt(cells.Count - 1);
        return cells.Count < 3 ? null : new Route(map, cells);
    }

    // The roads that have just come into view have their cars already.
    void Fill((float x, float y, float half) before)
    {
        Index();
        foreach (var (way, rate, goods, parts) in _streams)
            foreach (var (a, b) in parts)
                for (var n = Math.Max(a, 1); n <= b && n < way.Cells.Count - 1; n++)
                    if (!Near(before, way.Cells[n]) && !way.Crossing[n] && _dice.Share() < rate / Speed * 1.3) Enter(way, n, goods);
    }

    // A car that's on its way already.
    void Enter(Route way, int n, bool goods)
    {
        if (_cars.Count >= Most || !Free(way, n, .9, .9) || _shut.Contains((way.Cells[n], way.Cells[n] + way.Heading(n).Turned()))) return;
        var car = New(way, goods);
        (car.S, car.Before, car.V) = (n, n, Still ? 0 : Speed / 2);
        Add(car);
    }

    Car New(Route way, bool goods)
    {
        var models = goods ? Trucks : Ordinary;
        var model = models[_dice.Next(models.Length)];
        return new Car { Way = way, Model = model, End = way.Ends.Length > 0 ? way.Ends[_dice.Next(way.Ends.Length)] : way.Cells.Count - 1, Half = Length(model) / 2 };
    }
    static double Length(int model) => Art.Models[model].Size[2] * Art.Models[model].Scale;

    void Add(Car c)
    {
        _cars.Add(c);
        if (!c.AtKerb) Put(c);
    }

    void Empty()
    {
        _cars.Clear();
        _held.Clear();
        _kerbs.Clear();
    }

    void Index()
    {
        foreach (var l in _lanes.Values) l.Clear();
        if (_lanes.Count > 2000) _lanes.Clear();
        foreach (var c in _cars) if (!c.AtKerb) Put(c);
    }
    void Put(Car c)
    {
        var way = (Route)c.Way;
        var n = Math.Min((int)c.S, way.Cells.Count - 2);
        List<Car> On(int m) { var at = (way.Cells[m], way.Cells[m + 1]); if (!_lanes.TryGetValue(at, out var l)) _lanes[at] = l = []; return l; }
        On(n).Add(c);
        if (c.S - n < Out && n > 0) On(n - 1).Add(c);   // its tail is still there, also when it has turned off
    }

    // How far along the way between tiles n and n + 1 a car is, as one that drives behind it sees it.
    static double On(Car c, Cell to)
    {
        var (way, n) = ((Route)c.Way, Math.Min((int)c.S, ((Route)c.Way).Cells.Count - 2));
        return way.Cells[n + 1] == to ? c.S - n : 1 + c.S - n;
    }

    // Whether nobody is in the lane this far behind and ahead of a tile.
    bool Free(Route way, int n, double behind, double ahead)
    {
        Cell at = way.Cells[n], next = way.Cells[n + 1];
        foreach (var w in Cell.Ways)   // from wherever they come
            if (at - w != next && _lanes.TryGetValue((at - w, at), out var l))
                foreach (var c in l) if (On(c, at) - 1 is var far && far > -behind - c.Half && far < ahead + c.Half) return false;
        if (_lanes.TryGetValue((at, next), out var on)) foreach (var c in on) if (On(c, next) < ahead + c.Half) return false;
        return true;
    }

    void Next()
    {
        Now += Step;
        _shut = [.. Shut()];
        Index();
        foreach (var c in _cars) { c.Before = c.S; Drive(c); }
        _cars.RemoveAll(c =>
        {
            var way = (Route)c.Way;
            if (!c.Leaving && c.Waited < Patience && Near(_view, way.Cells[(int)Math.Round(c.S)], 3)) return false;
            foreach (var n in c.Holds.ToArray()) Release(c, n);
            if (c.Kerb) _kerbs.Remove(Spot(c));
            return true;
        });
        foreach (var (way, rate, goods, parts) in _streams)
            foreach (var (a, _) in parts)
                if (_dice.Share() < rate * Step && _cars.Count < Most)
                    if (a == 0) Leave(way, goods);
                    else if (Enumerable.Range(a, way.Cells.Count - 1 - a).FirstOrDefault(n => !way.Crossing[n]) is var n and > 0) Enter(way, n, goods);
    }

    static (Cell, Cell) Spot(Car c) { var (way, n) = ((Route)c.Way, c.Turned ? c.End : c.Start); return (way.Cells[n], way.Heading(n)); }

    // From the kerb in front of the building, or a little further on when somebody stands there already.
    void Leave(Route way, bool goods)
    {
        foreach (var n in way.Starts)
        {
            var at = (way.Cells[n], way.Heading(n));
            if (_shut.Contains((at.Item1, at.Item1 + at.Item2.Turned())) || !_kerbs.Add(at)) continue;
            var car = New(way, goods);
            if (car.End <= n + 1) car.End = way.Cells.Count - 1;
            (car.S, car.Before, car.Start, car.AtKerb, car.Kerb, car.Rests) = (n, n, n, true, true, .5);
            Add(car);
            return;
        }
        if (way.Starts.Length == 0) Enter(way, 0, goods);
    }

    void Drive(Car c)
    {
        var way = (Route)c.Way;
        if (c.AtKerb)
        {
            if ((c.Rests -= Step) > 0) return;
            if (c.Parked) { c.Leaving = true; return; }
            if (!Free(way, c.Start, 1.1, .5)) { c.Rests = .2; return; }
            c.AtKerb = false;
            Put(c);
        }
        if (c.Kerb && !c.Turned && c.S - c.Start > 2 * c.Half + Gap) { _kerbs.Remove(Spot(c)); c.Kerb = false; }   // somebody else can stand there
        foreach (var n in c.Holds.ToArray()) if (c.S - c.Half > n + .5) Release(c, n);

        var gap = Math.Min(Behind(c, way, out _), c.End - c.S);
        for (var n = (int)Math.Round(c.S); n <= c.S + 2 && n < way.Cells.Count; n++)
        {
            var line = n - .5 - c.Half - c.S;   // its nose is where the tile begins
            if (line < -.05) continue;           // or a little over it, where somebody ahead has stopped it
            // The light has changed before it got there, and it can still stop.
            if (c.Holds.Contains(n) && line > c.V * c.V / (2 * Brakes) - .002 && HasLights(map, way.Cells[n]) && LightAt(way.Cells[n], way.From(n)) != Signal.Green) Release(c, n);
            if (c.Holds.Contains(n)) continue;
            if (way.Crossing[n] ? line < Ahead && MayCross(c, way, n) : !_shut.Contains((way.Cells[n], way.Cells[n] + way.Heading(n).Turned()))) continue;
            gap = Math.Min(gap, line);
            break;
        }
        gap = Math.Max(gap, 0);
        var near = (int)Math.Round(c.S);
        c.V = Math.Min(Math.Min(way.Turns(near) ? Math.Max(Turning, c.V - Brakes * Step) : Speed, c.V + Gains * Step), Math.Sqrt(2 * Brakes * gap));
        c.S += Math.Min(c.V * Step, gap);
        c.Waited = c.V < .1 ? c.Waited + Step : 0;
        // It stands at the kerb for a moment, where there's room.
        if (!c.Turned && c.End - c.S < Out) (c.Turned, c.Kerb) = (true, way.Ends.Contains(c.End) && _kerbs.Add((way.Cells[c.End], way.Heading(c.End))));
        if (c.End - c.S > .02) return;
        if (c.Kerb) (c.S, c.AtKerb, c.Parked, c.Rests, c.V, c.Waited) = (c.End, true, true, 2, 0, 0);
        else c.Leaving = true;
    }

    void Release(Car c, int n) { _held[((Route)c.Way).Cells[n]].RemoveAll(h => h.car == c); c.Holds.Remove(n); }

    // The room up to the one ahead.
    double Behind(Car c, Route way, out Car? who)
    {
        var (room, first) = (double.MaxValue, (int)c.S);
        who = null;
        // Round a corner the way is shorter than it is along the tiles.
        static bool Bends(Car c, double ahead) => (Route)c.Way is var way && way.Turns(Math.Min((int)Math.Round(c.S + ahead), way.Cells.Count - 1));
        var bends = Bends(c, 0) || Bends(c, .5);
        for (var n = Math.Max(first - 1, 0); n < first + 3 && n < way.Cells.Count - 1; n++)
        {
            if (!_lanes.TryGetValue((way.Cells[n], way.Cells[n + 1]), out var l)) continue;
            foreach (var o in l)
            {
                if (o == c) continue;
                var (far, apart) = (n + On(o, way.Cells[n + 1]) - c.S, bends || Bends(o, 0) ? Gap + .25 : Gap);
                if (far <= 0 || far - o.Half - c.Half - apart >= room) continue;
                (room, who) = (far - o.Half - c.Half - apart, o);
            }
            if (who != null) break;
        }
        return room;
    }

    // Takes the crossing, and any that follows at once: when the light is green, nobody is in the way, and there's room behind it, so that it's never blocked.
    bool MayCross(Car c, Route way, int first)
    {
        var last = first;
        while (way.Crossing[last + 1]) last++;
        for (var n = first; n <= last; n++)
        {
            Cell at = way.Cells[n], from = way.From(n), to = way.Heading(n);
            if (HasLights(map, at) && LightAt(at, from) != Signal.Green) return false;
            if (_held.TryGetValue(at, out var held)) foreach (var h in held) if (Clash(from, to, h.from, h.to)) return false;
            // Somebody who has waited a long time for a gap goes first.
            foreach (var w in Cell.Ways)
                if (w != from && _lanes.TryGetValue((at - w, at), out var l))
                    foreach (var o in l)
                        if (o.Waited > 6 && o.Waited > c.Waited && (Route)o.Way is var other && (int)Math.Round(o.S) + 1 is var next && next < other.Cells.Count && other.Cells[next] == at && next - .5 - o.Half - o.S < .1
                            && (!HasLights(map, at) || LightAt(at, w) == Signal.Green) && Clash(from, to, other.From(next), other.Heading(next))) return false;
        }
        if (Behind(c, way, out var ahead) is var room && ahead is { V: < 1 } && c.S + room < last + .5 + c.Half) return false;
        for (var n = first; n <= last; n++)
        {
            if (!_held.TryGetValue(way.Cells[n], out var held)) _held[way.Cells[n]] = held = [];
            held.Add((c, way.From(n), way.Heading(n)));
            c.Holds.Add(n);
        }
        return true;
    }

    // Whether two ways over a crossing come too near each other. Two from the same side follow each other.
    bool Clash(Cell from, Cell to, Cell from2, Cell to2)
    {
        if (from == from2) return false;
        var key = (from, to, from2, to2);
        if (_clashes.TryGetValue(key, out var clash)) return clash;
        var (a, b) = (Over(from, to), Over(from2, to2));
        return _clashes[key] = a.Any(p => b.Any(q => (p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y) < .2f * .2f));

        static List<(float x, float y)> Over(Cell from, Cell to)
        {
            var points = Halves([from * -1, new(0, 0), to]);
            return [.. Enumerable.Range(0, 21).Select(n => Smooth(points, .5 + n / 20.0))];
        }
    }
    readonly Dictionary<(Cell, Cell, Cell, Cell), bool> _clashes = [];

    // ---------- where they are ----------

    // The way in the right-hand lane, with a point in the middle of each tile and one where it goes over to the next.
    static List<(float x, float y)> Halves(List<Cell> cells)
    {
        var (points, lane) = (new List<(float x, float y)>(), Lanes.Drive(cells));
        for (var n = 0; n < cells.Count; n++)
        {
            points.Add(lane[n]);
            if (n == cells.Count - 1) break;
            var side = (cells[n + 1] - cells[n]).Turned();
            points.Add(((cells[n].X + cells[n + 1].X) / 2f + side.X * Lanes.Lane, (cells[n].Y + cells[n + 1].Y) / 2f + side.Y * Lanes.Lane));
        }
        return points;
    }

    static (float x, float y) On(List<(float x, float y)> points, double s)
    {
        s *= 2;
        var n = Math.Clamp((int)Math.Floor(s), 0, points.Count - 2);
        var t = (float)(s - n);
        return (points[n].x + (points[n + 1].x - points[n].x) * t, points[n].y + (points[n + 1].y - points[n].y) * t);
    }
    // Round the corners.
    static (float x, float y) Smooth(List<(float x, float y)> points, double s) { var (a, b) = (On(points, s - Ease), On(points, s + Ease)); return ((a.x + b.x) / 2, (a.y + b.y) / 2); }

    (float x, float y) Place(Car c, double s)
    {
        var way = (Route)c.Way;
        var (x, y) = Smooth(way.Points, s);
        // To the kerb and from it.
        double side = 0;
        if (c.Start >= 0) side = Math.Clamp(1 - (s - c.Start) / Out, 0, 1);
        if (c.Turned && c.Kerb) side = Math.Max(side, Math.Clamp(1 + (s - c.End) / Out, 0, 1));
        if (side == 0) return (x, y);
        side *= side * (3 - 2 * side);   // in a curve, and straight again at the kerb
        var right = way.Heading(Math.Min((int)Math.Round(Math.Max(s, 0)), way.Cells.Count - 1)).Turned();
        var far = (float)side * MathF.Max(Kerb, (float)(Art.Models[c.Model].Size[0] * Art.Models[c.Model].Scale));   // at least its own width, or another like it can't pass
        return (x + right.X * far, y + right.Y * far);
    }

    public IEnumerable<Piece> Pieces => _cars.Select(c =>
    {
        var s = c.Before + (c.S - c.Before) * (_left / Step);
        var (x, y) = Place(c, s);
        var (a, b) = (Place(c, s - .05), Place(c, s + .05));
        // They all face south in their files. The nearest quarter turn, and the rest.
        var round = MathF.Atan2(a.x - b.x, b.y - a.y);
        var turn = (int)MathF.Round(round / (MathF.PI / 2));
        return new Piece(c.Model, (turn + 4) % 4, x, y, round - turn * MathF.PI / 2);
    });

    static readonly int[] Ordinary = [.. new[] { "car-a", "car-b", "car-c", "car-d", "car-e", "car-f", "bus" }.Select(Art.Of)], Trucks = [Art.Of("truck")];
}
