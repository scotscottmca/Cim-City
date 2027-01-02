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

    sealed class Crew(Building building, int band, List<(float x, float y)> there, List<(float x, float y)> back)
    {
        public readonly Building Building = building;
        public int Band = band;
        public double Time;
        readonly double _there = Lanes.Length(there) / Speed, _back = Lanes.Length(back) / Speed;
        public double Changes => _there + Work / 2;
        public bool AtWork => Time >= _there && Time < _there + Work;
        public bool Home => Time >= _there + Work + _back;
        public Piece Truck => Time < _there + Work ? Lanes.On(Crews.Truck, there, Time * Speed) : Lanes.On(Crews.Truck, back, (Time - _there - Work) * Speed);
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
            var parked = Lanes.Parked(next.Front, next.At);
            var there = Lanes.Drive(way);
            way.Reverse();
            var back = Lanes.Drive(way);
            (there[^1], back[0]) = (parked, parked);
            _out.Add(new Crew(next, band, there, back));
        }
    }

    public IEnumerable<Piece> Pieces => _out.SelectMany(c => c.AtWork ? Scenery.Site(c.Building).Prepend(c.Truck) : [c.Truck]);

    // The halves of the road that are closed, and the plot on that side.
    public IEnumerable<(Cell front, Cell plot)> Closed => _out.Where(c => c.AtWork).Select(c => (c.Building.Front, c.Building.At));

    // From the middle of the town to the building's front.
    List<Cell> Way(Building b) => Lanes.Way(map, Lanes.Nearest(map, _homes[b]), b.Front) ?? [b.Front];

    static readonly int Truck = Art.Of("truck");
}
