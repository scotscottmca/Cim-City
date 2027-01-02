using System.Collections.Generic;
using System.Linq;

// One model on the map: which, its quarter turns clockwise, and where its middle is, in tiles. What moves can be turned a little further, in radians, and what
// stands on a pavement is that much higher up.
readonly record struct Piece(int Model, int Turn, float X, float Y, float Round = 0, float Up = 0);

// What stands where, for the 3D and the 2D city alike. No Godot here.
static class Scenery
{
    static readonly int Pavement = Art.Of("pavement"), Bush = Art.Of("bush"), Fence = Art.Of("fence"), Barrier = Art.Of("barrier"), Beacon = Art.Of("beacon"), Cone = Art.Of("cone"),
        Taxi = Art.Of("taxi"), Shelter = Art.Of("shelter"), Bench = Art.Of("bench"), Lamp = Art.Of("lamp"), Over = Art.Of("gate"), Sign = Art.Of("board"), Scaffold = Art.Of("scaffold"), Crane = Art.Of("crane");
    static readonly float Kerb = Art.Models[Pavement].Height;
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

    // Over the front of the building of a class that was deleted, until the garbage truck takes it away.
    public static IEnumerable<Piece> Boards(Building b) => Art.Find("boards") is { } boards ? [new(boards, (System.Array.IndexOf(Cell.Ways, b.Front - b.At) + 2) % 4, b.At.X, b.At.Y)] : Around([b.At], Mark.Roadworks);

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

    // A building site: half the road is closed as soon as it opens. When the crew is there the scaffold goes up, a lift at a time, with a crane beside it.
    public static IEnumerable<Piece> Work(Site s, int size)
    {
        var at = s.Building.At;
        foreach (var p in Site(s.Building)) yield return p;
        if (s.Bare) foreach (var (x, y) in new[] { (-.4f, -.4f), (.4f, -.4f), (.4f, .4f), (-.4f, .4f) }) yield return new Piece(Cone, 0, at.X + x, at.Y + y);
        if (!s.AtWork) yield break;
        var high = Art.Models[Scaffold].Height;
        var lifts = System.Math.Ceiling(Art.Models[Of(s.Building, size)].Height / high);
        for (var n = 0; n < lifts && n <= s.Worked; n++) yield return new Piece(Scaffold, 0, at.X, at.Y, 0, n * high);
        Cell way = at - s.Building.Front, along = way.Turned();
// Its arm is to the south in its file: over the building, from a foot at the edge of the road.
        yield return new Piece(Crane, (System.Array.IndexOf(Cell.Ways, way) + 2) % 4, s.Building.Front.X + way.X * .5f + along.X * .28f, s.Building.Front.Y + way.Y * .5f + along.Y * .28f);
    }

    // A taxi rank on a plot of its own (statement 32): a shelter, a bench and a lamp at the back, and two taxis at the front. The last one is the next to leave.
    public static IEnumerable<Piece> Rank(Rank r)
    {
        Cell out_ = r.Front - r.Plot, along = out_.Turned() * -1;
        var turn = System.Array.IndexOf(Cell.Ways, out_) + 2;   // they're for a street to the south
        Piece At(int model, int turned, float x, float y) => new(model, (turn + turned) % 4, r.Plot.X + along.X * x + out_.X * y, r.Plot.Y + along.Y * x + out_.Y * y, 0, Kerb);
        yield return At(Shelter, 0, -.05f, -.2f);
        yield return At(Bench, 0, .33f, -.22f);
        yield return At(Lamp, 0, -.42f, -.1f);
        yield return At(Taxi, 3, -.2f, .3f);
        yield return At(Taxi, 3, .17f, .3f);
    }
    public static Piece Paved(Cell plot) => new(Pavement, 0, plot.X, plot.Y);

    // One of the city's own buildings, towards its street.
    public static Piece? Of(Service s) => Art.Find(s.Duty switch { Duty.Water => "water-tower", Duty.Yard => "yard", Duty.Hospital => "hospital", Duty.Police => "police-station", Duty.Fire => "fire-station", _ => "garbage-depot" }) is { } model
        ? new(model, (System.Array.IndexOf(Cell.Ways, s.Front - s.Plot) + 2) % 4, s.Plot.X, s.Plot.Y, 0, Kerb) : null;

    // A traffic light on each corner of a crossroads. Both sets' models face west in their files, and ANIMPIC's has an arm that reaches to its right from the
    // post, so each stands across the crossroads from the cars it's for, on their left. The cars that wait right next to it have the same light.
    static Piece Post(Cell c, int heading)
    {
        Cell ahead = Cell.Ways[heading], left = ahead.Turned() * -1;
        var side = .47f - (float)(Art.Models[TrafficLight].Size[2] * Art.Models[TrafficLight].Scale) / 2;
        return new(TrafficLight, (heading + 3) % 4, c.X + ahead.X * .44f + left.X * side, c.Y + ahead.Y * .44f + left.Y * side);
    }
    public static IEnumerable<Piece> Lights(CityMap map, Cell c) => Traffic.HasLights(map, c) ? Enumerable.Range(0, 4).Select(w => Post(c, w)) : [];

    // Where the lamps are in those models, in their own measures: below each other at Kenney's, and beside each other on ANIMPIC's arm.
    public static IEnumerable<Lamp> Lamps(IEnumerable<(Cell at, Cell heading, Signal light)> lights)
    {
        var m = Art.Models[TrafficLight];
        foreach (var (at, heading, light) in lights)
        {
            var nth = (int)light - 1;   // from the one in the middle
            var post = Post(at, System.Array.IndexOf(Cell.Ways, heading));
            var (west, up, south) = m.Size[2] > 1 ? (0f, 4f, .58f - nth * .3f) : (.07f, .44f + nth * -.055f, 0f);
            float scale = (float)m.Scale, ahead = -west * scale, right = south * scale;
            Cell side = heading.Turned();
            yield return new(light, post.X + heading.X * ahead + side.X * right, post.Y + heading.Y * ahead + side.Y * right, up * scale);
        }
    }
    static readonly int TrafficLight = Art.Of("traffic-light");

    // Over the road into a namespace, with a post on each side. The free model runs the other way in its file.
    public static Piece Gate(CityMap map, Cell c) => new(Over, (map.Runs(c) == 1 ? 1 : 0) + (Art.Models[Over].Size[0] > Art.Models[Over].Size[2] ? 0 : 1) & 1, c.X, c.Y);

    // A district's board, on the pavement at the north or the east side of the road, towards the viewer.
    public static Piece Board(CityMap map, Cell c) => map.Runs(c) == 0 ? new(Sign, 0, c.X + .42f, c.Y - .3f, 0, Kerb) : new(Sign, 0, c.X + .3f, c.Y - .42f, 0, Kerb);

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
