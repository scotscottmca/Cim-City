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
    readonly Weather _weather = new();
    Label _says = null!;
    bool _failed, _atTower;

    void SetUpWeather()
    {
        _says = GetNode<Label>("%Weather");
        _says.Text = _says.TooltipText = _weather.Text;
        var on = GetNode<CheckButton>("%WeatherOn");
        on.Toggled += yes => { if (yes != Settings.Weather && !Keep(() => Settings.Save(yes))) on.SetPressedNoSignal(Settings.Weather); ShowSky(true); };
        _dialog.AboutToPopup += () => on.SetPressedNoSignal(Settings.Weather);
    }

    void StartWeather()
    {
        _city.Pointed += (b, closed) => { _atTower = b == null && closed == null && _city.IsAtTower; PutUpTower(); };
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
        _says.Text = _says.TooltipText = _weather.Text;
    }

    void ShowWeather()
    {
        _says.Text = _says.TooltipText = _weather.Text;
        ShowSky();
        _city.Fill(_weather.Water);
        PutUpTower();
    }

    void ShowSky(bool asked = false) => _city.SetSky(Settings.Weather ? _weather.Sky : Sky.Clear, asked);

    // The sign over the city, while the pointer is at the water tower.
    void PutUpTower()
    {
        if (!_atTower || Tour != null) return;
        var sign = GetNode<Control>("%Sign");
        sign.Visible = true;
        sign.GetNode<Label>("Text").Text = _weather.Tower;
    }
}
