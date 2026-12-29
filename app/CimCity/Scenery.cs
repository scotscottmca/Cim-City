using System.Collections.Generic;

// One model on the map: which, its quarter turns clockwise, and where its middle is, in tiles.
readonly record struct Piece(int Model, int Turn, float X, float Y);

// What stands where, for the 3D and the 2D city alike. No Godot here.
static class Scenery
{
    static readonly int Pavement = Art.Of("pavement"), Bush = Art.Of("bush");
    static readonly int[] Trees = [Art.Of("tree-a"), Art.Of("tree-b"), Art.Of("tree-c")];

    public static Piece Road(CityMap map, Cell c)
    {
        var ways = 0;
        for (var w = 0; w < 4; w++) if (map.Roads.Contains(c + Cell.Ways[w])) ways |= 1 << w;
        var (model, turn) = Art.Road(ways);
        return new Piece(model, turn, c.X, c.Y);
    }

    // The front faces the street. Town blocks stand on pavement, houses on grass.
    public static Piece House(Building b, int band) => new(Art.Building(b.Class, band), 0, 0, 0);
    public static Piece? Ground(Building b, int band) => band < 4 ? null : new Piece(Pavement, 0, b.At.X, b.At.Y);

    // A few trees and a bush, a corner of the plot each, and always the same ones in the same park.
    public static IEnumerable<Piece> Park(Cell c)
    {
        yield break;
    }
}
