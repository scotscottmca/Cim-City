using System;
using System.Collections.Generic;
using System.Linq;

// What stands inside a building, and where: the parts of the building itself, a room for each resident, and boxes. No Godot here.
abstract class Interior
{
    public IReadOnlyList<Fitting> Parts { get; protected init; } = [];
    public IReadOnlyList<Place> Rooms { get; protected init; } = [];   // in the order of the residents
    public IReadOnlyList<Box> Boxes { get; protected init; } = [];
    // The signs beside the floors of a building with too many residents to name them all at once.
    public IReadOnlyList<(string Text, float X, float Y, float Z)> Floors { get; protected init; } = [];
}

// A model of the inside, what becomes of it, and where it stands, in metres. The windows of a storey belong to the flats left and right of
// its stairs, by their numbers, or -1 where it has none. In a warm one somebody is at home. Flat
// is the number of the one that it's in, and of no other.
readonly record struct Fitting(int Model, Part Part, float X = 0, float Y = 0, float Z = 0, int Left = -1, int Right = -1, bool Warm = false, int Flat = -1);

// The inside of a class with 5 to 99 instances: a flat for each, in the block it is on the map (#85). A block is ANIMPIC's own, cut into
// entrances and storeys, and each entrance has stairs with a flat on both sides. A flat's number counts from the ground up, and from the
// viewer's left. The flats were furnished by hand in the private repository's flats.json: which one stands where is decided here.
sealed class Flats : Interior
{
    const float Middle = -2.1f;   // from the front wall to the middle of the plot, as in flats.json
    public const int Few = 2;     // entrances: with more, a sign for everyone wouldn't be readable
    static readonly string[] Lived = ["living", "kitchen", "bedroom", "study", "reading", "nursery", "dining", "guest", "gym", "flatshare"];
    const int Bare = 7, Colours = 8, Laundry = 9, Workroom = 10;   // how many there are, and the walls of the last two

    public int Spare { get; }
    public IReadOnlyList<int> Homes { get; }   // the number of each resident's flat
    public IReadOnlyList<bool> Lit { get; }    // of each flat

    public static int Holds(Model on) => on.Flats is [var units, var floors] ? 2 * units * floors : 0;
    static float Up(int floor) => floor == 0 ? 0 : 3.1f + 3 * (floor - 1);
    static float Across(int units, int unit) => units * 5 - 5 - unit * 10;
    static string Kind(int units, int unit) => units == 1 ? "one" : unit == 0 ? "left" : unit == units - 1 ? "right" : "mid";
    static string Storey(int floors, int floor) => floor == 0 ? "ground" : floor == 1 ? "first" : floor == floors - 1 || floor % 2 == 1 ? "third" : "second";

    // The block as it is on the map, in parts. bake.mjs puts them together in the same way.
    public static IReadOnlyList<Fitting> Outside(Model on)
    {
        var (units, floors) = (on.Flats![0], on.Flats[1]);
        var all = new List<Fitting>();
        for (var u = 0; u < units; u++)
        {
            var (kind, x) = (Kind(units, u), Across(units, u));
            all.AddRange([new(Art.Of($"part-{kind}-yard"), Part.Stays, x), new(Art.Of($"part-{kind}-garden"), Part.Front, x), new(Art.Of($"part-{kind}-roof"), Part.Stays, x, Up(floors))]);
            if (units == 2) all.Add(new(Art.Of($"part-{kind}-terrace"), Part.Stays, x, Up(floors)));
            for (var f = 0; f < floors; f++)
                foreach (var (name, part) in new[] { ("stay", Part.Stays), ("front", Part.Front) })
                    all.Add(new(Art.Of($"part-{kind}-{Storey(floors, f)}-{name}"), part, x, Up(f), 0, (f * units + u) * 2, (f * units + u) * 2 + 1));
        }
        return all;
    }

    // on is the block on the map. used says of each resident whether it's in use, or null when that can't be said.
    public Flats(Model on, string name, IReadOnlyList<bool?> used)
    {
        var (n, holds) = (used.Count, Holds(on));
        if (n < 1 || n > holds) throw new ArgumentException($"{n} residents don't fit in {holds} flats");
        var (units, floors) = (on.Flats![0], on.Flats[1]);
        var row = units * 2;
        Spare = holds - n;
        // The spare ones are the last on the ground floor, or all of it and the last on the next one.
        var spare = Enumerable.Range(0, holds).Where(s => (s / row + 1) * row <= Spare || s / row == Spare / row && s % row >= row - Spare % row).ToHashSet();
        Homes = [.. Enumerable.Range(0, holds).Where(s => !spare.Contains(s))];
        var who = new int[holds];
        Array.Fill(who, -1);
        for (var i = 0; i < n; i++) who[Homes[i]] = i;
        Lit = [.. who.Select(i => i >= 0 && used[i] != false)];

        var (parts, rooms, last) = (new List<Fitting>(), new Place[n], new int[holds]);
        for (var f = 0; f < floors; f++)
            for (var u = 0; u < units; u++)
            {
                var (x, y, first) = (Across(units, u), Up(f), f * row + u * 2);
                parts.Add(new(Art.Of($"part-{Kind(units, u)}-{Storey(floors, f)}-open"), Part.Inside, x, y, 0, first, first + 1));
                parts.Add(new(Art.Of(f % 2 == 0 ? "stairs-a" : "stairs-b"), Part.Inside, x, y));
                foreach (var (slot, side) in new[] { (first, "left"), (first + 1, "right") })
                {
                    var (mid, i, turn) = (x + (side == "left" ? 3 : -3), who[slot], slot % 2 == 0 ? "a" : "b");
                    var walls = 1 + (slot * 3 + slot / row) % Colours;
                    string inside;
                    last[slot] = -1;
                    if (i < 0) (walls, inside) = (Laundry, $"spare-{1 + slot % 2}");
                    else if (Lit[slot])
                    {
                        // Never the same as beside it, and as below it.
                        var k = (slot * 7 + slot / 3 * 5) % Lived.Length;
                        while (slot > 0 && last[slot - 1] == k || slot > 1 && last[slot - 2] == k || slot >= row && last[slot - row] == k) k = (k + 3) % Lived.Length;
                        last[slot] = k;
                        inside = $"home-{Lived[k]}-{turn}";
                    }
                    else if (name.Equals("Win32_DiskPartition", StringComparison.OrdinalIgnoreCase)) (walls, inside) = (Workroom, $"work-{1 + slot % 2}");
                    else inside = $"empty-{1 + slot % Bare}-{turn}";
                    parts.Add(new(Art.Of($"walls-{walls}-{side}"), Part.Inside, mid, y, 0, Warm: Lit[slot], Flat: slot));
                    parts.Add(new(Art.Of(inside), Part.Inside, mid, y, 0, Warm: Lit[slot], Flat: slot));
                    if (i >= 0) rooms[i] = new Place([mid - 2, y + .05, Middle, mid + 2, y + 2.9, Middle + 4], [mid, y + .3, Middle - .2], []);
                }
            }
        (Parts, Rooms) = (parts, rooms);
        if (units > Few)
            Floors = [.. Enumerable.Range(0, floors).Select(f => (f, all: Enumerable.Range(f * row, row).Select(s => who[s]).Where(i => i >= 0).ToList())).Where(f => f.all.Count > 0)
                .Select(f => (f.all.Count == 1 ? $"{f.all[0] + 1}" : $"{f.all[0] + 1} to {f.all[^1] + 1}", units * 5 + 1.6f, Up(f.f) + 1.4f, Middle))];
    }
}
