using System;
using System.Collections.Generic;
using System.Linq;

// A model of a house taken apart. What becomes of it when the user goes in: it stays, or the roof lifts off, or the front goes down.
enum Part { Stays, Front, Roof }

// A cardboard box, and where the middle of its foot is, in metres from the middle of the house. Degrees are counterclockwise from above.
readonly record struct Box(int Model, float X, float Y, float Z, float Degrees);

// The inside of a class with one to four instances: a furnished room for each of them, in the house it is on the map (#85).
// Every piece was placed by hand in the private repository's house.json. Only the boxes depend on what's in there. No Godot here.
sealed class House
{
    public const int Most = 4;
    public static bool Fits(int instances) => instances is >= 1 and <= Most;

    public IReadOnlyList<(int Model, Part Part)> Parts { get; }
    public IReadOnlyList<Place> Rooms { get; }   // in the order of the residents
    public IReadOnlyList<Box> Boxes { get; }

    // on is the house on the map.
    public House(Model on, string name, IReadOnlyList<Resident> residents)
    {
        var n = residents.Count;
        if (!Fits(n)) throw new ArgumentException($"{n} residents don't fit in a house");
        var parts = new List<(int, Part)> { (Art.Of($"shell-{on.Scheme}"), Part.Stays), (Art.Of($"front-{on.Scheme}"), Part.Front), (Art.Of($"roof-{on.Scheme}"), Part.Roof) };
        if (n > 1) parts.Add((Art.Of($"inner-{on.Scheme}-{n}"), Part.Stays));   // one resident has no walls inside
        var rooms = Art.Of($"rooms-{n}");
        parts.Add((rooms, Part.Stays));
        (Parts, Rooms) = (parts, Art.Models[rooms].Places!);
        int[] kinds = [Art.Of("box-a"), Art.Of("box-b")];
        Boxes = [.. residents.SelectMany((r, who) => Rooms[who].Boxes.Take((int)Math.Round((Disk.Of(name, r)?.Full ?? 0) * 10, MidpointRounding.AwayFromZero))).Select(b => new Box(kinds[(int)b[4]], (float)b[0], (float)b[1], (float)b[2], (float)b[3]))];
    }
}
