// Day and night (#144) and the weather (#143) over the city. Both change the same light, and here it's put where it shines. What moves, the clouds and the
// rain, is in a layer over the finished picture, so the city isn't drawn again for it. Inside a building it's always a clear day.
using System;
using Godot;

public partial class CityView
{
    const float Dusk = 1.5f;       // in seconds: how long it takes to change
    const double Breath = 1 / 15.0;  // in seconds: how often the clouds and the rain move
    internal static double Hold = 10;   // in seconds: how long a sky and a water level stay without a graphics card. The tests change it

    float _day = 1, _dayGoal = 1, _sky, _skyGoal, _skyFrom;
    double _blown, _sat = 1000;
    bool _stale;             // the water has another level than the picture shows
    float _wind;             // in seconds
    CanvasModulate? _tint;   // over everything in 2D
    readonly ColorRect _weather = new() { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
    ShaderMaterial? _over;

    internal float Day => _day;
    internal float Sky => _sky;
    internal bool Fading => _day != _dayGoal || _sky != _skyGoal;
    internal int Blows { get; private set; }   // how often the clouds or the rain have moved
    internal bool WeatherShows => _weather.Visible && _weather.Size == Size;
    // What the 2D city is tinted with now. Whatever is drawn over the finished picture needs the same.
    internal Color Tint => Of(Daylight.Of(_day, _sky, AsItLooks).Tint);

    static Color Of(Tone t) => new(t.R, t.G, t.B);
    Color Untinted => Tint is var t ? new Color(1 / t.R, 1 / t.G, 1 / t.B) : default;   // for the metro, which is as bright at night: the tint is over all of the city
    internal bool InSteps => _half || Still;   // nothing fades
    bool Built => _camera != null || _above;

    // It fades to the other one, unless Windows is set to show no animations, the processor has to draw or the city isn't there yet.
    internal void SetDay(bool day)
    {
        _dayGoal = day ? 1 : 0;
        if (Built && !Still && !_half || _day == _dayGoal) return;
        _day = _dayGoal;
        if (Built) Relight();
    }

    // The same. Without a graphics card it's a step at a time, each some seconds after the last: the processor's load goes up and down all day, and the city
    // would be drawn for most of it.
    internal void SetSky(Sky sky, bool asked = false)
    {
        if (asked) _sat = Hold;   // the user turned it on or off, and is waiting for it
        if (_skyGoal == (int)sky) return;
        (_skyFrom, _skyGoal) = (_sky, (int)sky);
        if (Built && (!Still || _half)) return;   // in Fade
        _sky = _skyGoal;
        if (Built) Relight();
    }

    void Fade(double delta)
    {
        Blow(delta);
        if (_half)
        {
            if ((_sat += delta) < Hold || !Fading && !_stale) return;
            (_sat, _stale, _sky) = (0, false, _skyGoal);
            Relight();
            return;
        }
        if (!Fading) return;
        _day = Mathf.MoveToward(_day, _dayGoal, (float)delta / Dusk);
        _sky = Mathf.MoveToward(_sky, _skyGoal, (float)delta / Dusk * Math.Abs(_skyGoal - _skyFrom));
        Relight();
    }

    void Relight()
    {
        Shine();
        Redraw();
    }

    // The roof comes off, and it's as light as on a clear day: a dark room means something else.
    float Within => _house == null ? 0 : Ease((_time - Flight) / (Opened - Flight));

    void Shine()
    {
        if (_tint != null) _tint.Color = Tint;
        _dimmed?.Modulate = Tint;
        _below?.Modulate = Untinted;
        Cover();
        if (_light == null) return;
        var now = Daylight.Of(Daylight.Between(_day, 1, Within), _sky * (1 - Within), AsItLooks);
        (_light.LightEnergy, _light.LightColor, _light.ShadowOpacity) = (now.Sun, Of(now.SunColour), now.Shadow);
        (_air!.BackgroundColor, _air.AmbientLightColor, _air.AmbientLightEnergy) = (Of(now.Back), Of(now.AmbientColour), now.Ambient + .15f * Openness);   // the walls keep much of the sun out of the rooms
    }

    // ---------- over the finished picture ----------

    void SetUpWeather()
    {
        AddChild(_weather);
        MoveChild(_weather, 0);   // under every sign
        _weather.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    void Cover()
    {
        var now = Daylight.Of(_day, _sky, AsItLooks);
        _weather.Visible = Within < 1 && now.Haze + now.Clouds + now.Rain > 0;
        if (!_weather.Visible) return;
        if (_over == null)
        {
            _weather.Material = _over = new ShaderMaterial { Shader = new Shader { Code = Skyward } };
            using var noise = new FastNoiseLite { Seed = 7, Frequency = .018f, FractalOctaves = 4 };
            using var image = noise.GetSeamlessImage(256, 256);
            image.GenerateMipmaps();
            _over.SetShaderParameter("noise", ImageTexture.CreateFromImage(image));
        }
        _over.SetShaderParameter("haze", new Color(now.HazeColour.R, now.HazeColour.G, now.HazeColour.B, now.Haze));
        _over.SetShaderParameter("clouds", now.Clouds);
        _over.SetShaderParameter("rain", now.Rain);
        _over.SetShaderParameter("dusk", .45f + .55f * _day);
        _over.SetShaderParameter("strength", 1 - Within);
    }

    // The clouds are over a place on the ground, and stay there while the user moves the map. So the layer has to know what the picture shows.
    void AimWeather()
    {
        if (!_weather.Visible || Size.X < 1) return;
        var (from, way, right, down) = (Vector3.Up, new Vector3(), new Vector3(), new Vector3());
        if (_threeD || Indoors)
        {
            // Every sight line starts at the camera, and its direction changes evenly over the picture.
            var (view, half) = (_camera!.GlobalBasis, MathF.Tan(Mathf.DegToRad(Lens / 2)));
            from = _camera.GlobalPosition;
            right = view.X * 2 * half;
            down = -view.Y * 2 * half * Size.Y / Size.X;
            way = -view.Z - (right + down) / 2;
        }
        else
        {
            var (a, b) = (Ground(Vector2.Zero), Ground(Size));
            (way, right, down) = (new Vector3(a.X, -1, a.Y), new Vector3(b.X - a.X, 0, 0), new Vector3(0, 0, b.Y - a.Y));
        }
        _over!.SetShaderParameter("from", from);
        _over.SetShaderParameter("way", way);
        _over.SetShaderParameter("right", right);
        _over.SetShaderParameter("down", down);
        _over.SetShaderParameter("size", Size);
    }

    // Without a graphics card the whole window would be drawn by the processor every time, so there the clouds and the rain stand still.
    void Blow(double delta)
    {
        if (!_weather.Visible || Still || _half || (_blown += delta) < Breath) return;
        _wind += (float)_blown;
        _blown = 0;
        Blows++;
        _over!.SetShaderParameter("time", _wind);
    }

    const string Skyward = """
        shader_type canvas_item;
        render_mode blend_premul_alpha, unshaded;
        uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
        uniform vec4 haze;
        uniform float clouds;
        uniform float rain;
        uniform float dusk;
        uniform float strength;
        uniform float time;
        uniform vec3 from;
        uniform vec3 way;
        uniform vec3 right;
        uniform vec3 down;
        uniform vec2 size;
        float rand(float n) { return fract(sin(n * 12.9898) * 43758.5453); }
        // Streaks this many pixels apart, each with a pace of its own.
        float streaks(vec2 p, float apart, float tall, float pace) {
            p.x += p.y * 0.2;
            float n = floor(p.x / apart), r = rand(n);
            float y = fract(p.y / tall - time * pace * (0.8 + 0.4 * r) + r * 7.0);
            float x = abs(fract(p.x / apart) - 0.2 - 0.6 * rand(n + 0.5)) * apart;
            return smoothstep(0.84, 0.99, y) * step(y, 0.995) * smoothstep(1.1, 0.3, x);
        }
        void fragment() {
            vec3 look = way + right * UV.x + down * UV.y;
            vec2 at = from.xz - look.xz * (from.y / look.y);
            float cloud = texture(noise, at / 64.0 + vec2(time * 0.006, time * 0.003)).r * 0.6 + texture(noise, at / 23.0 + vec2(time * 0.011, time * 0.004)).r * 0.4;
            // Each over the one before: the shadow of the clouds, the haze, and the rain.
            vec4 c = vec4(0.0, 0.0, 0.0, clouds * smoothstep(0.42, 0.62, cloud));
            float h = haze.a * (0.8 + 0.4 * cloud);
            c = c * (1.0 - h) + vec4(haze.rgb, 1.0) * h;
            if (rain > 0.0) {
                vec2 p = UV * size;
                float r = rain * (0.42 * streaks(p, 13.0, 260.0, 3.2) + 0.26 * streaks(p + 5.0, 8.0, 170.0, 2.6));
                c = c * (1.0 - r) + vec4(vec3(0.8, 0.87, 0.97) * dusk, 1.0) * r;
            }
            COLOR = c * strength;
        }
        """;
}
