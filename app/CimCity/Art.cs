using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

// One model of the art folder, from models.json, which tools/art/bake-app.mjs fills in. Room is for the inside of a building, in
// metres, and those are in rooms.json. A house that opens has the number of its colour Scheme, and InView: the box, in metres, that has to be in view
// when it's open. The rest of what's in that file is the record of each model (statement 68, docs/kenney-models.md).
sealed record Model(string Name, string? Texture, double[] Size, double Low, double Scale, int Cell, int? Band, string? Joins, Dictionary<string, string>? Paint, bool Cut = false, double[]? Far = null, bool Room = false, int? Scheme = null, double[]? InView = null, Place[]? Places = null)
{
    public float Height => (float)(Size[1] * Scale);
    // Whether a point this far from the middle of its plot, at any turn, is over the model.
    public bool Covers(double x, double y) => Math.Max(Math.Abs(x), Math.Abs(y)) <= Math.Max(Size[0], Size[2]) * Scale / 2;
}

// A resident's room: its floor (the least x, y and z, then the most), the spot its sign points at, and where up to ten boxes go: x, y, z, degrees and
// which of the two kinds. In metres from the middle of the house, whose front is towards -z.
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
    static readonly Dictionary<string, int> Index = Models.Select((m, n) => (m.Name, n)).ToDictionary(m => m.Name, m => m.n);

    // Only the licensed models have rooms: a build without them shows a class's residents in the panel alone.
    public static readonly bool HasRooms = Index.ContainsKey("rooms-1");

    // The eight size bands (statement 13), by number of instances.
    static readonly int[] From = [0, 1, 2, 5, 20, 100, 500, 2000];
    public const int Top = 2000;   // counting further changes nothing
    public static int Band(int instances) => Array.FindLastIndex(From, n => instances >= n);

    // The band for a building that stands in one already. It shrinks only once the count is a tenth below its band's edge, so that a
    // count that hovers there leaves it alone.
    public static int Band(int instances, int now) => Band(instances) is var band && band < now && instances >= From[now] * .9 ? now : band;

    public static readonly float Tallest = Models.Where(m => m.Band != null).Max(m => m.Height);

    // A band's models. A class keeps its own of them in every band: its name chooses.
    static readonly int[][] Buildings = Enumerable.Range(0, From.Length).Select(b => Enumerable.Range(0, Models.Count).Where(n => Models[n].Band == b).ToArray()).ToArray();
    public static int Building(string name, int band) => Buildings[band][Dice.Seed(1, name) % (ulong)Buildings[band].Length];

    // The road piece that opens exactly these ways (bit 0 north, then east, south and west), and its quarter turns clockwise.
    static readonly (int model, int turn)[] Roads = Enumerable.Range(0, 16).Select(ways =>
        (from n in Enumerable.Range(0, Models.Count) where Models[n].Joins != null from turn in Enumerable.Range(0, 4) where Opens(n, turn) == ways select (n, turn))
            .DefaultIfEmpty((Index["road-end"], 0)).First()).ToArray();
    public static (int model, int turn) Road(int ways) => Roads[ways];

    public static int Opens(int model, int turn) => Models[model].Joins!.Sum(c => 1 << ("NESW".IndexOf(c) + turn) % 4);
}
