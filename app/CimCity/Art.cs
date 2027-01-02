using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

// One model of the art folder, from models.json, which tools/art/bake-app.mjs fills in. Room is for the inside of a building, in
// metres, and those are in rooms.json. A house that opens has the number of its colour Scheme, and InView: the box, in metres, that has to be in view
// when it's open. A block of flats has its number of entrances and of storeys in Flats. A shop is for UpTo so many instances, and Trade is where its shelves stand. SameAs is the
// model whose file it shares, in other colours. Narrow is for a tower on a square:
// from this height in metres, it's only from this x and z to that x and z. The rest of what's in that file is the record of each model (statement 68, docs/kenney-models.md).
sealed record Model(string Name, string? Texture, double[] Size, double Low, double Scale, int Cell, int? Band, string? Joins, Dictionary<string, string>? Paint, bool Cut = false, double[]? Far = null, bool Room = false, int? Scheme = null, double[]? InView = null, Place[]? Places = null, int[]? Flats = null, string? SameAs = null, int? UpTo = null, Trade? Trade = null, double[]? Narrow = null)
{
    public float Height => (float)(Size[1] * Scale);
    // How high its middle is. A block of flats has a lawn, which the pavement would hide if the block didn't stand on top of it.
    public float Rise => (float)(-Low * Scale) + (Flats != null ? Art.Models[Art.Of("pavement")].Height : 0);
    // Whether a point this far from the middle of its plot, and this high, is in the model or over it. Only a narrow one needs to know its turn.
    public bool Covers(double x, double y, double height = 0, int turn = 0)
    {
        if (Narrow is not { } n || height / Scale + Low <= n[0]) return Math.Max(Math.Abs(x), Math.Abs(y)) <= Math.Max(Size[0], Size[2]) * Scale / 2;
        for (; turn > 0; turn--) (x, y) = (y, -x);
        return x >= n[1] * Scale && y >= n[2] * Scale && x <= n[3] * Scale && y <= n[4] * Scale;
    }
}

// A resident's room: its floor, or all of it in a flat (the least x, y and z, then the most), the spot its sign points at, and where up to ten boxes go: x, y, z, degrees and
// which of the two kinds. In metres from the middle of the building, whose front is towards -z.
sealed record Place(double[] Room, double[] Sign, double[][] Boxes);

// Which model stands for what. The files are inside the app itself.
static class Art
{
    public static readonly IReadOnlyList<Model> Models = [.. Listed("models.json"), .. typeof(Art).Assembly.GetManifestResourceInfo("art/rooms.json") != null ? Listed("rooms.json") : []];
    static List<Model> Listed(string file) => JsonSerializer.Deserialize<List<Model>>(File(file), JsonSerializerOptions.Web)!;

    public static byte[] File(string name)
    {
        using var from = typeof(Art).Assembly.GetManifestResourceStream("art/" + name) ?? throw new FileNotFoundException($"art/{name} isn't in the app");
        using var to = new MemoryStream();
        from.CopyTo(to);
        return to.ToArray();
    }

    public static int Of(string name) => Index[name];
    public static int? Find(string name) => Index.TryGetValue(name, out var n) ? n : null;
    static readonly Dictionary<string, int> Index = Models.Select((m, n) => (m.Name, n)).ToDictionary(m => m.Name, m => m.n);

    // Only the licensed models have rooms: a build without them shows a class's residents in the panel alone.
    public static readonly bool HasRooms = Index.ContainsKey("rooms-1");

    // The computer's tower. Only the licensed models have one: without it, the computer's building is like any other.
    public static readonly int? Computer = Index.TryGetValue("computer", out var tower) ? tower : null;

    // The sizes a building can have, each from a number of instances, and its models. They're the eight bands of statement 13, but where a band
    // is blocks of flats or shops, there's a size for each of them, so that it has room for everyone.
    static readonly (int From, int[] Models)[] Sizes = [.. new[] { 0, 1, 2, 5, 20, 100, 500, 2000 }.SelectMany((from, band) =>
    {
        var all = Enumerable.Range(0, Models.Count).Where(n => Models[n].Band == band).ToArray();
        if (Models[all[0]] is { Flats: null, UpTo: null }) return [(from, all)];
        var blocks = all.GroupBy(n => Models[n].UpTo ?? Flats.Holds(Models[n])).OrderBy(g => g.Key).ToList();
        return blocks.Select((g, n) => (n == 0 ? from : blocks[n - 1].Key + 1, g.ToArray()));
    })];
    public const int Top = 2000;   // counting further changes nothing
    public static int From(int size) => Sizes[size].From;   // the fewest instances it's for
    public static int Size(int instances) => Array.FindLastIndex(Sizes, s => instances >= s.From);

    // The size for a building that has one already. It shrinks only once the count is a tenth below its size's edge, so that a
    // count that hovers there leaves it alone.
    public static int Size(int instances, int now) => Size(instances) is var size && size < now && instances >= Sizes[now].From * .9 ? now : size;

    // How many instances are shown in a building of this size, or none where there's no way in yet (#85). Of the biggest classes that's not all of them.
    public const int Most = 50000;
    public static int Holds(int size) => Sizes[size].From switch { 0 => 0, < 5 => House.Most, _ => size + 1 < Sizes.Length ? Sizes[size + 1].From - 1 : Most };
    public static bool IsCrowd(int size) => Sizes[size].From >= 100;   // too many for a room each

    public static readonly float Tallest = Models.Where(m => m.Band != null || m.Narrow != null).Max(m => m.Height);

    // A class keeps its own of a size's models in every size: its name chooses.
    public static int Building(string name, int size) => Sizes[size].Models[Dice.Seed(1, name) % (ulong)Sizes[size].Models.Length];

    // The road piece that opens exactly these ways (bit 0 north, then east, south and west), and its quarter turns clockwise.
    static readonly (int model, int turn)[] Roads = Enumerable.Range(0, 16).Select(ways =>
        (from n in Enumerable.Range(0, Models.Count) where Models[n].Joins != null from turn in Enumerable.Range(0, 4) where Opens(n, turn) == ways select (n, turn))
            .DefaultIfEmpty((Index["road-end"], 0)).First()).ToArray();
    public static (int model, int turn) Road(int ways) => Roads[ways];

    public static int Opens(int model, int turn) => Models[model].Joins!.Sum(c => 1 << ("NESW".IndexOf(c) + turn) % 4);
}
