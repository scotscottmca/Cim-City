using System;

// What the user chose for day and night (statement 62). The order is the order of the list in Settings.
enum Hours { Clock, Day, Night }

// A colour as it looks on the screen, from 0 to 1.
readonly record struct Tone(float R, float G, float B)
{
    public static Tone Between(Tone a, Tone b, float u) => new(Daylight.Between(a.R, b.R, u), Daylight.Between(a.G, b.G, u), Daylight.Between(a.B, b.B, u));
    public static Tone operator *(Tone a, Tone b) => new(a.R * b.R, a.G * b.G, a.B * b.B);
}

// The light over the city: the sun or the moon and how dark its shadows are, the light from everywhere else, and what's behind the city, for 3D. In 2D the
// pictures are lit already, so there it's the Tint they're drawn in. No Godot here.
readonly record struct Daylight(float Sun, Tone SunColour, float Shadow, float Ambient, Tone AmbientColour, Tone Back, Tone Tint)
{
    public static bool IsDay(Hours choice, DateTime now) => choice switch { Hours.Day => true, Hours.Night => false, _ => now.Hour is >= 7 and < 19 };

    static readonly Tone Grass = new(.4f, .64f, .286f), White = new(1, 1, 1), Moonlit = new(.45f, .53f, .78f);

    // day is from 0, at night, to 1. adds is for the Compatibility renderer: it adds the sun to the finished picture, where the same light counts for far more.
    public static Daylight Of(float day, bool adds)
    {
        float M(float night, float noon) => Between(night, noon, day);
        return new(adds ? M(.05f, .14f) : M(.2f, .75f), Tone.Between(new(.62f, .76f, 1), new(1, .965f, .91f), day), M(.7f, 1),
            M(.26f, .38f), Tone.Between(new(.6f, .74f, 1), new(.894f, .925f, .957f), day), Grass * Tone.Between(Moonlit, White, day), Tone.Between(Moonlit, White, day));
    }

    public static float Between(float a, float b, float u) => a + (b - a) * u;
}
