// Day and night over the city (#144): how much light there is, and the fade from one to the other. Inside a building it's always as by day.
using System;
using Godot;

public partial class CityView
{
    const float Dusk = 1.5f;   // in seconds: how long the fade takes

    float _day = 1, _dayGoal = 1;
    CanvasModulate? _tint;   // over everything in 2D

    internal float Day => _day;
    internal bool Fading => _day != _dayGoal;
    // What the 2D city is tinted with now. Whatever is drawn over the finished picture needs the same.
    internal Color Tint => Of(Daylight.Of(_day, AsItLooks).Tint);

    internal bool InSteps => _half || Still;   // nothing fades
    bool Built => _camera != null || _above != null;

    static Color Of(Tone t) => new(t.R, t.G, t.B);

    // It fades to the other one, unless Windows is set to show no animations, the processor has to draw or the city isn't there yet.
    internal void SetDay(bool day)
    {
        _dayGoal = day ? 1 : 0;
        if (Built && !InSteps || !Fading) return;
        _day = _dayGoal;
        if (Built) Relight();
    }

    void Fade(double delta)
    {
        if (!Fading) return;
        _day = Mathf.MoveToward(_day, _dayGoal, (float)delta / Dusk);
        Relight();
    }

    void Relight()
    {
        Shine();
        Redraw();
    }

    // The roof comes off, and it's as light as by day: a dark room means something else.
    float Within => _house == null ? 0 : Ease((_time - Flight) / (Opened - Flight));

    void Shine()
    {
        if (_tint != null) _tint.Color = Tint;
        if (_light == null) return;
        var now = Daylight.Of(Daylight.Between(_day, 1, Within), AsItLooks);
        (_light.LightEnergy, _light.LightColor, _light.ShadowOpacity) = (now.Sun, Of(now.SunColour), now.Shadow);
        (_air!.BackgroundColor, _air.AmbientLightColor, _air.AmbientLightEnergy) = (Of(now.Back), Of(now.AmbientColour), now.Ambient + .15f * Openness);   // the walls keep much of the sun out of the rooms
    }
}
