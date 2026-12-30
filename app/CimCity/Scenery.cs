using System.Collections.Generic;
using System.Linq;

// One model on the map: which, its quarter turns clockwise, and where its middle is, in tiles.
readonly record struct Piece(int Model, int Turn, float X, float Y);

// What stands where, for the 3D and the 2D city alike. No Godot here.
static class Scenery
{
    static readonly int Pavement = Art.Of("pavement"), Bush = Art.Of("bush"), Fence = Art.Of("fence"), Barrier = Art.Of("barrier"), Beacon = Art.Of("beacon"), Cone = Art.Of("cone");
    static readonly int[] Trees = [Art.Of("tree-a"), Art.Of("tree-b"), Art.Of("tree-c")];

    public static Piece Road(CityMap map, Cell c)
    {
        var ways = 0;
        for (var w = 0; w < 4; w++) if (map.Roads.Contains(c + Cell.Ways[w])) ways |= 1 << w;
        var (model, turn) = Art.Road(ways);
        return new Piece(model, turn, c.X, c.Y);
    }

    // The computer's tower has one size, whatever its class counts.
    static int Of(Building b, int size) => b.Tower && Art.Computer is { } tower ? tower : Art.Building(b.Class, size);

    // The front faces the street. Town blocks stand on pavement, houses and shops on grass.
    // A building that opens never has its front on the far side, where nobody could see in: it faces the street or the other way.
    public static Piece House(Building b, int size)
    {
        var (model, way) = (Of(b, size), System.Array.IndexOf(Cell.Ways, b.Front - b.At));
        return new(model, Art.Models[model].InView != null && way < 2 ? way + 2 : way, b.At.X, b.At.Y);
    }
    public static Piece? Ground(Building b, int size) => Art.Models[Of(b, size)] is { Band: < 4, Flats: null } or { Trade: not null } or { Narrow: not null } ? null : new Piece(Pavement, 0, b.At.X, b.At.Y);

    // A fence or roadworks just inside the edge of these plots, but not between two of them (statement 17).
    public static IEnumerable<Piece> Around(IReadOnlyCollection<Cell> cells, Mark mark)
    {
        const float edge = .455f;
        foreach (var c in cells)
            for (var w = 0; w < 4; w++)
            {
                if (cells.Contains(c + Cell.Ways[w])) continue;
                Cell way = Cell.Ways[w], along = way.Turned();
                Piece At(int model, int turn, float far) => new(model, turn % 4, c.X + way.X * edge + along.X * far, c.Y + way.Y * edge + along.Y * far);
                if (mark == Mark.Fence) { yield return At(Fence, w, -.235f); yield return At(Fence, w, .235f); continue; }
                yield return At(Barrier, w + 1, -.23f);
                yield return At(Beacon, w + 1, 0);
                yield return At(Barrier, w + 1, .23f);
                yield return At(Cone, 0, edge);
            }
    }

    // The half of the road in front of a building, closed while a crew works there. The crew's truck stands in the middle.
    public static IEnumerable<Piece> Site(Building b)
    {
        Cell way = b.At - b.Front, along = way.Turned();
        var w = System.Array.IndexOf(Cell.Ways, way);
        Piece At(int model, int turn, float to, float far) => new(model, turn % 4, b.Front.X + way.X * to + along.X * far, b.Front.Y + way.Y * to + along.Y * far);
        foreach (var end in new[] { -.42f, .42f })
        {
            yield return At(Barrier, w, .2f, end);
            yield return At(Beacon, w, .4f, end);
            yield return At(Cone, 0, -.02f, end);
        }
        yield return At(Cone, 0, -.02f, 0);
    }

    // A few trees and a bush, a corner of the plot each, and always the same ones in the same park.
    public static IEnumerable<Piece> Park(Cell c)
    {
        var dice = new Dice(Dice.Seed(2, c.ToString()));
        var free = dice.Next(4);
        for (var n = 0; n < 4; n++)
        {
            if (n == free) continue;
            float x = (n % 2 == 0 ? -.24f : .24f) + (float)(dice.Share() - .5) * .08f, y = (n < 2 ? -.24f : .24f) + (float)(dice.Share() - .5) * .08f;
            yield return new Piece(n == (free + 1) % 4 ? Bush : Trees[dice.Next(3)], dice.Next(4), c.X + x, c.Y + y);
        }
    }
}
