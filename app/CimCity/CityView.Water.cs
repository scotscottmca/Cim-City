// The water in the tower (#143): free memory. The tower's tank is open and empty, and the water is a model of its own that's drawn as high as its level, or in
// 2D, from straight above, as wide.
using System;
using System.Linq;
using Godot;

public partial class CityView
{
    Piece? _tower;
    float? _level;
    MultiMeshInstance3D? _deep;
    MultiMeshInstance2D? _wide;
    Vector2 _pointer;   // where it was last over the city

    internal float? Level => _level;
    internal Vector2? Tower => _tower is { } t ? new Vector2(t.X, t.Y) : null;
    internal bool IsAtTower => _tower is { } t && !Indoors && Over(t, _pointer);

    void FindTower(CityMap map)
    {
        if (Art.Find("water") != null && map.Sights.Services.FirstOrDefault(s => s.Duty == Duty.Water) is { } s) _tower = Scenery.Of(s);
    }

    // How full it is, from 0 to 1, or null when nobody knows, and then it shows no water. In steps of a fiftieth: memory is never still, and nobody would see less.
    internal void Fill(float? level)
    {
        if (level is { } l) level = MathF.Round(l * 50) / 50;
        if (level == _level) return;
        _level = level;
        Pour();
        if (_tower is not { } t || Indoors || Math.Abs(t.X - Middle.X) >= Wide || Math.Abs(t.Y - Middle.Y) >= Wide * 1.5f) return;
        if (_half) _stale = true; else Redraw();   // with the next step, in Fade
    }

    void Pour()
    {
        if (_tower is not { } at) return;
        var (model, u) = (Art.Of("water"), _level ?? 0);
        var m = Art.Models[model];
        if (_camera != null)
        {
            if (_deep == null) _port.AddChild(_deep = In3D(model, Many3D(model, 1)));
            _deep.Visible = u > 0 && !_away.Contains(at);
            var size = (float)m.Scale;
            // Its foot stays where it is in the tower.
            _deep.Multimesh.SetInstanceTransform(0, new Transform3D(new Basis(Vector3.Up, -at.Turn * MathF.PI / 2).Scaled(new Vector3(size, size * Math.Max(u, .01f), size)), new Vector3(at.X, at.Up + (float)m.Low * size * (1 - u), at.Y)));
        }
        if (_above)
        {
            if (_wide == null) { _layers[^1].AddChild(_wide = (MultiMeshInstance2D)In2D(false, Many2D(1))); _wide.ZIndex = 1; }   // over the tower, which may be drawn again
            _wide.Visible = u > 0;
            Put2D(_wide.Multimesh, 0, at with { Model = model }, false, u);
        }
    }

    // Whether this piece is the thing under a point, as At does for the buildings.
    bool Over(Piece p, Vector2 on)
    {
        var m = Art.Models[p.Model];
        if (!_threeD) return Ground(on) is var g && m.Covers(g.X - p.X, g.Y - p.Y, 0, p.Turn);
        var (from, way) = Ray(on);
        for (var height = m.Height + p.Up; height >= 0; height -= .04f)
            if (Flat(from + way * ((height - from.Y) / way.Y)) is var at && m.Covers(at.X - p.X, at.Y - p.Y, height, p.Turn)) return true;
        return false;
    }
}
