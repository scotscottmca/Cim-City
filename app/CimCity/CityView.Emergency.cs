// What the emergency services and the garbage trucks need of the view (#90): the lights on a vehicle, what the pointer is on, and a building that goes.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    readonly HashSet<Building> _boarded = [];

    // ---------- a class was deleted (statement 63) ----------

    internal void Board(Building b)
    {
        if (!_plots.ContainsKey(b.At) || !_boarded.Add(b)) return;
        _marks.Remove(b);
        _changed.Add(BlockAt(b.At.X, b.At.Y));
    }

    // Its class is back. False when the building is gone already.
    internal bool Unboard(Building b)
    {
        if (!_boarded.Remove(b)) return false;
        _changed.Add(BlockAt(b.At.X, b.At.Y));
        return true;
    }

    // The building goes, and its plot is a park from then on.
    internal void Clear(Building b)
    {
        if (_plots.GetValueOrDefault(b.At) != b) return;
        var block = _blocks[BlockAt(b.At.X, b.At.Y)];
        block.Buildings.Remove(b);
        block.Others.AddRange(Scenery.Park(b.At));
        _plots.Remove(b.At);
        _sizes.Remove(b);
        _marks.Remove(b);
        _boarded.Remove(b);
        if (Landmark == b) Landmark = null;
        _changed.Add(BlockAt(b.At.X, b.At.Y));
    }

    // ---------- the vehicles with lights ----------

    const double Blink = .6;   // seconds on, and then off: slow enough for everyone
    IReadOnlyList<Piece> _lights = [];
    IReadOnlyList<Color> _colours = [];
    readonly List<Node> _lamps = [];
    double _blinking;
    bool _on, _wasOn;
    internal Vector2? Pointer { get; private set; }   // where the user last pointed

    // These drive or stand with their lights on. Where the processor draws, the lights don't blink: each time would draw the whole window again.
    internal void Flash(IReadOnlyList<(Piece at, Color colour)> vehicles, double delta)
    {
        _colours = [.. vehicles.Select(v => v.colour)];
        _lights = [.. vehicles.Select(v => v.at)];
        _blinking = (_blinking + delta) % (Blink * 2);
        _on = Still || _half || _blinking < Blink;
    }

    // Only for a picture that's drawn anyway: a light that changes makes Godot draw the whole window again, even when this view isn't.
    void Light()
    {
        _wasOn = _on;
        var vehicles = _lights.Zip(_colours, (at, colour) => (at, colour)).ToList();
        while (_lamps.Count < vehicles.Count)
        {
            Node lamp = _threeD ? new OmniLight3D { OmniRange = .9f, LightEnergy = .9f, LightSpecular = 0 } : new Sprite2D { Texture = Glow(), Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
            _lamps.Add(lamp);
            (_threeD ? (Node)_port : Sprites!).AddChild(lamp);   // in 2D over the picture of the city, with the vehicles
        }
        for (var n = 0; n < _lamps.Count; n++)
        {
            var on = _on && n < vehicles.Count;
            if (_lamps[n] is OmniLight3D three)
            {
                if (!(three.Visible = on)) continue;
                var (p, colour) = vehicles[n];
                (three.Position, three.LightColor) = (new Vector3(p.X, Art.Models[p.Model].Height + .14f, p.Y), colour);
            }
            else if (_lamps[n] is Sprite2D two)
            {
                if (!(two.Visible = on)) continue;
                (two.Position, two.Modulate) = (new Vector2(vehicles[n].at.X, vehicles[n].at.Y) * Tile, vehicles[n].colour);
            }
        }
    }

    static GradientTexture2D Glow() => new()
    {
        Width = Tile, Height = Tile, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(1, .5f),
        Gradient = new Gradient { Offsets = [0, 1], Colors = [Colors.White, Colors.Black] }
    };

    // A fire engine can stand somewhere for days. While nothing else moves, it's drawn only when its lights change.
    bool Blinked => _on != _wasOn && _lights.Count > 0;

    // Which of the vehicles with lights is under a point, or -1.
    internal int VehicleAt(Vector2 on)
    {
        if (Indoors) return -1;
        var (best, near) = (-1, Math.Max(Size.X / Wide * .24f, 6));
        for (var n = 0; n < _lights.Count; n++)
            if (On(new(_lights[n].X, _lights[n].Y), Art.Models[_lights[n].Model].Height / 2).DistanceTo(on) is var far && far < near) (best, near) = (n, far);
        return best;
    }

    internal Cell CellAt(Vector2 on) { var g = Ground(on); return new(Mathf.RoundToInt(g.X), Mathf.RoundToInt(g.Y)); }
}
