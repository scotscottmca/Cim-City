// The weather (#143): the processor's load as the sky, and free memory as the water in the tower. The line at the bottom of the window says the same in words.
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Main
{
    internal static Func<Counters> Counters = Meter.Windows;             // the tests change these two
    internal static TimeSpan Glance = Meter.Pace;
    readonly Meter _meter = new(Counters) { Every = Glance };
    readonly ConcurrentQueue<(Load? load, string? problem)> _readings = [];
    Weather _weather = new();   // or that of the saved city that's open
    Label _says = null!;
    bool _failed, _atTower;

    void SetUpWeather()
    {
        _says = GetNode<Label>("%Weather");
        SayWeather();
        var on = GetNode<CheckButton>("%WeatherOn");
        on.Toggled += yes => { if (yes != Settings.Weather && !Keep(() => Settings.Save(yes))) on.SetPressedNoSignal(Settings.Weather); ShowSky(true); };
        _dialog.AboutToPopup += () => on.SetPressedNoSignal(Settings.Weather);
    }

    void StartWeather()
    {
        _ = Task.Run(() => _meter.Run((load, problem) => _readings.Enqueue((load, problem)), _stop.Token));
    }

    void TakeReadings()
    {
        if (_readings.IsEmpty) return;
        while (_readings.TryDequeue(out var r))
        {
            if (r.problem != null && !_failed) _log.Write($"the processor and the memory couldn't be read: {r.problem}");
            _failed = r.problem != null;
            _weather.Take(r.load, r.problem);
        }
        ShowWeather();
    }

    // Back from the background: what the line says would be old.
    void WaitForWeather()
    {
        _readings.Clear();
        _weather.Wait();
        SayWeather();
    }

    void SayWeather() => _says.Text = _says.TooltipText = _saved == null ? _weather.Text : _weather.Load == null ? "The weather wasn't known when the city was saved" : $"{_weather.Text}, when the city was saved";

    void ShowWeather()
    {
        SayWeather();
        ShowSky();
        _city.Fill(_weather.Water);
        PutUpTower();
    }

    void ShowSky(bool asked = false) => _city.SetSky(Shown, asked);
    Sky Shown => Settings.Weather ? _weather.Sky : Sky.Clear;

    // The sign over the city, while the pointer is at the water tower.
    void PutUpTower()
    {
        if (!_atTower || Tour != null) return;
        var sign = GetNode<Control>("%Sign");
        sign.Visible = true;
        sign.GetNode<Label>("Text").Text = _saved == null ? _weather.Tower : _weather.Load == null ? $"Water tower\nThe water is the memory that's free\nThe level wasn't known {Then}" : $"{_weather.Tower}\nThat was {Then}";
    }
}
