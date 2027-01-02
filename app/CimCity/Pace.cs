using System;

// How long to wait between two draws of what moves by itself, where the processor draws (statement 51). It follows the app's own share of the processor: over
// the goal it waits longer, well under it less long. What the user does, such as dragging the map, is always drawn at once and doesn't wait for this.
sealed class Pace
{
    public const double Goal = .08, Longest = 2;   // statement 51's target is .1 in view, of all cores
    double _gap;
    (double now, double used)? _last;

    public const double Ride = .04;

    // The user asked for a ride with the taxi, and the view goes with it: that doesn't wait either.
    public double Gap(double least, bool riding = false) => riding ? Ride : Math.Clamp(_gap, least, Longest);

    // Told about once a second: the time, and the processor time the app has used so far over the number of cores, both in seconds.
    public void Told(double now, double used)
    {
        if (_last is { } last && now > last.now)
        {
            var share = (used - last.used) / (now - last.now);
            if (share > Goal) _gap = Math.Min(Longest, Math.Max(_gap, .05) * Math.Min(2, share / Goal));
            else if (share < Goal * .7) _gap = _gap < .05 ? 0 : _gap * .8;
        }
        _last = (now, used);
    }

    public void Forget() => _last = null;
}
