using System;
using System.Collections.Generic;
using System.Linq;

// The trains on the railway. One lives at every station but the top one, and goes to the next station on one of its lines and back. It sets off only when the track
// and the platform there are free, so no two are ever on the same rails. No Godot here.
sealed class Trains
{
    public const double Speed = 3, Stand = 5;   // tiles a second, and seconds at the other station
    const double Apart = .47;                   // from the middle of one coach to the next

    sealed class Train(int home, List<(Run run, Course there, Course back)> trips)
    {
        public readonly int Home = home;
        public readonly List<(Run run, Course there, Course back)> Trips = trips;
        public int Next;              // which trip
        public int At = home;         // the station it stands at, or the one it's going to
        public bool Moves;
        public double Time, Until;    // since it set off, and how long it stands
        public int Left;              // the tiles of its way that are behind it
    }

    readonly Rails _rails;
    readonly List<Train> _trains = [];
    readonly Dictionary<Cell, Train> _taken = [];       // the track that a train is going over
    readonly Train?[] _platforms;
    readonly Dice _dice = new(4);

    public Trains(Rails rails)
    {
        _rails = rails;
        _platforms = new Train?[rails.Stations.Count];
        foreach (var home in rails.Lines.SelectMany(l => l.Runs).GroupBy(r => r.Home.Place))
        {
            var t = new Train(home.Key, [.. home.Select(r => (r, new Course(r.Way), new Course([.. r.Way.Reverse()])))]) { Until = _dice.Share() * 25 };
            _trains.Add(t);
            _platforms[home.Key] = t;
        }
    }

    public (float x, float y) Middle;   // where the user looks
    public int Count => _trains.Count;
    public int Moving => _trains.Count(t => t.Moves);

    public void Advance(double seconds)
    {
        foreach (var t in _trains)
        {
            if (t.Moves)
            {
                t.Time += seconds;
                var (way, over) = (t.Trips[t.Next].run.Way, t.Time >= Course.Lasts(On(t).Length, Speed));
                // The track behind it is free again. A bend is shorter than a tile, so this is never too soon.
                for (var gone = Course.Gone(On(t).Length, Speed, t.Time) - 2; t.Left < way.Count && (over || t.Left < gone); t.Left++) _taken.Remove(t.At == t.Home ? way[^(t.Left + 1)] : way[t.Left]);
                if (!over) continue;
                (t.Moves, t.Until) = (false, t.At == t.Home ? 10 + _dice.Share() * 30 : Stand);
                if (t.At == t.Home) t.Next = (t.Next + 1) % t.Trips.Count;
                continue;
            }
            t.Until -= seconds;
        }
        // Those that the user can see go first, and then who has waited longest: where forty places share a track, each would leave once an hour.
        foreach (var t in _trains.Where(t => !t.Moves && t.Until <= 0).OrderBy(t => !Seen(t)).ThenBy(t => t.Until).ToList())
        {
            var (run, _, _) = t.Trips[t.Next];
            var to = t.At == t.Home ? run.To.Place : t.Home;
            if (_platforms[to] is { } there && there != t || run.Way.Any(_taken.ContainsKey)) continue;
            // On an extra line its own platform stays free for it. Otherwise trains could wait for one another in a circle.
            if (t.At != t.Home || Main(run)) _platforms[t.At] = null;
            _platforms[to] = t;
            foreach (var c in run.Way) _taken[c] = t;
            (t.Moves, t.Time, t.Left, t.At) = (true, 0, 0, to);
        }
    }
    bool Seen(Train t) => _rails.Stations[t.Home].Track is var c && Math.Abs(c.X - Middle.x) < 25 && Math.Abs(c.Y - Middle.y) < 25;
    bool Main(Run run) => _rails.Lines.Any(l => l.Main && l.Runs.Contains(run));

    static Course On(Train t) => t.At == t.Home ? t.Trips[t.Next].back : t.Trips[t.Next].there;

    // The trains round this place: an engine at each end, and a coach between them.
    public IEnumerable<Piece> Near(float x, float y, float far)
    {
        foreach (var t in _trains)
        {
            var (course, gone) = (On(t), t.Moves ? Course.Gone(On(t).Length, Speed, t.Time) : On(t).Length);
            if (course.At(gone) is var at && (Math.Abs(at.x - x) > far || Math.Abs(at.y - y) > far)) continue;
            yield return course.On(Transit.Engine, gone + Apart, false, Transit.RailTop);
            yield return course.On(Transit.Coach, gone, false, Transit.RailTop);
            yield return course.On(Transit.Engine, gone - Apart, true, Transit.RailTop);
        }
    }

    // For the tests: where each train that moves is, and the one at each platform.
    internal IEnumerable<(int home, double x, double y)> Where => _trains.Select(t => (t.Home, On(t).At(t.Moves ? Course.Gone(On(t).Length, Speed, t.Time) : On(t).Length))).Select(t => (t.Home, t.Item2.x, t.Item2.y));
}
