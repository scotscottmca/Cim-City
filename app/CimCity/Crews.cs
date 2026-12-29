using System;
using System.Collections.Generic;
using System.Linq;

// The construction crews (statement 13). A building that has outgrown its size, or shrunk, gets a truck from the middle of its
// town. It closes the road in front, the building changes, and the truck drives back. No Godot here.
sealed class Crews(CityMap map)
{
    public const int AtOnce = 6;
    const double Speed = 3, Work = 8;   // tiles a second, and seconds
    const double Rest = 600;            // before the same building gets another one, however often its count goes up and down
    const float Lane = .17f;            // right of the middle of the road

    sealed class Crew(Building building, int band, List<(float x, float y)> there, List<(float x, float y)> back)
    {
        public readonly Building Building = building;
        public int Band = band;
        public double Time;
        readonly double _there = Length(there) / Speed, _back = Length(back) / Speed;
        public double Changes => _there + Work / 2;
        public bool AtWork => Time >= _there && Time < _there + Work;
        public bool Home => Time >= _there + Work + _back;
        public Piece Truck => Time < _there + Work ? On(there, Time * Speed) : On(back, (Time - _there - Work) * Speed);
    }

    readonly Dictionary<Building, Cell> _homes = map.Settlements.SelectMany(s => s.Districts.SelectMany(d => d.Buildings).Select(b => (b, s.Centre))).ToDictionary(h => h.b, h => h.Centre);
    readonly Dictionary<Building, int> _waiting = [];
    readonly Dictionary<Building, double> _rests = [];
    readonly List<Crew> _out = [];
    double _now;

    // Where the user looks: the nearest building is served first.
    public (float x, float y) Middle;

    // The building stands in one size and should have another. Again with the same two, and nothing needs doing any more.
    public void Call(Building b, int now, int band)
    {
        if (_out.Find(c => c.Building == b && c.Time < c.Changes) is { } crew) crew.Band = band;
        else if (now == band) _waiting.Remove(b);
        else _waiting[b] = band;
    }

    // change gets each building when it changes, and its new size.
    public void Advance(double seconds, Action<Building, int> change)
    {
        _now += seconds;
        foreach (var c in _out)
        {
            var before = c.Time;
            c.Time += seconds;
            if (before >= c.Changes || c.Time < c.Changes) continue;
            _rests[c.Building] = _now + Rest;
            change(c.Building, c.Band);
        }
        _out.RemoveAll(c => c.Home);
        while (_out.Count < AtOnce && _waiting.Count > 0)
        {
            var next = _waiting.Keys.Where(b => _rests.GetValueOrDefault(b) <= _now && !_out.Exists(c => c.Building == b))
                .MinBy(b => (b.At.X - Middle.x) * (b.At.X - Middle.x) + (b.At.Y - Middle.y) * (b.At.Y - Middle.y));
            if (next == null) return;
            _waiting.Remove(next, out var band);
            var way = Way(next);
            var parked = (next.Front.X + (next.At.X - next.Front.X) * .2f, next.Front.Y + (next.At.Y - next.Front.Y) * .2f);
            var there = Drive(way);
            way.Reverse();
            var back = Drive(way);
            (there[^1], back[0]) = (parked, parked);
            _out.Add(new Crew(next, band, there, back));
        }
    }

    public IEnumerable<Piece> Pieces => _out.SelectMany(c => c.AtWork ? Scenery.Site(c.Building).Prepend(c.Truck) : [c.Truck]);

    // The shortest way along the roads, from the middle of the town to the building's front.
    List<Cell> Way(Building b)
    {
        var centre = _homes[b];
        var home = map.Roads.Contains(centre) ? centre : map.Roads.MinBy(r => (Math.Abs(r.X - centre.X) + Math.Abs(r.Y - centre.Y), r));
        var from = new Dictionary<Cell, Cell> { [b.Front] = b.Front };
        var next = new Queue<Cell>([b.Front]);
        while (next.TryDequeue(out var c) && c != home)
            foreach (var w in Cell.Ways)
                if (map.Roads.Contains(c + w) && from.TryAdd(c + w, c)) next.Enqueue(c + w);
        if (!from.ContainsKey(home)) return [b.Front];
        var way = new List<Cell> { home };
        while (way[^1] != b.Front) way.Add(from[way[^1]]);
        return way;
    }

    // The same way in the right-hand lane.
    static List<(float x, float y)> Drive(List<Cell> way)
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

    static double Length(List<(float x, float y)> way) => way.Zip(way.Skip(1), Far).Sum();
    static double Far((float x, float y) a, (float x, float y) b) => Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));

    static Piece On(List<(float x, float y)> way, double far)
    {
        var (n, turn) = (0, 0);
        for (; n < way.Count - 1; n++)
        {
            float x = way[n + 1].x - way[n].x, y = way[n + 1].y - way[n].y;
            // The truck faces south in its file.
            turn = Math.Abs(x) > Math.Abs(y) ? x > 0 ? 3 : 1 : y > 0 ? 0 : 2;
            var length = Far(way[n], way[n + 1]);
            if (far < length) return new Piece(Truck, turn, way[n].x + x * (float)(far / length), way[n].y + y * (float)(far / length));
            far -= length;
        }
        return new Piece(Truck, turn, way[n].x, way[n].y);
    }

    static readonly int Truck = Art.Of("truck");
}
