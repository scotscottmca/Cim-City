// What's drawn over the finished picture of the 2D map (#88): everything that moves, and the lamps of the traffic lights. So a car that moves costs a few small
// sprites, and not the whole city again. In 3D they're in the city itself, which is drawn again each time.
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    internal int Moves { get; private set; }   // how often what moves was drawn
    internal Node2D? Over { get; private set; }   // in 2D: the sprites over the picture, in the same measures as in it
    readonly Dictionary<bool, MultiMesh> _sprites = [];   // true: for their shadows
    readonly List<Piece> _placed = [];   // where it all was the last time
    MultiMesh? _lamps;
    IReadOnlyList<Lamp> _shining = [], _put = [];

    // The colours the traffic lights show now. They're drawn with what moves.
    internal void Show(IReadOnlyList<Lamp> lamps) => _shining = lamps;
    bool LampsChanged() => Wide < Readable && !_shining.SequenceEqual(_put) || _put.Count > 0 && Wide >= Readable;
    const float Readable = 60;   // from higher up a lamp is less than a few pixels

    // The seconds between two times that what moves is drawn. Where the processor draws the city in 3D, each time takes about as long as a third of a second.
    double Beat => !_half ? 0 : _riding ? .04 : _threeD ? 2 : .1;

    void SetUpTraffic(CityMap map)
    {
        if (!_threeD)
        {
            Over = new Node2D();
            AddChild(Over);
            MoveChild(Over, 0);   // the signs stay in front
            ClipContents = true;
            foreach (var shadow in new[] { true, false }) Over.AddChild(In2D(shadow, _sprites[shadow] = Many2D(Room)));
            foreach (var many in _sprites.Values) many.VisibleInstanceCount = 0;
            // What stands over the road is over the cars too.
            var gates = map.Settlements.SelectMany(s => s.Gates).Select(c => Scenery.Gate(map, c)).ToList();
            if (gates.Count > 0)
            {
                var many = Many2D(gates.Count);
                for (var n = 0; n < gates.Count; n++) Put2D(many, n, gates[n], false, 1);
                Over.AddChild(In2D(false, many));
            }
        }
        // A lamp is light, so the engine makes it: a bright spot with a glow round it, with its colour for each.
        _lamps = new MultiMesh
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
        if (_threeD) _port.AddChild(new MultiMeshInstance3D { Multimesh = _lamps, MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        else Over!.AddChild(new MultiMeshInstance2D { Multimesh = _lamps, Material = paint });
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
        if (_lamps!.InstanceCount < _put.Count) _lamps.InstanceCount = _put.Count * 2;
        _lamps.VisibleInstanceCount = _put.Count;
        for (var n = 0; n < _put.Count; n++)
        {
            var l = _put[n];
            if (_threeD) _lamps.SetInstanceTransform(n, new Transform3D(Basis.Identity, new Vector3(l.X, l.Up, l.Y)));
            else _lamps.SetInstanceTransform2D(n, new Transform2D(0, new Vector2(l.X, l.Y) * Tile));
            _lamps.SetInstanceColor(n, l.Signal switch { Signal.Red => Red, Signal.Amber => Yellow, _ => Green });
        }
    }
    static readonly Color Red = new("#ff2d1f"), Yellow = new("#ffb300"), Green = new("#19e05a");

    // As the view of the map moves, so do they.
    void PutOver()
    {
        if (Over == null) return;
        Over.Visible = !Indoors;
        var scale = Size.X / (Wide * Tile);
        (Over.Scale, Over.Position) = (Vector2.One * scale, Size / 2 - Middle * Tile * scale);
    }
}
