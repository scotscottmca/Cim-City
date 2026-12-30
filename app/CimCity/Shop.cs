using System;
using System.Collections.Generic;
using System.Linq;

// Where the shelves of a shop stand, as in the private repository's shops.json: x, z and degrees of each, how many are always there, where a
// product goes on one (x, y, z), where boxes go on the floor (x, z), and how high the shelves are. In metres from the middle of the plot, with the
// front towards -z. In a building that's Near the view moves in to what's picked, because it's too small from outside.
sealed record Trade(string Rack, double[][] At, int Always, double[][] Slots, double[][] Floor, double Top, bool Near);

// A product, or a box: where the middle of its foot is, how it's turned, and which instances it stands for. Group is -1 for one that has some of several small groups.
sealed record Good(int Model, float X, float Y, float Z, float Degrees, IReadOnlyList<int> Who, int Group);

// The inside of a class with 100 instances or more: a product for each of them, in the shop or the warehouse it is on the map (#85). The building, its
// furniture and the places of the shelves were laid out by hand. What stands on them is decided here, because it's never the same. No Godot here.
sealed class Shop : Interior
{
    const int Kinds = 11;   // of products

    readonly int[] _of;     // the good of each instance
    readonly Trade _trade;

    public string? By { get; }
    public IReadOnlyList<Group> Groups { get; }
    public IReadOnlyList<Good> Goods { get; }
    public IReadOnlyList<(float X, float Z, float Degrees)> Shelves { get; }
    public int Each { get; } = 1;       // how many instances a box stands for
    public int OnTheFloor { get; }
    public int Stand { get; }           // the model of a shelf
    public bool IsWarehouse => _trade.Rack == "rack";
    public bool IsBig => _trade.Near;
    public int GoodOf(int who) => _of[who];

    public static int Holds(Model on) => on.Trade is { } t ? t.At.Length * t.Slots.Length : 0;

    // The building as it is on the map, in parts.
    public static IReadOnlyList<Fitting> Outside(Model on) => [new(Art.Of(on.Name + "-stay"), Part.Stays), new(Art.Of(on.Name + "-front"), Part.Front), new(Art.Of(on.Name + "-roof"), Part.Roof)];

    // on is the building on the map, and by the property that they're sorted by.
    public Shop(Model on, Crowd crowd, string? by)
    {
        (_trade, By, Groups, _of) = (on.Trade!, by, crowd.Groups(by), new int[crowd.Residents.Count]);
        Parts = [new(Art.Of(on.Name + "-in"), Part.Inside)];
        Stand = Art.Of(_trade.Rack);
        var goods = new List<Good>();
        int[] kinds = IsWarehouse ? [Art.Of("crate-1"), Art.Of("crate-2")] : [.. Enumerable.Range(1, Kinds).Select(n => Art.Of($"good-{n}"))];
        var (off, look) = (Art.Of("good-off"), Art.Of("good-look"));

        // On the floor, by the way in: what's worth a look.
        var group = new int[_of.Length];
        for (var g = 0; g < Groups.Count; g++) foreach (var i in Groups[g].Members) group[i] = g;
        var floor = Enumerable.Range(0, _of.Length).Where(i => crowd.Look[i]).Take(_trade.Floor.Length).ToList();
        for (var n = 0; n < floor.Count; n++) goods.Add(new(look, (float)_trade.Floor[n][0], IsWarehouse ? .04f : .075f, (float)_trade.Floor[n][1], n * 37 % 40 - 20, [floor[n]], group[floor[n]]));
        OnTheFloor = floor.Count;

        // The rest on the shelves, group by group, and in each the ones that are off come last. When there are too many for a box each, a box stands for more of them.
        var left = floor.ToHashSet();
        var rest = Groups.Select((g, n) => (Group: n, Who: g.Members.Where(i => !left.Contains(i)).OrderBy(i => crowd.Off[i]).ToList())).Where(g => g.Who.Count > 0).ToList();
        var holds = Holds(on);
        while (Needed() > holds) Each *= 10;
        int Needed() => rest.Where(g => g.Who.Count >= Each).Sum(g => (g.Who.Count + Each - 1) / Each) + (rest.Where(g => g.Who.Count < Each).Sum(g => g.Who.Count) + Each - 1) / Each;
        var stacks = rest.Where(g => g.Who.Count >= Each).ToList();
        if (rest.Where(g => g.Who.Count < Each).SelectMany(g => g.Who).ToList() is { Count: > 0 } small) stacks.Add((-1, small));

        // A group starts on a board of its own for as long as there's room to spare.
        var (at, slots) = (0, _trade.Slots.Length);
        var board = _trade.Slots.TakeWhile(s => s[1] == _trade.Slots[0][1]).Count();
        var spare = Math.Min(holds, Math.Max(_trade.Always, (int)Math.Ceiling(Needed() * 1.15 / slots)) * slots) - Needed();
        for (var s = 0; s < stacks.Count; s++)
        {
            var (g, who) = stacks[s];
            var gap = (board - at % board) % board;
            if (who.Count > Each && gap <= spare) (at, spare) = (at + gap, spare - gap);
            foreach (var some in who.Chunk(Each))
            {
                var (shelf, slot) = (_trade.At[at / slots], _trade.Slots[at++ % slots]);
                var (x, z) = Turned(slot[0], slot[2], shelf[2]);
                goods.Add(new(some.All(i => crowd.Off[i]) ? off : kinds[s % kinds.Length], (float)(shelf[0] + x), (float)slot[1], (float)(shelf[1] + z), (float)shelf[2], some, g));
            }
        }
        Shelves = [.. _trade.At.Take(Math.Max(_trade.Always, (at + slots - 1) / slots)).Select(s => ((float)s[0], (float)s[1], (float)s[2]))];
        Goods = goods;
        for (var n = 0; n < goods.Count; n++) foreach (var i in goods[n].Who) _of[i] = n;
    }

    // Counterclockwise from above, as Godot turns.
    static (double X, double Z) Turned(double x, double z, double degrees)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        return (x * cos + z * sin, z * cos - x * sin);
    }

    // Where the sign of some instances points: over the middle one of the products they're in.
    public (float X, float Y, float Z) SignOf(IReadOnlyList<int> who)
    {
        var all = who.Select(i => _of[i]).Distinct().Order().ToList();
        if (all.Where(n => n >= OnTheFloor).ToList() is { Count: > 0 } shelved) all = shelved;
        var good = Goods[all[all.Count / 2]];
        return (good.X, good.Y < .1f ? good.Y + .5f : all.Count == 1 ? good.Y + .3f : (float)_trade.Top, good.Z);
    }

    // The least x, y and z of what some instances are in, then the most, with some room round it.
    public double[] Around(IReadOnlyList<int> who)
    {
        var all = who.Select(i => Goods[_of[i]]).ToList();
        return [all.Min(g => g.X) - 1.5, 0, all.Min(g => g.Z) - 1, all.Max(g => g.X) + 1.5, all.Max(g => g.Y) + .6, all.Max(g => g.Z) + .5];
    }
}
