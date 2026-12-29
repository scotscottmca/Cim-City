using System;
using System.Security.Cryptography;
using System.Text;

// Chance that comes out the same on every launch: seeded from the device, and the same on every version of .NET, which
// System.Random doesn't promise.
sealed class Dice(ulong seed)
{
    ulong _state = seed;

    // The one place the machine ID goes (statement 15). It's hashed with CimCity's own salt, and only the result leaves here.
    public static ulong Device(string machineGuid) =>
        BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes("CimCity city layout 1|" + machineGuid.Trim().ToLowerInvariant())));

    // A seed of its own for each name, so that one settlement's dice never depend on another's.
    public static ulong Seed(ulong seed, string name)
    {
        var h = seed ^ 14695981039346656037;
        foreach (var c in name) h = (h ^ char.ToLowerInvariant(c)) * 1099511628211;
        return Mix(h);
    }

    static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }

    public int Next(int below) => (int)(Mix(_state += 0x9E3779B97F4A7C15) % (ulong)below);
    public int Next(int from, int to) => from + Next(to - from + 1);   // to is included
    public double Share() => Next(1 << 30) / (double)(1 << 30);
}
