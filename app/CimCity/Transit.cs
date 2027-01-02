using System;
using System.Collections.Generic;
using System.Linq;

// What comes onto the map when a place's classes are known.
sealed record Laid(IReadOnlyList<Piece> Rails, IReadOnlyList<Piece> Standing, IReadOnlyList<MetroLine> Stations);

// What stands and lies where for the railway, the trams and the metro, in 3D and 2D alike. No Godot here.
static class Transit
{
    public static readonly int Engine = Art.Of("train-engine"), Coach = Art.Of("train-coach"), Tram = Art.Of("tram"), MetroTrain = Art.Of("metro-train");
    public static bool Runs(int model) => model == Engine || model == Coach || model == Tram || model == MetroTrain;
    static readonly int Rail = Art.Of("rail-straight"), RailBend = Art.Of("rail-bend"), Crossing = Art.Of("rail-crossing"), Station = Art.Of("rail-station"),
        TramRail = Art.Of("tram-rail-straight"), TramBend = Art.Of("tram-rail-bend"), TramStop = Art.Of("tram-stop"), Entrance = Art.Of("metro-entrance");
    public static readonly float RailTop = Art.Models[Rail].Height;
    static readonly float Kerb = Art.Models[Art.Of("pavement")].Height;

    public static IEnumerable<Piece> Rails(CityMap map, Cell c, int joins) =>
        Tracks.Pieces(joins).Select(p => new Piece(map.Roads.Contains(c) ? Crossing : p.bend ? RailBend : Rail, p.turn, c.X, c.Y));
    public static IEnumerable<Piece> TramRails(Cell c, int joins) => Tracks.Pieces(joins).Select(p => new Piece(p.bend ? TramBend : TramRail, p.turn, c.X, c.Y));

    // Its front is to the track.
    public static Piece Of(Station s) => new(Station, (s.Out + 2) % 4, s.Plot.X, s.Plot.Y, 0, Kerb);

    // On the pavement at the north or the east side of the street, open towards it.
    public static Piece Stop(CityMap map, Cell c) => map.Runs(c) == 0 ? new(TramStop, 1, c.X + .44f, c.Y, 0, Kerb) : new(TramStop, 0, c.X, c.Y - .44f, 0, Kerb);

    // All of these lines: what lies in the streets and what stands beside them.
    public static Laid Lay(CityMap map, IReadOnlyDictionary<Cell, int> track, IReadOnlyList<TramLine> trams, IReadOnlyList<MetroLine> metro) => new(
        [.. trams.SelectMany(t => t.Legs).SelectMany(w => w).Distinct().SelectMany(c => TramRails(c, track.GetValueOrDefault(c)))],
        [.. trams.SelectMany(t => t.Stops).Distinct().Select(c => Stop(map, c)), .. metro.Select(Of)], metro);

    // Beside the kerb, along the street.
    public static Piece Of(MetroLine l) => Metro.Over(l.Street, l.Side) is var at ? new(Entrance, l.Side % 2 == 0 ? 1 : 0, (float)at.x, (float)at.y, 0, Kerb) : default;
}

// The trams, one on each line: it goes from stop to stop and back again, and stands at each of them. No Godot here.
sealed class TramCars
{
    public const double Speed = 2, Stand = 3, Turn = .8, Off = .17;   // tiles a second, seconds at a stop and where it turns back, and how far each track is from the middle

    sealed class Car(List<(Course course, double from, double to, double stand)> parts)
    {
        public int Part;
        public double Time;
        public (Course course, double from, double to, double stand) Now => parts[Part];
        public double Far => Now.from + Course.Gone(Now.to - Now.from, Speed, Time);
        public Piece Piece => Now.course.On(Transit.Tram, Far);
        public void Advance(double seconds)
        {
            Time += seconds;
            while (Course.Lasts(Now.to - Now.from, Speed) + Now.stand is var lasts && Time >= lasts) (Time, Part) = (Time - lasts, (Part + 1) % parts.Count);
        }
    }
    readonly List<Car> _cars = [];
    public int Count => _cars.Count;

    public void Add(TramLine line)
    {
        var parts = new List<(Course, double, double, double)>();
        // On the way back it's on the other track, and where it turns it changes over to that.
        foreach (var leg in line.Legs.Concat(line.Legs.Reverse().Select(l => (IReadOnlyList<Cell>)[.. l.Reverse()])))
        {
            var course = new Course(leg, Off, -Off);
            var at = 0.0;
            foreach (var stop in line.Stops.Where(leg.Contains).Select(s => course.Nearest(s.X, s.Y)).Where(f => f > .6 && f < course.Length - .6).Order()) { parts.Add((course, at, stop, Stand)); at = stop; }
            parts.Add((course, at, course.Length, line.Stops.Contains(leg[^1]) ? Stand : Turn));
        }
        var car = new Car(parts);
        car.Advance(new Dice(Dice.Seed(5, line.Ancestor)).Share() * 60);
        _cars.Add(car);
    }

    public void Advance(double seconds)
    {
        for (var n = 0; n < _cars.Count; n++)
        {
            // Where two lines share the rails, one doesn't drive into the other's tram. The first never waits for the later ones, so they can't all wait.
            var me = _cars[n].Piece;
            var next = _cars[n].Now.course.At(_cars[n].Far + .6);
            if (!_cars.Take(n).Any(o => o.Piece is var p && p.Turn == me.Turn && Math.Abs(p.X - next.x) < .35 && Math.Abs(p.Y - next.y) < .35)) _cars[n].Advance(seconds);
        }
    }

    public IEnumerable<Piece> Near(float x, float y, float far) => _cars.Select(c => c.Piece).Where(p => Math.Abs(p.X - x) < far && Math.Abs(p.Y - y) < far);
}
