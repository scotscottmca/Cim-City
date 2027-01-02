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
// pictures are lit already, so there it's the Tint they're drawn in. Haze, clouds and rain go over the finished picture of either, from 0 to 1. No Godot here.
readonly record struct Daylight(float Sun, Tone SunColour, float Shadow, float Ambient, Tone AmbientColour, Tone Back, Tone Tint, Tone HazeColour, float Haze, float Clouds, float Rain)
{
    public static bool IsDay(Hours choice, DateTime now) => choice switch { Hours.Day => true, Hours.Night => false, _ => now.Hour is >= 7 and < 19 };

    static readonly Tone Grass = new(.4f, .64f, .286f), White = new(1, 1, 1), Moonlit = new(.45f, .53f, .78f);

    // What each sky leaves of the light, in the order of Sky, and what it puts over the city.
    readonly record struct Air(float Sun, float Shadow, float Ambient, Tone Tint, Tone HazeColour, float Haze, float Clouds, float Rain);
    static readonly Air[] Skies =
    [
        new(1, 1, 1, White, new(.72f, .77f, .83f), 0, 0, 0),
        new(.75f, .75f, 1, new(.9f, .92f, .95f), new(.72f, .77f, .83f), .07f, .34f, 0),
        new(.65f, .5f, .95f, new(.95f, .9f, .78f), new(.63f, .54f, .37f), .32f, 0, 0),
        new(.35f, .35f, .8f, new(.68f, .74f, .84f), new(.3f, .36f, .45f), .2f, .36f, 1)
    ];

    // day is from 0, at night, to 1. sky is the number of a Sky, or between two of them while it changes. adds is for the Compatibility renderer: it adds
    // the sun to the finished picture, where the same light counts for far more.
    public static Daylight Of(float day, float sky, bool adds)
    {
        var (from, part) = (Math.Clamp((int)sky, 0, Skies.Length - 2), 0f);
        part = Math.Clamp(sky - from, 0, 1);
        var (a, b) = (Skies[from], Skies[from + 1]);
        float S(Func<Air, float> of) => Between(of(a), of(b), part);
        float M(float night, float noon) => Between(night, noon, day);
        // The night is dark enough as it is: a sky takes half as much from it. Its haze is as dark as the rest.
        float Left(float share) => Between(1, share, M(.5f, 1));
        var tint = Tone.Between(Moonlit, White, day) * Tone.Between(White, Tone.Between(a.Tint, b.Tint, part), M(.5f, 1));
        return new((adds ? M(.05f, .14f) : M(.2f, .75f)) * Left(S(s => s.Sun)), Tone.Between(new(.62f, .76f, 1), new(1, .965f, .91f), day), M(.7f, 1) * S(s => s.Shadow),
            M(.26f, .38f) * Left(S(s => s.Ambient)), Tone.Between(new(.6f, .74f, 1), new(.894f, .925f, .957f), day), Grass * tint, tint,
            Tone.Between(a.HazeColour, b.HazeColour, part) * Tone.Between(new(.34f, .38f, .48f), White, day), S(s => s.Haze) * M(.75f, 1), S(s => s.Clouds) * M(.7f, 1), S(s => s.Rain));
    }

    public static float Between(float a, float b, float u) => a + (b - a) * u;
}
