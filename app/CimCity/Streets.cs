using System;
using System.Collections.Generic;
using System.Linq;

// One tile of the map: a road tile, or a plot for one building. Y grows to the south.
readonly record struct Cell(int X, int Y) : IComparable<Cell>
{
    public static readonly Cell[] Ways = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
    public static Cell operator +(Cell a, Cell b) => new(a.X + b.X, a.Y + b.Y);
    public static Cell operator -(Cell a, Cell b) => new(a.X - b.X, a.Y - b.Y);
    public static Cell operator *(Cell a, int n) => new(a.X * n, a.Y * n);
    public Cell Turned() => new(-Y, X);
    public override string ToString() => $"{X},{Y};";
    public int CompareTo(Cell o) => Y != o.Y ? Y.CompareTo(o.Y) : X.CompareTo(o.X);
}

// The streets of one settlement, grown outwards from its centre the way a town grows: each new street leaves an existing
// one, runs until it meets another or ends in a close, and keeps two plots between itself and the next. So no two
// blocks are alike, and every street can be reached from every other.
sealed class Streets
{
    public readonly HashSet<Cell> Roads = [];
    public readonly HashSet<Cell> Plots = [];   // next to a road
    readonly List<Cell> _order = [];
    readonly Dice _dice;
    readonly double _angle, _long, _bump, _phase;

    public Streets(Dice dice, int plots)
    {
        _dice = dice;
        (_angle, _long, _bump, _phase) = (dice.Share() * Math.PI, 1 + dice.Share() * .7, dice.Share() * .35, dice.Share() * 6.3);
        var way = Cell.Ways[dice.Next(4)];
        for (int n = -dice.Next(2, 5), end = dice.Next(2, 5); n <= end; n++) Lay(way * n);
        for (var tries = 0; Plots.Count < plots && tries < 2_000_000; tries++) Try();
    }

    void Lay(Cell c)
    {
        if (!Roads.Add(c)) return;
        _order.Add(c);
        Plots.Remove(c);
        foreach (var w in Cell.Ways) if (!Roads.Contains(c + w)) Plots.Add(c + w);
    }

    // How far out a place is. Not round: each settlement is longer one way, and bulges.
    public double Out(Cell c)
    {
        double x = c.X * Math.Cos(_angle) + c.Y * Math.Sin(_angle), y = c.Y * Math.Cos(_angle) - c.X * Math.Sin(_angle);
        return Math.Sqrt(x * x / _long + y * y * _long) * (1 + _bump * Math.Sin(3 * Math.Atan2(y, x) + _phase));
    }

    void Try()
    {
        var from = _order[_dice.Next(_order.Count)];
        for (var n = _dice.Next(6); n > 0; n--) { var c = _order[_dice.Next(_order.Count)]; if (Out(c) < Out(from)) from = c; }
        var way = Cell.Ways[_dice.Next(4)];
        // Not a step beside a street that leaves on the other side: that reads as a mistake, not as a crossroads.
        if (Roads.Contains(from - way + way.Turned()) || Roads.Contains(from - way - way.Turned())) return;
        var street = new List<Cell>();
        var met = Run(street, from, way, _dice.Next(4, 11));
        // A street that ends turns a corner now and then.
        if (!met && street.Count >= 3 && _dice.Next(3) == 0) met = Run(street, street[^1], _dice.Next(2) == 0 ? way.Turned() : way.Turned() * -1, _dice.Next(3, 7));
        if (street.Count < (met ? 2 : 3)) return;
        foreach (var c in street) Lay(c);
    }

    // Adds a straight run to the street, and says whether it met another one.
    bool Run(List<Cell> street, Cell from, Cell way, int length)
    {
        var at = from;
        for (var n = 0; ; n++)
        {
            var next = at + way;
            if (Roads.Contains(next)) return n > 0;
            // It doesn't stop just short of another street.
            if (n >= length && !Roads.Contains(next + way) && !Roads.Contains(next + way * 2)) return false;
            for (var k = 1; k <= 2; k++)
                foreach (var side in new[] { way.Turned() * k, way.Turned() * -k })
                    if (Roads.Contains(next + side) || (street.Count > 0 && next + side != at && street.Contains(next + side))) return false;
            street.Add(at = next);
        }
    }

    // A road out on each side of the settlement, straight from its outermost street to just past everything it has.
    public IReadOnlyList<Cell> OpenGates()
    {
        int west = Roads.Min(c => c.X) - 2, east = Roads.Max(c => c.X) + 2, north = Roads.Min(c => c.Y) - 2, south = Roads.Max(c => c.Y) + 2;
        var gates = new List<Cell>();
        foreach (var way in Cell.Ways)
        {
            int Far(Cell c) => c.X * way.X + c.Y * way.Y;
            var most = _order.Max(Far);
            var c = _order.Where(r => Far(r) == most).OrderBy(Out).ThenBy(r => r).First();
            do { c += way; Roads.Add(c); Plots.Remove(c); } while (c.X > west && c.X < east && c.Y > north && c.Y < south);
            gates.Add(c);
        }
        return gates;
    }
}
