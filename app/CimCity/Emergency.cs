using System;
using System.Collections.Generic;
using System.Linq;

// A vehicle on its way to a place, standing there, and on its way home. No Godot here.
sealed class Trip(int vehicle, List<(float x, float y)> there, List<(float x, float y)> back)
{
    const double Speed = 4;   // tiles a second
    readonly double _there = Lanes.Length(there) / Speed, _back = Lanes.Length(back) / Speed;
    double _time;
    double? _left;

    // For how long it has been there, or less than nothing while it's on its way.
    public double There => _time - _there;
    public bool Leaving => _left != null;
    public bool Standing => There >= 0 && !Leaving;
    public bool Home => _time >= _left + _back;
    public Piece Vehicle => Lanes.On(vehicle, _left is { } left ? back : there, (_time - (_left ?? 0)) * Speed);

    public void Advance(double seconds) => _time += seconds;
    public void Leave() => _left ??= _time;

    // Each service stands at a place of its own in front of a building, so that two of them, and a crew's truck in the middle, have room.
    public static Trip To(CityMap map, int vehicle, Duty duty, Building b)
    {
        // A small device has no service of its own for everything: then it comes from the middle of the place, as the crews do.
        var home = map.Sights.Nearest(duty, b.At)?.Front ?? Lanes.Nearest(map, map.Settlements.First(s => s.Districts.Any(d => d.Buildings.Contains(b))).Centre);
        var way = Lanes.Way(map, home, b.Front) ?? [b.Front];
        var (x, y) = Lanes.Parked(b.Front, b.At);
        var along = (b.At - b.Front).Turned();
        var aside = duty == Duty.Police ? -.31f : .31f;
        (float, float) parked = (x + along.X * aside, y + along.Y * aside);
        var there = Lanes.Drive(way);
        way.Reverse();
        var back = Lanes.Drive(way);
        (there[^1], back[0]) = (parked, parked);
        return new(vehicle, there, back);
    }
}

// The police, the ambulances and the fire crews (statements 24 to 28). Every building that has trouble gets one vehicle of each service it needs. A police car
// or a fire engine stays for as long as the trouble lasts, and for a moment after something that's over. An ambulance takes the patient to hospital, where it stays
// until it's better. They show what's wrong and never do anything about it. No Godot here.
sealed class Emergency(CityMap map)
{
    public const int Driving = 6;       // at once, besides those that stand somewhere
    public const double Watch = 8;      // seconds there, at least

    public sealed class Call(Duty duty, Building building, Trip trip)
    {
        public readonly Duty Duty = duty;
        public readonly Building Building = building;
        public readonly Trip Trip = trip;
    }

    IReadOnlyList<(Trouble trouble, Building? building)> _now = [];
    readonly List<Call> _out = [];
    readonly HashSet<(Duty, Building, (Ill, string, bool), DateTime)> _seen = [];   // what a vehicle has been to already
    readonly Dictionary<string, Building?> _places = new(StringComparer.OrdinalIgnoreCase);

    // Where the user looks: the nearest building is served first.
    public (float x, float y) Middle;
    public IReadOnlyList<Call> Out => _out;

    // All that's wrong now.
    public void Attend(IReadOnlyList<Trouble> now)
    {
        _now = [.. now.Select(t => (t, BuildingOf(t)))];
        var there = _now.Where(n => n.building != null).Select(Id).ToHashSet();
        _seen.RemoveWhere(s => !there.Contains(s));   // when it comes back, so does the vehicle
    }
    static (Duty, Building, (Ill, string, bool), DateTime) Id((Trouble trouble, Building? building) n) => (n.trouble.Duty, n.building!, n.trouble.Key, n.trouble.Since);

    // The building of the class that it's about: Windows' own namespace first, and then the biggest. Null when the city has none of them.
    public Building? BuildingOf(Trouble t) => t.Classes.Select(Place).FirstOrDefault(b => b != null);
    Building? Place(string name)
    {
        if (_places.TryGetValue(name, out var known) && known != null && !map.Removed.Contains(known)) return known;
        return _places[name] = (from s in map.Settlements orderby s.Town.Path.Equals(@"root\cimv2", StringComparison.OrdinalIgnoreCase) descending, s.Town.Classes.Count descending, s.Town.Path
            from d in s.Districts from b in d.Buildings where b.Class.Equals(name, StringComparison.OrdinalIgnoreCase) && !map.Removed.Contains(b) select b).FirstOrDefault();
    }

    public IReadOnlyList<Trouble> At(Building b) => [.. _now.Where(n => n.building == b).Select(n => n.trouble)];
    public IReadOnlyList<Trouble> At(Building b, Duty duty) => [.. At(b).Where(t => t.Duty == duty)];

    // The patients that an ambulance has brought in. They leave when nothing is wrong with them any more.
    public IReadOnlyList<Trouble> Patients => [.. _now.Where(n => n.trouble.Duty == Duty.Hospital && n.building != null && _seen.Contains(Id(n))).Select(n => n.trouble)];

    public void Advance(double seconds)
    {
        foreach (var c in _out)
        {
            c.Trip.Advance(seconds);
            if (!c.Trip.Standing) continue;
            var here = _now.Where(n => n.building == c.Building && n.trouble.Duty == c.Duty).ToList();
            if (c.Trip.There < Watch || c.Duty != Duty.Hospital && here.Any(n => !n.trouble.Past)) continue;
            foreach (var n in here) _seen.Add(Id(n));
            c.Trip.Leave();
        }
        _out.RemoveAll(c => c.Trip.Home);
        while (_out.Count(c => !c.Trip.Standing) < Driving)
        {
            var next = _now.Where(n => n.building != null && !_seen.Contains(Id(n)) && !_out.Exists(c => c.Building == n.building && c.Duty == n.trouble.Duty))
                .OrderBy(n => (n.building!.At.X - Middle.x) * (n.building.At.X - Middle.x) + (n.building.At.Y - Middle.y) * (n.building.At.Y - Middle.y)).FirstOrDefault();
            if (next.building is not { } b) return;
            _out.Add(new(next.trouble.Duty, b, Trip.To(map, VehicleOf(next.trouble.Duty), next.trouble.Duty, b)));
        }
    }

    static int VehicleOf(Duty duty) => Art.Find(duty switch { Duty.Police => "police", Duty.Hospital => "ambulance", _ => "fire-engine" }) ?? Art.Of(duty == Duty.Fire ? "truck" : "taxi");
}

// The garbage trucks (statement 63). The building of a class that was deleted is boarded up, a truck comes from the depot and takes it away, and its plot is a
// park from then on. No Godot here.
sealed class Garbage(CityMap map)
{
    public const int AtOnce = 3;
    const double Load = 8, Gone = 5;   // seconds there, and when the building goes

    public sealed class Round(Building building, Trip trip) { public readonly Building Building = building; public readonly Trip Trip = trip; public bool Cleared; }

    readonly List<Building> _waiting = [];
    readonly List<Round> _out = [];
    public (float x, float y) Middle;
    public IReadOnlyList<Round> Out => _out;

    public void Call(Building b) { if (!_waiting.Contains(b) && !_out.Exists(r => r.Building == b && !r.Cleared)) _waiting.Add(b); }

    // Its class is back, so the building stays. A truck that's on its way finds nothing to do.
    public void Keep(Building b)
    {
        _waiting.Remove(b);
        foreach (var r in _out.Where(r => r.Building == b)) r.Cleared = true;
    }

    // clear gets each building when it goes.
    public void Advance(double seconds, Action<Building> clear)
    {
        foreach (var r in _out)
        {
            r.Trip.Advance(seconds);
            if (r.Trip.There >= Gone && !r.Cleared) { r.Cleared = true; clear(r.Building); }
            if (r.Trip.There >= Load) r.Trip.Leave();
        }
        _out.RemoveAll(r => r.Trip.Home);
        while (_out.Count < AtOnce && _waiting.Count > 0)
        {
            var next = _waiting.MinBy(b => (b.At.X - Middle.x) * (b.At.X - Middle.x) + (b.At.Y - Middle.y) * (b.At.Y - Middle.y))!;
            _waiting.Remove(next);
            _out.Add(new(next, Trip.To(map, Truck, Duty.Garbage, next)));
        }
    }

    static readonly int Truck = Art.Find("garbage") ?? Art.Of("truck");
}
