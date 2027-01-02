// The clock and the choices in Settings that change the light over the city (#144). They apply at once, unlike 3D or 2D.
using System;
using System.IO;
using System.Runtime.InteropServices;
using Godot;

public partial class Main
{
    internal static Func<DateTime> Clock = WindowsClock;   // the tests change it

    // Asked of Windows itself: .NET remembers the time zone that it started in.
    internal static DateTime WindowsClock()
    {
        GetLocalTime(out var t);
        return new(t.Year, t.Month, t.Day, t.Hour, t.Minute, t.Second);
    }
    [DllImport("kernel32.dll")] static extern void GetLocalTime(out SystemTime time);
    struct SystemTime { public ushort Year, Month, WeekDay, Day, Hour, Minute, Second, Milliseconds; }

    double _looked;

    // Looked at every second, and not awaited: the clock can jump, and the PC can sleep.
    void WatchClock(double delta)
    {
        if ((_looked += delta) < 1) return;
        LookAtClock();
    }

    void LookAtClock()
    {
        _looked = 0;
        if (_saved != null) return;   // it's as light there as it was
        _city.SetDay(Daylight.IsDay(Settings.Hours, Clock()));
    }

    void SetUpLight()
    {
        var hours = GetNode<OptionButton>("%Hours");
        foreach (var name in new[] { "Follow the clock", "Always day", "Always night" }) hours.AddItem(name);   // in the order of Hours
        hours.ItemSelected += n => { if (!Keep(() => Settings.Save((Hours)n))) hours.Select((int)Settings.Hours); LookAtClock(); };
        _dialog.AboutToPopup += () => hours.Select((int)Settings.Hours);
    }

    bool Keep(Action save)
    {
        try { save(); _view.EmitSignal(OptionButton.SignalName.ItemSelected, _view.Selected); return true; }   // the hint is about 3D and 2D again
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _hint.Text = $"Couldn't save: {e.Message}"; return false; }
    }
}
