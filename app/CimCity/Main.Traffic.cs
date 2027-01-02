// The traffic (#88): what the device does, as cars on the roads.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    internal static Wiring.Sources Wires = Wiring.Windows;   // the tests change it
    internal static Func<CityView, bool> StandsStill = city => city.Still;   // and this
    internal Traffic? Traffic { get; private set; }
    Activity? _activity;
    readonly System.Collections.Concurrent.ConcurrentQueue<Action<Activity>> _heard = [];

    void StartTraffic()
    {
        _activity = new Activity(City!, System.Environment.ProcessId, System.Environment.ProcessorCount);
        Traffic = new Traffic(City!) { Still = StandsStill(_city), Shut = () => _crews!.Closed };
        _watching.Add(s => { _activity.Take(s); Traffic.Flows = _activity.Flows; });
        var lit = 0.0;
        _moving.Add(delta =>
        {
            while (_heard.TryDequeue(out var hear)) hear(_activity);
            Traffic.Look(_city.Middle.X, _city.Middle.Y, _city.Wide);
            Traffic.Advance(delta);
            // A few times a second is often enough for a light that changes.
            if ((lit -= delta) <= 0) { lit = .2; _city.Show([.. Scenery.Lamps(Traffic.Lights)]); }
            return Traffic.Pieces;
        });
        var from = Wires;
        _ = Task.Run(() => Wiring.Run(from, () => _pulse.Paused, w => _heard.Enqueue(a => a.Take(w)), q => _heard.Enqueue(a => a.Asked(q)), _log.Write, _stop.Token));
    }

    void NoteChange(Building b, Tally now)
    {
        if (_tallies.TryGetValue(b, out var was) && was.Count is { } before && now.Count is { } after && before != after) _activity?.Changed(b, Math.Abs(after - before));
    }

    // A line for the sign of a building with much traffic.
    string Busy(Building b) => _saved == null && _activity?.Why(b) is { } why ? $"\n{why}" : "";
}
