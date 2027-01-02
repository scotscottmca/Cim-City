// The taxi tour (#86, statements 31 to 33): the ride, the panel that says where it's going, and the ways to end it.
using System;
using System.IO;
using System.Linq;
using Godot;

public partial class Main
{
    internal Tour? Tour { get; private set; }
    internal double Riding { get; private set; }   // for how long, in seconds
    Building _fare = null!;                        // where to
    int _shown = -1;                               // whose sign is up
    (string name, string sign, Vector2 at, float height)[] _signs = [];

    // What was chosen in the search. It's also what Enter does the next time, after a restart too (statement 31).
    void Go(Building b, Travel travel)
    {
        if (travel != Settings.Travel)
        {
            try { Settings.Save(travel); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log.Write($"the way there couldn't be saved: {e.Message}"); }
        }
        if (travel == Travel.Direct || !TakeTour(b)) GoDirect(b);
    }

    bool TakeTour(Building b)
    {
        if (City is not { } city || Tour.Plan(city, (_city.Middle.X, _city.Middle.Y, _city.Wide), b, _city.Still) is not { } tour) return false;
        _finder.Close();
        if (_inside.Visible) ComeOut();
        LeaveMetro();
        GetNode<Control>("%Sign").Hide();
        (Tour, Riding, _fare, _shown) = (tour, 0, b, -1);
        _signs = [.. tour.Stops.Select(s => SignOf(city, s))];
        // It's counted by the time the taxi is there, if that can be done.
        if (_census != null) _census.Middle = (b.At.X, b.At.Y);
        GetNode<Label>("%To").Text = $"Taxi to {_signs[^1].name}";
        var path = GetNode<HFlowContainer>("%Path");
        foreach (var l in path.GetChildren()) { path.RemoveChild(l); l.QueueFree(); }
        for (var n = 0; n < _signs.Length; n++)
        {
            if (n > 0) path.AddChild(Word("›"));
            path.AddChild(Word(_signs[n].name));
        }
        // On one line where there's room for that.
        var wide = path.GetChildren().Cast<Control>().Sum(l => l.GetCombinedMinimumSize().X + path.GetThemeConstant("h_separation"));
        path.CustomMinimumSize = new Vector2(Math.Min(wide, _city.Size.X - 60), 0);
        Show(-1);
        var trip = GetNode<Control>("%Trip");
        trip.Show();
        trip.ResetSize();
        _city.Leave(tour.Rank);
        _city.GrabFocus();
        _log.Write($"a tour of {tour.Length:F0} s, {tour.Stops.Count} stops");
        return true;

        static Label Word(string text)
        {
            var name = new Label { Text = text };
            name.AddThemeFontSizeOverride("font_size", 14);
            return name;
        }
    }

    // What a stop's sign says, and the place it's over, in tiles.
    (string, string, Vector2, float) SignOf(CityMap city, Stop s)
    {
        var (place, district) = _homes[_fare];
        Vector2 at = new(s.At.X, s.At.Y);
        switch (s.Kind)
        {
            case StopAt.Root: return ("root", $"root\nThe top of WMI: {Count(city.Settlements.Count, "namespace", "namespaces")}, {Count(_homes.Count, "class", "classes")}", at, Art.Models[Art.Of("gate")].Height);
            case StopAt.Namespace: return (place.Town.Path, $"{place.Town.Path}\n{Count(place.Town.Classes.Count, "class", "classes")} in {Count(place.Districts.Count, "district", "districts")}", at, Art.Models[Art.Of("gate")].Height);
            case StopAt.District:
                var board = Scenery.Board(city, s.At);
                return (district.Name, $"{district.Name}\n{Count(district.Buildings.Count, "class", "classes")}", new(board.X, board.Y), Art.Models[board.Model].Height);
            default: return (Names.Friendly(_fare.Class), Named(_fare.Class), new(_fare.At.X, _fare.At.Y), Art.Models[Scenery.House(_fare, _city.SizeOf(_fare)).Model].Height);
        }
    }

    // The sign of the stop that the taxi is at, and its name in the panel.
    void Show(int stop)
    {
        _shown = stop;
        var names = GetNode("%Path").GetChildren().Cast<Label>().Where((_, n) => n % 2 == 0).ToList();
        for (var n = 0; n < names.Count; n++) names[n].AddThemeColorOverride("font_color", new Color(n == stop ? "#ffc14d" : n < stop ? "#ffffff" : "#b0b0b0"));
        if (stop < 0) _city.PointOut(null, default, 0);
        else _city.PointOut(_signs[stop].sign, _signs[stop].at, _signs[stop].height);
    }

    // The next moment of the ride. The taxi, or null when there's no tour.
    Piece? Drive(double delta)
    {
        if (Tour is not { } tour) return null;
        Riding += delta * Hurry;
        var now = tour.At(Riding);
        _city.Ride(now);
        if (now.Stop != _shown) Show(now.Stop);
        if (Riding < tour.Length) return now.Taxi;
        var b = _fare;
        EndTour();
        Arrive(b, false);
        return null;
    }

    // It's over, or the user has had enough: the view stays where it is.
    void EndTour()
    {
        if (Tour == null) return;
        Tour = null;
        GetNode<Control>("%Trip").Hide();
        _city.Leave(null);
        Follow();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Tour == null && !_city.Underground || !e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        if (Tour != null) EndTour(); else LeaveMetro();
    }
}
