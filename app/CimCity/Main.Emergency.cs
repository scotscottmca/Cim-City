// The emergency services (#90, statements 24 to 28) and the garbage collection (statement 63): what they find, where they drive, and what the user is told about it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Main
{
    internal static Looks Looks = Looks.Windows;   // the tests change it, and how fast the patrol goes round
    internal static double Pace = 1;

    Emergency? _emergency;
    Garbage _garbage = null!;
    Patrol? _patrol;
    Alarms? _alarms;
    Button? _summary;
    readonly Looks _looks = Looks;
    readonly Troubles _troubles = new();
    readonly System.Collections.Concurrent.ConcurrentQueue<Action<Troubles>> _reports = [];
    IReadOnlyList<Trouble> _listed = [];   // all that's wrong, as the list has it
    string _state = "";                    // what else the list says
    readonly HashSet<(Ill, string, bool, DateTime)> _logged = [];
    double _stocked;
    internal IReadOnlyList<Trouble> Wrongs => _listed;
    internal Emergency? Emergency => _emergency;
    internal Garbage Garbage => _garbage;

    // Once there's a city for them to drive in.
    void LookForTrouble()
    {
        (_emergency, _garbage) = (new(City!), new(City!));
        _patrol = new Patrol(_looks, _log.Write) { Pace = Pace };
        var restarts = new RestartWatch(_looks.Hold);
        _watching.Add(s => _troubles.Report("restarts", restarts.Look(s, _looks.Clock())));
        _moving.Add(Respond);

        _summary = Inside.Edged(new Button { Name = "Summary", Text = "Looking for emergencies...", TooltipText = "What the emergency services are out for, and what you could do about it" });
        var bar = GetNode<Button>("%Settings");
        bar.GetParent().AddChild(_summary);
        bar.GetParent().MoveChild(_summary, bar.GetIndex());
        _alarms = new Alarms { Name = "Alarms" };
        GetNode("%Under").GetParent().AddChild(_alarms);
        _summary.Pressed += () => { if (_alarms.Visible) _alarms.Close(); else { _finder.Close(); _alarms.Open(); } };
        _alarms.Closed += () => _summary!.GrabFocus();
        _alarms.Chosen += t =>
        {
            if (_emergency.BuildingOf(t) is not { } b) return;
            EndTour();
            if (_inside.Visible) ComeOut();   // the list stays open, for the next one
            _city.Look(new Vector2(b.At.X, b.At.Y), 14);
            PutUpSign(b, null);
        };
        _ = Patrolling();

        async Task Patrolling()
        {
            try { await Task.Run(() => _patrol.Run(_reports.Enqueue, _stop.Token)); }
            catch (OperationCanceledException) { }   // the window has closed
            catch (Exception e) { _log.Write($"emergencies: nobody looks for trouble any more: {e}"); }
        }
    }

    // The next moment of everyone who's out, and what was found meanwhile.
    List<Piece> Respond(double delta)
    {
        var news = _reports.Count > 0;
        while (_reports.TryDequeue(out var report)) report(_troubles);
        if (news || (_stocked += delta) > 1) { _stocked = 0; TakeStock(); }
        _emergency!.Advance(delta);
        _garbage.Advance(delta, b => { _city.Clear(b); _homes.Remove(b); });
        _city.Flash([.. _emergency.Out.Select(c => (c.Trip.Vehicle, new Color(c.Duty == Duty.Police ? "#2f6bff" : "#ff2a1a")))], delta);
        return [.. _emergency.Out.Select(c => c.Trip.Vehicle), .. _garbage.Out.Select(r => r.Trip.Vehicle)];
    }

    void TakeStock()
    {
        var now = _troubles.Now(_looks.Clock());
        var patients = _emergency!.Patients.Select(t => t.Key).ToHashSet();
        var state = $"{_troubles.Looked} {string.Join("|", _troubles.Unseen)} {string.Join("|", patients.Order())}";
        if (now.SequenceEqual(_listed) && state == _state) return;
        (_listed, _state) = (now, state);
        _emergency.Attend(now);
        int Of(Duty duty) => now.Count(t => t.Duty == duty);
        _summary!.Text = now.Count > 0 ? string.Join(" · ", Alarms.Services.Select(s => $"{s.Value.name} {Of(s.Key):N0}")) : _troubles.Looked ? "No emergencies" : "Looking for emergencies...";
        foreach (var t in now)
            if (_logged.Add((t.Kind, t.Who, t.Service, t.Since))) _log.Write($"emergency: {Alarms.Services[t.Duty].name}: {t.Kind}: {t.Who}: {t.Says}");
        _alarms!.List(now, _troubles.Unseen, t => _emergency.BuildingOf(t) is not { } b ? ("This city has no building for it.", false)
            : ($"{(patients.Contains(t.Key) ? "The patient is in hospital. " : "")}{Names.Friendly(b.Class)} ({b.Class})", true));
    }

    // What a sign says about a building where something is wrong.
    string Wrong(Building b) => _emergency == null || _saved != null ? "" : Wrong(_emergency.At(b));
    static string Wrong(IReadOnlyList<Trouble> all)
    {
        const int most = 3;
        var lines = all.Take(most).Select(t => Whole($"{Alarms.Services[t.Duty].name}: {t.Title}", $"{t.Who}: {t.Says}"));
        return string.Concat(lines.Select(l => "\n" + l)) + (all.Count > most ? $"\nand {all.Count - most:N0} more, in the list at the bottom" : "");
    }

    // A vehicle, a building that's boarded up, or one of the services' own. False when the pointer is on none of those.
    bool PutUpOwnSign(Building? b)
    {
        if (_emergency == null && _saved == null || _city.Pointer is not { } on) return false;
        string? text = null;
        if (b != null && City!.Removed.Contains(b)) text = $"{Named(b.Class)}\nThis class was deleted. {(_saved == null ? "A garbage truck takes its building away." : $"Its building was still there {Then}")}";
        else if (_saved == null && _city.VehicleAt(on) is var n and >= 0 && n < _emergency!.Out.Count)
        {
            var call = _emergency.Out[n];
            var there = _emergency.At(call.Building, call.Duty);
            var (name, to) = (call.Duty switch { Duty.Police => "Police car", Duty.Hospital => "Ambulance", _ => "Fire engine" }, Names.Friendly(call.Building.Class));
            text = $"{name}\n{(call.Trip.Standing ? $"At {to}" : !call.Trip.Leaving ? $"On its way to {to}" : call.Duty == Duty.Hospital ? "Taking the patient to hospital" : "On its way back")}{Wrong(there)}";
        }
        else if (b == null && _city.CellAt(on) is var cell && City!.Sights.Services.FirstOrDefault(s => s.Plot == cell) is { } service)
            text = service.Duty switch
            {
                Duty.Police => "Police station\nFor what's stuck: programs that don't respond, and services that stay in starting or stopping",
                Duty.Fire => "Fire station\nFor trouble with hardware: devices, disks, heat and batteries",
                Duty.Garbage => "Garbage depot\nFor the buildings of classes that were deleted",
                Duty.Hospital => $"Hospital\nFor services and programs that failed{(_saved != null ? "" : $"\n{Count(_emergency!.Patients.Count, "patient", "patients")}{Wrong(_emergency.Patients)}")}",
                _ => null
            };
        if (text == null) return false;
        var sign = GetNode<Control>("%Sign");
        sign.GetNode<Label>("Text").Text = text;
        sign.Show();
        return true;
    }

    // ---------- a class was deleted ----------

    // Nothing of it can be found or chosen any more, and its building is boarded up until the garbage truck has been. City.Removed keeps it.
    internal void Remove(Building b)
    {
        if (City is not { } city || _emergency == null || !_homes.TryGetValue(b, out var home) || !city.Removed.Add(b)) return;
        if (_awaited == b) _awaited = null;
        if (Tour != null && _fare == b) EndTour();
        if (_visited == b) ComeOut();
        _census!.Forget(b);
        var size = _city.SizeOf(b);
        _crews!.Call(b, size, size);   // none has to come any more
        _tallies.Remove(b);
        _finder.Forget(b);
        if (_region.GetRoot().GetChildren().FirstOrDefault(r => r.GetText(0) == home.place.Town.Path) is { } town && town.GetChildren().FirstOrDefault(r => r.GetMetadata(0).AsString() == b.Class) is { } row)
        {
            var before = Count(town.GetChildCount(), "class", "classes");
            row.Free();
            if (town.GetText(1).StartsWith(before, StringComparison.Ordinal)) town.SetText(1, Count(town.GetChildCount(), "class", "classes") + town.GetText(1)[before.Length..]);
        }
        CountAgain();
        _city.Board(b);
        _garbage.Call(b);
        _emergency.Attend(_listed);
        _log.Write($"{home.place.Town.Path}:{b.Class} was deleted: its building goes");
    }
}
