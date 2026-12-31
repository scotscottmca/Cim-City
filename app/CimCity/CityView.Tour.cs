// The view during the taxi tour (#86): it follows the taxi, and the stop it's at has a sign.
using Godot;

public partial class CityView
{
    Piece? _left;      // the taxi that has left its rank
    bool _riding;
    (Vector2 at, float height)? _sight;
    internal bool Still;   // Windows is set to show no animations

    // The next taxi leaves its rank, or it's back when the tour is over.
    internal void Leave(Rank? rank)
    {
        var before = _left;
        _left = rank == null ? null : LastOf(rank);
        _riding = rank != null;
        foreach (var p in new[] { before, _left }) if (p is { } taxi && _blocks.TryGetValue(BlockAt(taxi.X, taxi.Y), out var block)) DrawBlock(block);
        if (rank == null) PointOut(null, default, 0);
        Redraw();
    }

    static Piece LastOf(Rank rank) => System.Linq.Enumerable.Last(Scenery.Rank(rank));

    // The user isn't moving the map here, so nobody is told. It's drawn together with the taxi, in Move.
    internal void Ride(Shot shot)
    {
        if (Indoors) Settle();
        (Middle, Wide) = (new Vector2(shot.X, shot.Y), shot.Wide);
    }

    // The sign over a place on the map, this high up, or none.
    internal void PointOut(string? text, Vector2 at, float height)
    {
        _sight = text == null ? null : (at, height);
        Sight.Text = text ?? "";
        PutUpSight();
    }

    void PutUpSight()
    {
        if (_sight is not { } s || Indoors || Wide > 40) { Sight.Visible = false; return; }   // from higher up it would only be in the way
        var (top, size) = (_threeD ? On(s.at, s.height) : On(s.at + new Vector2(0, -.45f)), Sight.GetCombinedMinimumSize());
        if (!(Sight.Visible = new Rect2(Vector2.Zero, Size).HasPoint(top))) return;
        Sight.Size = size;
        Sight.Position = (top - new Vector2(size.X / 2, size.Y + 8)).Clamp(new Vector2(4, 4), (Size - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
    }
}
