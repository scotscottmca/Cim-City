readonly record struct Cell(int X, int Y)
{
    public static readonly Cell[] Ways = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
    public static Cell operator +(Cell a, Cell b) => new(a.X + b.X, a.Y + b.Y);
    public static Cell operator -(Cell a, Cell b) => new(a.X - b.X, a.Y - b.Y);
}
