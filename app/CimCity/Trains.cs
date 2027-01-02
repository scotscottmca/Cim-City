using System;
using System.Collections.Generic;
using System.Linq;

// The trains on the railway. One lives at every station but the top one, and goes to the next station on one of its lines and back. It sets off only when the track
// and its half of the platform there are free, so no two are ever on the same rails. No Godot here.
sealed class Trains
{
    public const double Speed = 3, Stand = 5;   // tiles a second, and seconds at the other station
    const double Apart = .47;                   // from the middle of one coach to the next
    const double Half = .74;                    // from the middle of a platform to the middle of a train: one from each side can stand there, nose to nose

    sealed record Trip(Run Run, bool Main, Course There, Course Back);

    sealed class Train(int home, List<Trip> trips)
    {
        public readonly int Home = home;
        public int Next;              // which trip
        public bool Out, Moves;       // on its way to the other station or there, and not on its way home
        public double Time, Until;    // since it set off, and how long it stands
        public int Left;              // the tiles of its way that are behind it
        public Trip Trip => trips[Next];
        public void Turn() => Next = (Next + 1) % trips.Count;

        // Its own half of the platform is on the side where the main line leaves, and an extra line starts on the other side.
        double Own => Trip.Main ? Half : -Half;
        public Course On => Out ? Trip.There : Trip.Back;
        double From => Out ? Own : Half;
        double To => On.Length - (Out ? Half : Own);
        public double Lasts => Course.Lasts(To - From, Speed);
        public double Far => Moves ? From + Course.Gone(To - From, Speed, Time) : To;
    }

    readonly Rails _rails;
    readonly List<Train> _trains = [];
    readonly Dictionary<Cell, Train> _taken = [];            // the track that a train is going over
    readonly Dictionary<(int place, int side), Train> _halves = [];   // where another station's train is, or is going to
    readonly Dice _dice = new(4);

    public Trains(Rails rails)
    {
        _rails = rails;
        var main = rails.Lines.Where(l => l.Main).SelectMany(l => l.Runs).ToHashSet();
        foreach (var home in rails.Lines.SelectMany(l => l.Runs).GroupBy(r => r.Home.Place))
            _trains.Add(new Train(home.Key, [.. home.OrderBy(r => !main.Contains(r)).Select(r => new Trip(r, main.Contains(r), new Course(r.Way), new Course([.. r.Way.Reverse()])))]) { Until = _dice.Share() * 25 });
    }

    public (float x, float y) Middle;   // where the user looks
    public int Count => _trains.Count;
    public int Moving => _trains.Count(t => t.Moves);

    public void Advance(double seconds)
    {
        List<Train>? ready = null;
        foreach (var t in _trains)
        {
            if (!t.Moves)
            {
                if ((t.Until -= seconds) <= 0) (ready ??= []).Add(t);
                continue;
            }
            t.Time += seconds;
            var (way, over) = (t.Trip.Run.Way, t.Time >= t.Lasts);
            // The track behind it is free again. A bend is shorter than a tile, so this is never too soon.
            for (var gone = t.Far - 2; t.Left < way.Count && (over || t.Left < gone); t.Left++) _taken.Remove(way[t.Out ? t.Left : way.Count - 1 - t.Left]);
            if (!t.Out && t.Left > 2 && t.Trip.Main || over && !t.Out) foreach (var half in _halves.Where(h => h.Value == t).Select(h => h.Key).ToList()) _halves.Remove(half);   // it has left the other station
            if (!over) continue;
            (t.Moves, t.Until) = (false, t.Out ? Stand : 10 + _dice.Share() * 30);
            if (!t.Out) t.Turn();
        }
        if (ready == null || (_since += seconds) < .5) return;   // looking twice a second whether the track is free is enough
        _since = 0;
        // Those that the user can see go first, and then who has waited longest: where forty places share a track, each would leave once an hour.
        // A long way is hardly ever free from end to end, so after ten minutes the others leave it to the one that has waited longest.
        var first = ready.MinBy(t => t.Until) is { Until: < -600 } late ? late : null;
        var left = first?.Trip.Run.Way.ToHashSet();
        foreach (var t in ready.OrderBy(t => t != first).ThenBy(t => !Seen(t)).ThenBy(t => t.Until))
        {
            var way = t.Trip.Run.Way;
            // On an extra line it also goes past the other half of its own platform.
            (int, int)[] halves = t.Out ? [] : t.Trip.Main ? [Side(t.Trip.Run.To, way[^2])] : [Side(t.Trip.Run.To, way[^2]), Side(t.Trip.Run.Home, way[1])];
            if (left != null && t != first && !t.Out && way.Any(left.Contains)) continue;
            if (halves.Any(_halves.ContainsKey) || way.Any(_taken.ContainsKey)) continue;
            foreach (var half in halves) _halves[half] = t;
            foreach (var c in way) _taken[c] = t;
            (t.Moves, t.Time, t.Left, t.Out) = (true, 0, 0, !t.Out);
        }
    }
    double _since;
    static (int, int) Side(Station s, Cell beside) => (s.Place, Tracks.Towards(s.Track, beside));
    bool Seen(Train t) => _rails.Stations[t.Home].Track is var c && Math.Abs(c.X - Middle.x) < 25 && Math.Abs(c.Y - Middle.y) < 25;

    // The trains round this place: an engine at each end, and a coach between them.
    public IEnumerable<Piece> Near(float x, float y, float far)
    {
        foreach (var t in _trains)
        {
            var (course, gone) = (t.On, t.Far);
            if (course.At(gone) is var at && (Math.Abs(at.x - x) > far || Math.Abs(at.y - y) > far)) continue;
            yield return course.On(Transit.Engine, gone + Apart, false, Transit.RailTop);
            yield return course.On(Transit.Coach, gone, false, Transit.RailTop);
            yield return course.On(Transit.Engine, gone - Apart, true, Transit.RailTop);
        }
    }

    // For the tests: the middle of each train.
    internal IEnumerable<(int home, double x, double y)> Where => _trains.Select(t => (t.Home, t.On.At(t.Far).x, t.On.At(t.Far).y));
}
