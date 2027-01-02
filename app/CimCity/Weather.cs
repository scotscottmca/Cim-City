using System;

enum Sky { Clear, Cloudy, Smog, Storm }

// What the processor and the memory of the device look like over the city (statement 61), and the same in words. No Godot here.
sealed class Weather
{
    public const int Dry = 90;   // in percent: from here on the water tower runs dry
    const int Stays = 5;         // in percent: a sky clears up only when the load is this far under where it began, so it doesn't flicker

    public Sky Sky { get; private set; }
    public Load? Load { get; private set; }
    public Weather() { }
    public Weather(Sky sky, Load? load) => (Sky, Load) = (sky, load);   // as it was (#91)
    string? _problem;
    int _high;   // how many readings in a row were high enough for a storm

    // How full the water tower is, from 0 to 1: that's the free memory. Null when nobody knows.
    public float? Water => Load is { } l ? (float)Math.Clamp(1 - l.Used / 100, 0, 1) : null;

    public void Take(Load? load, string? problem)
    {
        (Load, _problem) = (load, problem);
        var cpu = Percent(load?.Cpu ?? 0);   // as it's written, so that the words and the sky agree
        _high = cpu >= 90 ? _high + 1 : 0;
        var (now, then) = (Of(cpu, _high > 1), Of(cpu + Stays, Sky == Sky.Storm));
        Sky = load == null ? Sky.Clear : now > Sky ? now : then < Sky ? then : Sky;
    }
    static Sky Of(int cpu, bool storms) => cpu switch { >= 90 when storms => Sky.Storm, >= 50 => Sky.Smog, >= 20 => Sky.Cloudy, _ => Sky.Clear };

    // Back from the background: until the next reading the words would be old. The sky and the water stay for that moment.
    public void Wait() => (Load, _problem, _high) = (null, null, 0);

    static int Percent(double share) => (int)Math.Round(share, MidpointRounding.AwayFromZero);

    public string Text => Load is { } l ? $"{Sky}: CPU {Percent(l.Cpu)}%, memory {Memory(l)}" : Unknown("The weather");
    public string Tower => $"Water tower\nThe water is the memory that's free\n{(Load is { } l ? Memory(l) : Unknown("The level"))}";

    string Unknown(string what) => _problem == null ? $"{what} isn't known yet" : $"{what} isn't known: the processor and the memory couldn't be read ({_problem.Trim()})";

    static string Memory(Load l)
    {
        static string Gb(long bytes) => $"{bytes / (double)(1L << 30):N1}";
        return $"{Percent(l.Used)}% used ({Gb(l.Memory - l.Free)} of {Gb(l.Memory)} GB){(Percent(l.Used) >= Dry ? ", the water tower is running dry" : "")}";
    }
}
