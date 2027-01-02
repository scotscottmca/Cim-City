using System;
using System.Collections.Generic;
using System.Linq;

// The construction crews (statements 13 and 23). A building that has outgrown its size, or shrunk, gets a truck from the nearest construction yard, and so does
// a site for something new. It closes the road in front, the work is done, and the truck drives back. No Godot here.
sealed class Crews(CityMap map, bool still = false)
{
    public const int AtOnce = 6;
    const double Slow = 3, Fast = 7, Ride = 20, Work = 8;   // tiles a second, how long a ride takes where that speed allows it, and seconds
    const double Rest = 600;            // before the same building gets another size, however often its count goes up and down

    sealed class Crew(Building building, List<(float x, float y)> there, List<(float x, float y)> back)
    {
        public readonly Building Building = building;
        public int? Band;
        public Site? Site;
        public double Time;
        double? _left;
        readonly double _speed = Math.Clamp(Lanes.Length(there) / Ride, Slow, Fast);
        readonly double _there = Lanes.Length(there) / Math.Clamp(Lanes.Length(there) / Ride, Slow, Fast), _back = Lanes.Length(back);
        public double Changes => _there + Work / 2;
        public bool AtWork => Time >= _there && _left == null;
        public bool Done => AtWork && Time >= _there + Work && Site is null or { Done: true };
        public void Leave() => _left = Time;
        public bool Home => _left is { } l && Time >= l + _back / _speed;
        public Piece Truck => _left is { } l ? Lanes.On(Crews.Truck, back, (Time - l) * _speed) : Lanes.On(Crews.Truck, there, Time * _speed);
    }

    readonly Dictionary<Building, int> _waiting = [];
    readonly List<Site> _sites = [];
    readonly Dictionary<Building, double> _rests = [];
    readonly List<Crew> _out = [];
    double _now;

    // Where the user looks: the nearest building is served first.
    public (float x, float y) Middle;

    // The building stands in one size and should have another. Again with the same two, and nothing needs doing any more.
    public void Call(Building b, int now, int band)
    {
        if (_out.Find(c => c.Building == b && c.Time < c.Changes) is { } crew && (crew.Band != null || now != band)) crew.Band = band;
        else if (now == band) _waiting.Remove(b);
        else _waiting[b] = band;
    }

    // Something new is being built there, for as long as the site wants.
    public void Call(Site site) => _sites.Add(site);

    // change gets each building when it changes, and its new size.
    public void Advance(double seconds, Action<Building, int> change)
    {
        _now += seconds;
        foreach (var c in _out)
        {
            var before = c.Time;
            c.Time += seconds;
            if (c.AtWork) c.Site?.Worked += seconds;
            if (before < c.Changes && c.Time >= c.Changes)
            {
                if (c.Site is { Bare: true } bare) { bare.Bare = false; bare.Built?.Invoke(); }
                if (c.Band is { } band)
                {
                    _rests[c.Building] = _now + Rest;
                    change(c.Building, band);
                }
            }
            if (!c.Done) continue;
            c.Leave();
            c.Site?.Over = true;
        }
        _out.RemoveAll(c => c.Home);
        while (_out.Count < AtOnce)
        {
            // Whichever of the two has fewer crews out goes first.
            var size = Nearest(_waiting.Keys.Where(b => _rests.GetValueOrDefault(b) <= _now));
            var news = Nearest(_sites.Select(s => s.Building));
            if ((_out.Count(c => c.Site != null) < _out.Count(c => c.Site == null) ? news ?? size : size ?? news) is not { } next) return;
            _out.Add(Send(next));
        }
    }

    // One crew does everything there is to do at a building.
    Crew Send(Building b)
    {
        var parked = Lanes.Parked(b.Front, b.At);
        List<(float x, float y)> there = [parked], back = [parked];
        if (!still)
        {
            var way = Way(b);
            there = Lanes.Drive(way);
            way.Reverse();
            back = Lanes.Drive(way);
            (there[^1], back[0]) = (parked, parked);
        }
        var crew = new Crew(b, there, back) { Site = _sites.Find(s => s.Building == b) };
        if (crew.Site != null) _sites.Remove(crew.Site);
        if (_rests.GetValueOrDefault(b) <= _now && _waiting.Remove(b, out var band)) crew.Band = band;
        return crew;
    }

    // The halves of the road that are closed, and the plot on that side.
    public IEnumerable<(Cell front, Cell plot)> Closed => _out.Where(c => c.AtWork).Select(c => (c.Building.Front, c.Building.At));

    Building? Nearest(IEnumerable<Building> all) => all.Where(b => !_out.Exists(c => c.Building == b))
        .MinBy(b => (b.At.X - Middle.x) * (b.At.X - Middle.x) + (b.At.Y - Middle.y) * (b.At.Y - Middle.y));

    // A site has its own fence, before the crew is there.
    public IEnumerable<Piece> Pieces => _out.SelectMany(c => c.AtWork && c.Site == null ? Scenery.Site(c.Building).Prepend(c.Truck) : [c.Truck]);

    // From the yard to the building's front, or from the middle of its town on a device that's too small to have a yard.
    List<Cell> Way(Building b) => Lanes.Way(map, map.Sights.Nearest(Duty.Yard, b.At)?.Front ?? Lanes.Nearest(map, map.Settlements.First(s => s.Districts.Any(d => d.Buildings.Contains(b))).Centre), b.Front) ?? [b.Front];

    static readonly int Truck = Art.Of("truck");
}
