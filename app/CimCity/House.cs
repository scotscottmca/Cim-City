using System;
using System.Collections.Generic;
using System.Linq;

// A model of a building taken apart. What becomes of it when the user goes in: it stays, the front or the roof goes away, or it's only there inside.
enum Part { Stays, Front, Roof, Inside }

// A cardboard box, and where the middle of its foot is, in metres from the middle of the house. Degrees are counterclockwise from above.
readonly record struct Box(int Model, float X, float Y, float Z, float Degrees);

// The inside of a class with one to four instances: a furnished room for each of them, in the house it is on the map (#85).
// Every piece was placed by hand in the private repository's house.json. Only the boxes depend on what's in there. No Godot here.
sealed class House : Interior
{
    public const int Most = 4;
    public static bool Fits(int instances) => instances is >= 1 and <= Most;

    // The house as it is on the map, in parts.
    public static IReadOnlyList<Fitting> Outside(Model on) => [new(Art.Of($"shell-{on.Scheme}"), Part.Stays), new(Art.Of($"front-{on.Scheme}"), Part.Front), new(Art.Of($"roof-{on.Scheme}"), Part.Roof)];

    // on is the house on the map.
    public House(Model on, string name, IReadOnlyList<Resident> residents)
    {
        var n = residents.Count;
        if (!Fits(n)) throw new ArgumentException($"{n} residents don't fit in a house");
        var parts = Outside(on).ToList();
        if (n > 1) parts.Add(new(Art.Of($"inner-{on.Scheme}-{n}"), Part.Inside));   // one resident has no walls inside
        var rooms = Art.Of($"rooms-{n}");
        parts.Add(new(rooms, Part.Inside));
        (Parts, Rooms) = (parts, Art.Models[rooms].Places!);
        int[] kinds = [Art.Of("box-a"), Art.Of("box-b")];
        Boxes = [.. residents.SelectMany((r, who) => Rooms[who].Boxes.Take((int)Math.Round((Disk.Of(name, r)?.Full ?? 0) * 10, MidpointRounding.AwayFromZero))).Select(b => new Box(kinds[(int)b[4]], (float)b[0], (float)b[1], (float)b[2], (float)b[3]))];
    }
}
