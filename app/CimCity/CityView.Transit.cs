// The railway, the trams and the metro on the map (#87). Rails are pieces of the blocks, drawn once. In the underground view the city is dark, and the metro's lines
// and trains lie over it. Those lines are the one thing here that no model exists for, so the engine draws them.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    const float Deep = .3f;   // the underground is drawn this much nearer to the camera and as much smaller: it looks the same, and nothing of the city is in front of it

    readonly List<MetroLine> _stations = [];
    IReadOnlyList<MetroLine> _shownLines = [];
    IReadOnlyList<Piece> _drawn = [];  // what moves, as it was drawn last
    float _thick;                      // how wide the lines are now, in tiles
    Node3D? _under;
    MeshInstance3D? _night;
    MultiMesh? _tubes, _knots;
    Node2D? _below;
    readonly List<Label> _names = [];

    internal int Riding { get; private set; }              // the trains and trams that are on the map now
    internal bool Underground { get; private set; }
    internal MetroLine? Chosen { get; private set; }       // the only provider whose line is shown, or null for all of them
    internal Vector2? Pointer { get; private set; }        // where the mouse is, while it's being told
    internal event Action<MetroLine>? StationClicked;
    internal IReadOnlyList<MetroLine> ShownLines => Underground ? _shownLines : [];
    internal IEnumerable<Label> StationNames => _names.Where(n => n.Visible);

    // ---------- what lies and stands in the city ----------

    void PutDownRails(CityMap map)
    {
        foreach (var block in map.Rails.Track.SelectMany(t => Transit.Rails(map, t.Key, t.Value)).GroupBy(p => BlockAt(p.X, p.Y))) Rooted(Stand(block, 1));
        foreach (var s in map.Rails.Stations)
        {
            var block = BlockOf(s.Plot.X, s.Plot.Y);
            block.Paving.Add(Scenery.Paved(s.Plot));
            block.Others.Add(Transit.Of(s));
        }
    }

    Block BlockOf(float x, float y) { var at = BlockAt(x, y); if (!_blocks.TryGetValue(at, out var b)) _blocks[at] = b = new(); return b; }

    // Rails are too flat to have a shadow.
    static void Rooted(List<Node> nodes) { foreach (var n in nodes.OfType<GeometryInstance3D>()) n.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }

    // What's known once the classes of a place have been read: rails in its streets, and what stands beside them.
    internal void Add(IEnumerable<Piece> rails, IEnumerable<Piece> standing, IEnumerable<MetroLine> stations)
    {
        foreach (var block in rails.GroupBy(p => BlockAt(p.X, p.Y))) Rooted(Stand(block, 1));
        foreach (var p in standing)
        {
            BlockOf(p.X, p.Y).Others.Add(p);
            _changed.Add(BlockAt(p.X, p.Y));
        }
        _stations.AddRange(stations);
        if (Underground) Dig(Chosen); else Redraw();
    }

    // ---------- the underground view ----------

    // Everyone's lines, or those of one provider.
    internal void Dig(MetroLine? chosen)
    {
        if (!Underground && _under == null && _below == null) SetUpUnderground();
        (Underground, Chosen, _thick, _beat) = (true, chosen, 0, Pace.Longest);   // the trains change at once
        _shownLines = chosen == null ? _stations : [chosen];
        Redraw();
    }

    internal void Surface()
    {
        if (!Underground) return;
        (Underground, Chosen, _shownLines, _beat) = (false, null, [], Pace.Longest);
        Redraw();
    }

    // On the way down, only the metro's trains are left to be seen, and up here none of them.
    IReadOnlyList<Piece> Visibly(IReadOnlyList<Piece> pieces) => [.. pieces.Where(p => p.Model == Transit.MetroTrain == Underground)];
    Node MoversOf(int model) => model == Transit.MetroTrain && _under != null ? _under : _port;

    void SetUpUnderground()
    {
        if (!_threeD)
        {
            _below = new Node2D { Visible = false };
            _port.AddChild(_below);
            _port.MoveChild(_below, _layers[4].GetIndex());   // over the city, and under what moves
            _below.Draw += DrawLines;
            return;
        }
        static StandardMaterial3D Plain(Color colour) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = colour, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, DisableFog = true };
        var dark = Plain(new Color("#0b1020") with { A = AsItLooks ? .72f : .93f });
        (dark.Transparency, dark.CullMode) = (BaseMaterial3D.TransparencyEnum.Alpha, BaseMaterial3D.CullModeEnum.Disabled);
        _night = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 4, Material = dark }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        _camera!.AddChild(_night);
        _under = new Node3D { Visible = false };
        _port.AddChild(_under);
        MultiMesh Many(Mesh mesh)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh };
            _under.AddChild(new MultiMeshInstance3D { Multimesh = many, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Plain(Colors.White) });
            return many;
        }
        _tubes = Many(new CylinderMesh { TopRadius = .5f, BottomRadius = .5f, Height = 1, RadialSegments = 8, Rings = 1 });
        _knots = Many(new SphereMesh { Radius = .5f, Height = 1, RadialSegments = 12, Rings = 6 });
    }

    static Vector2 Flat((double x, double y) at) => new((float)at.x, (float)at.y);

    // The pieces of the lines that are shown, and the spots on them: one at each building, and a big one at the station.
    IEnumerable<(Vector2 from, Vector2 to, Color colour)> Tubes()
    {
        foreach (var l in _shownLines)
            foreach (var (a, b) in l.Ways)
            {
                var bent = Metro.Bent(l.Point(a), l.Point(b));
                for (var n = 1; n < bent.Length; n++) yield return (Flat(bent[n - 1]), Flat(bent[n]), new Color(Metro.Colours[l.Colour]));
            }
    }

    IEnumerable<(Vector2 at, float size, Color colour)> Knots()
    {
        foreach (var l in _shownLines)
        {
            var colour = new Color(Metro.Colours[l.Colour]);
            for (var n = 1; n <= l.Serves.Count; n++) yield return (Flat(l.Point(n)), 2, colour);
            yield return (Flat(l.Point(0)), 4.6f, Colors.White);
            yield return (Flat(l.Point(0)), 3.4f, colour);
        }
    }

    // Called before every drawing of the city.
    void PutUpUnderground()
    {
        var on = Underground && !Indoors;
        if (_below != null) _below.Visible = on;
        if (_under != null) (_under.Visible, _night!.Visible) = (on, on);
        PutUpNames(on);
        if (!on) return;
        // As wide on the screen from everywhere, but not thinner than they are from close by.
        var thick = Math.Max(.1f, Wide * .0035f);
        var anew = _thick == 0 || Math.Abs(thick / _thick - 1) > .1f;
        if (anew) _thick = thick;
        if (_below != null) { if (anew) _below.QueueRedraw(); return; }
        var eye = _camera!.Position;
        _under!.Transform = new Transform3D(Basis.FromScale(Vector3.One * Deep), eye * (1 - Deep));
        (_night!.Position, _night.Scale) = (new Vector3(0, 0, -Distance * .5f), Vector3.One * Distance);
        if (!anew) return;
        var (tubes, knots) = (Tubes().ToList(), Knots().ToList());
        _tubes!.InstanceCount = tubes.Count;
        for (var n = 0; n < tubes.Count; n++)
        {
            var (from, to, colour) = tubes[n];
            var way = to - from;
            var along = new Vector3(way.X, 0, way.Y);
            _tubes.SetInstanceTransform(n, new Transform3D(new Basis(Vector3.Up * thick, along, along.Normalized().Cross(Vector3.Up) * -thick), new Vector3(from.X + to.X, 0, from.Y + to.Y) / 2));
            _tubes.SetInstanceColor(n, colour);
        }
        _knots!.InstanceCount = knots.Count;
        for (var n = 0; n < knots.Count; n++)
        {
            var (at, size, colour) = knots[n];
            // The white one is a flat ring under the other.
            _knots.SetInstanceTransform(n, new Transform3D(Basis.FromScale(new Vector3(size, colour == Colors.White && size > 4 ? .2f : size, size) * thick), new Vector3(at.X, 0, at.Y)));
            _knots.SetInstanceColor(n, colour);
        }
    }

    void DrawLines()
    {
        var size = _all.Grow(_widest * 2);
        _below!.DrawRect(new Rect2(size.Position * Tile, size.Size * Tile), new Color("#0b1020b8"));
        foreach (var (from, to, colour) in Tubes()) _below.DrawLine(from * Tile, to * Tile, colour, _thick * Tile, true);
        foreach (var (at, width, colour) in Knots()) _below.DrawCircle(at * Tile, width * _thick * Tile / 2, colour, true, -1, true);
    }

    // The providers' names beside their stations, the biggest first, and none over another.
    void PutUpNames(bool on)
    {
        var (used, placed) = (0, new List<Rect2>());
        var stations = on ? _shownLines.Select(l => On(Flat(l.Point(0)))).ToList() : [];
        if (on)
            foreach (var l in _shownLines.OrderByDescending(l => l.Serves.Count))
            {
                if (used == 24) break;
                var at = On(Flat(l.Point(0)));
                if (!new Rect2(Vector2.Zero, Size).HasPoint(at) || _threeD && _camera!.IsPositionBehind(new Vector3(l.Street.X, 0, l.Street.Y))) continue;
                if (used == _names.Count)
                {
                    var made = BlueSign();
                    made.AddThemeFontSizeOverride("font_size", 13);
                    _names.Add(made);
                    AddChild(made);
                    MoveChild(made, 0);
                }
                var name = _names[used];
                name.Text = l.Provider.Name;
                var size = name.GetCombinedMinimumSize();
                // Beside it, or above or below when something is there, and a row further when that's the name of a station right beside this one.
                var off = Math.Max(10, _thick * 2.6f * Size.X / Wide);
                Vector2[] sides = [new(off, -size.Y / 2), new(-off - size.X, -size.Y / 2), new(-size.X / 2, -off - size.Y), new(-size.X / 2, off), new(-size.X / 2, -off - size.Y * 2), new(-size.X / 2, off + size.Y)];
                var free = sides.Select(s => new Rect2(at + s, size)).Where(b => !placed.Any(p => p.Grow(2).Intersects(b))).OrderBy(b => stations.Count(b.HasPoint)).ToList();   // rather not over another station
                if (free.Count == 0) continue;
                var box = free[0];
                placed.Add(box);
                (name.Position, name.Size, name.Visible) = (box.Position, size, true);
                ((StyleBoxFlat)name.GetThemeStylebox("normal")).BgColor = new Color(Metro.Colours[l.Colour]).Darkened(.66f);
                used++;
            }
        for (; used < _names.Count; used++) _names[used].Visible = false;
    }

    // ---------- the mouse ----------

    // The station whose entrance is under a point. Underground it's easier to hit.
    internal MetroLine? StationAt(Vector2 on)
    {
        if (!Underground && Wide > 60) return null;
        var (at, close) = (Ground(on), Underground ? Math.Max(.45f, Wide * .012f) : .24f);
        return (Underground ? _shownLines : _stations).Select(l => (l, far: Flat(l.Point(0)).DistanceTo(at))).Where(s => s.far < close).OrderBy(s => s.far).FirstOrDefault().l;
    }

    internal MetroLine? LineAt(Vector2 on) => StationAt(on) ?? (Ground(on) is var at ? Metro.Under(_shownLines, at.X, at.Y, Math.Max(.35, Wide * .01)) : null);

    // True when the click was for the metro. Down there the buildings can't be entered.
    bool WentBelow(Vector2 on)
    {
        if (StationAt(on) is { } station) { StationClicked?.Invoke(station); return true; }
        return Underground;
    }
}
