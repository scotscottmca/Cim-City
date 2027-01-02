// What's drawn over the finished picture of the 2D map (#88): everything that moves, and the lamps of the traffic lights. So a car that moves costs a few small
// sprites, and not the whole city again. In 3D they're in the city itself, which is drawn again each time.
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    internal int Moves { get; private set; }   // how often what moves was drawn
    internal Node2D? Sprites { get; private set; }   // in 2D: the sprites over the picture, in the same measures as in it
    Node2D? _dimmed;   // those of them that the night and the weather darken: all but the lamps
    readonly Dictionary<bool, MultiMesh> _sprites = [];   // true: for their shadows
    readonly List<Piece> _placed = [];   // where it all was the last time
    MultiMesh? _signals;
    IReadOnlyList<Lamp> _shining = [], _put = [];

    // The colours the traffic lights show now. They're drawn with what moves.
    internal void Show(IReadOnlyList<Lamp> lamps) => _shining = lamps;
    bool LampsChanged() => Wide < Readable && !_shining.SequenceEqual(_put) || _put.Count > 0 && Wide >= Readable;
    const float Readable = 60;   // from higher up a lamp is less than a few pixels

    void SetUpTraffic(CityMap map)
    {
        if (!_threeD)
        {
            Sprites = new Node2D();
            AddChild(Sprites);
            MoveChild(Sprites, 0);   // the signs stay in front
            ClipContents = true;
            Sprites.AddChild(_dimmed = new Node2D { Modulate = Tint });
            foreach (var shadow in new[] { true, false }) _dimmed.AddChild(In2D(shadow, _sprites[shadow] = Many2D(Room)));
            foreach (var many in _sprites.Values) many.VisibleInstanceCount = 0;
            // What stands over the road is over the cars too.
            var gates = map.Settlements.SelectMany(s => s.Gates).Select(c => Scenery.Gate(map, c)).ToList();
            if (gates.Count > 0)
            {
                var many = Many2D(gates.Count);
                for (var n = 0; n < gates.Count; n++) Put2D(many, n, gates[n], false, 1);
                _dimmed.AddChild(In2D(false, many));
            }
        }
        // A lamp is light, so the engine makes it: a bright spot with a glow round it, with its colour for each.
        _signals = new MultiMesh
        {
            TransformFormat = _threeD ? MultiMesh.TransformFormatEnum.Transform3D : MultiMesh.TransformFormatEnum.Transform2D, UseColors = true,
            Mesh = new QuadMesh { Size = Vector2.One * (_threeD ? .17f : .2f * Tile) }, InstanceCount = Room, VisibleInstanceCount = 0
        };
        const string glow = "float far = length(UV - 0.5) * 2.0; float a = smoothstep(0.5, 0.4, far) + 0.45 * pow(max(1.0 - far, 0.0), 1.5);";
        var paint = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = _threeD
                    ? $$"""
                        shader_type spatial;
                        render_mode unshaded, shadows_disabled, depth_draw_never, blend_mix;
                        void vertex() { MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]); }
                        void fragment() { {{glow}} ALBEDO = COLOR.rgb; ALPHA = min(a, 1.0); }
                        """
                    : $$"""
                        shader_type canvas_item;
                        void fragment() { {{glow}} COLOR.a = min(a, 1.0); }
                        """
            }
        };
        if (_threeD) _port.AddChild(new MultiMeshInstance3D { Multimesh = _signals, MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        else Sprites!.AddChild(new MultiMeshInstance2D { Multimesh = _signals, Material = paint });
    }

    void MoveOver(IReadOnlyList<Piece> pieces)
    {
        foreach (var (shadow, many) in _sprites)
        {
            if (many.InstanceCount < pieces.Count) many.InstanceCount = pieces.Count * 2;
            many.VisibleInstanceCount = pieces.Count;
            for (var n = 0; n < pieces.Count; n++) Put2D(many, n, pieces[n], shadow, 1);
        }
    }

    void PutLamps()
    {
        if (!LampsChanged()) return;
        _put = Wide < Readable ? _shining : [];
        if (_signals!.InstanceCount < _put.Count) _signals.InstanceCount = _put.Count * 2;
        _signals.VisibleInstanceCount = _put.Count;
        for (var n = 0; n < _put.Count; n++)
        {
            var l = _put[n];
            if (_threeD) _signals.SetInstanceTransform(n, new Transform3D(Basis.Identity, new Vector3(l.X, l.Up, l.Y)));
            else _signals.SetInstanceTransform2D(n, new Transform2D(0, new Vector2(l.X, l.Y) * Tile));
            _signals.SetInstanceColor(n, l.Signal switch { Signal.Red => Red, Signal.Amber => Yellow, _ => Green });
        }
    }
    static readonly Color Red = new("#ff2d1f"), Yellow = new("#ffb300"), Green = new("#19e05a");

    // As the view of the map moves, so do they.
    void PutOver()
    {
        if (Sprites == null) return;
        Sprites.Visible = !Indoors;
        var scale = Size.X / (Wide * Tile);
        (Sprites.Scale, Sprites.Position) = (Vector2.One * scale, Size / 2 - Middle * Tile * scale);
    }
}
