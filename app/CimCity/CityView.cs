// The city itself, in 3D or as a 2D map from straight above, with the same layout and the same controls. It's drawn into a
// picture of its own, and only when something in it changes, so redrawing the rest of the window doesn't draw the city again.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView : TextureRect   // and the CityView.*.cs files: one for each thing it shows besides the city itself
{
    const int Tile = 96, Shade = 48, Reach = 3, Row = 16;   // as tools/art/bake-app.html lays out top.png and shadows.png
    const int Side = 16;                                    // tiles along a block, which is drawn or skipped as a whole
    const float Closest = 8, Tilt = 52, Lens = 30;
    static readonly Vector3 Sun = new(-.5f, 1.25f, .42f);   // as in the sheets

    sealed class Block { public readonly List<Building> Buildings = []; public readonly List<Piece> Others = [], Roads = [], Paving = []; public List<Node> Standing = []; }

    readonly SubViewport _port = new() { RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, GuiDisableInput = true, OwnWorld3D = true };
    readonly Dictionary<(int, int), Block> _blocks = [];
    readonly Dictionary<Cell, Building> _plots = [];
    readonly Dictionary<Building, int> _sizes = [];
    readonly HashSet<(int, int)> _changed = [];
    readonly Dictionary<Building, Mark> _marks = [];
    readonly Dictionary<Cell, Settlement> _closed = [];   // the ground of the namespaces that can't be read
    // What moves in 3D: a MultiMesh for each model. In 2D it's in CityView.Traffic.cs
    readonly Dictionary<int, MultiMesh> _movers = [];
    bool _shown, _half, _threeD;
    double _beat, _told;
    readonly Pace _pace = new();
    // 3D
    Camera3D? _camera;
    DirectionalLight3D? _light;
    readonly Dictionary<int, Mesh> _meshes = [];
    // 2D: what lies lower is drawn first
    bool _above;   // no Camera2D: it sets its place again in every frame, and then the whole window is drawn again
    Node2D[] _layers = [];
    ArrayMesh? _quad;
    ShaderMaterial? _top, _shadows;

    Godot.Environment? _air;
    Piece _grass;
    float _sharp = 1, _widest = 60;
    Rect2 _all;
    Vector2? _held, _pressed;   // the place on the ground, and on the screen until the pointer moves away from it
    double _since;

    // The tile in the middle of the view, and how many tiles there are from one side of it to the other.
    public Vector2 Middle { get; private set; }
    public float Wide { get; private set; } = 60;
    internal int Pieces { get; private set; }
    internal int Moving { get; private set; }   // apart from trains and trams, which always run
    internal int Draws { get; private set; }   // how often the city has been drawn, without what moves over it in 2D
    internal bool Paused;                      // the app is in the background
    internal int Drawn => _movers.Values.Sum(m => m.VisibleInstanceCount);   // of those, in 3D
    internal Building? Landmark { get; private set; }   // the computer's tower, with its label. Null where there's none
    internal readonly Label Label = BlueSign(), Sight = BlueSign();   // the second is for where the taxi tour is
    internal event Action<Building?, Settlement?>? Pointed;
    internal event Action? Moved;
    internal event Action<Building>? Clicked;

    public override void _Ready()
    {
        AddChild(_port);
        foreach (var sign in new[] { Sight, Label }) { AddChild(sign); MoveChild(sign, 0); }   // the sign over the city goes in front of them
        SetUpWeather();
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        FocusMode = FocusModeEnum.Click;
        Resized += Fit;
        MouseExited += () => { Pointer = null; Pointed?.Invoke(null, null); };
    }

    static Label BlueSign()
    {
        var sign = new Label { Visible = false, MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
        sign.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color("#1b64be"), ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 5, ContentMarginBottom = 5, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6 });
        sign.AddThemeFontSizeOverride("font_size", 14);
        return sign;
    }

    // half draws a quarter of the pixels, for when the processor has to draw. was is how the city stood before, if it did. To build another one, Clear comes first.
    internal void Build(CityMap map, bool threeD, bool half, Stood? was = null)
    {
        (_half, _threeD) = (half, threeD);
        Still = DisplayServer.AccessibilityShouldReduceAnimation() == 1;
        Flies = threeD && !half && !Still;
        _sharp = GetWindow().ContentScaleFactor / (half ? 2 : 1);
        if (!threeD && !_above) SetUp2D(); else if (threeD && _camera == null) SetUp3D();
        _computer = was?.Computer ?? System.Environment.MachineName;
        SetUpTraffic(map);

        Block Of(float x, float y) { var at = BlockAt(x, y); if (!_blocks.TryGetValue(at, out var b)) _blocks[at] = b = new(); return b; }
        void Put(Piece p) => Of(p.X, p.Y).Others.Add(p);
        foreach (var c in map.Roads) Of(c.X, c.Y).Roads.Add(Scenery.Road(map, c));
        foreach (var s in map.Settlements)
        {
            if (s.Town.Problem is not { } problem) continue;
            var ground = s.Districts.SelectMany(d => d.Parks.Concat(d.Buildings.Select(b => b.At))).ToHashSet();
            foreach (var c in ground) _closed[c] = s;
            foreach (var p in Scenery.Around(ground, problem.Mark)) Put(p);
        }
        foreach (var c in map.Settlements.SelectMany(s => s.Gates)) Put(Scenery.Gate(map, c));
        foreach (var c in map.Roads) foreach (var p in Scenery.Lights(map, c)) Put(p);
        foreach (var s in map.Sights.Services)
            if (Scenery.Of(s) is { } service) { Of(s.Plot.X, s.Plot.Y).Paving.Add(Scenery.Paved(s.Plot)); Put(service); }
            else foreach (var p in Scenery.Park(s.Plot)) Put(p);
        foreach (var r in map.Sights.Ranks)
        {
            Of(r.Plot.X, r.Plot.Y).Paving.Add(Scenery.Paved(r.Plot));
            foreach (var p in Scenery.Rank(r)) Of(r.Plot.X, r.Plot.Y).Others.Add(p);
        }
        foreach (var d in map.Settlements.SelectMany(s => s.Districts))
        {
            if (map.Sights.Boards.TryGetValue(d, out var board)) Put(Scenery.Board(map, board));
            foreach (var c in d.Parks) if (map.Sights.Free.Contains(c)) foreach (var p in Scenery.Park(c)) Put(p);
            foreach (var b in d.Buildings)
            {
                if (map.Removed.Contains(b))
                {
                    if (was?.Boarded.Contains(b) != true) { foreach (var p in Scenery.Park(b.At)) Put(p); continue; }   // the garbage truck has been
                    _boarded.Add(b);
                }
                if (was?.Bare.Contains(b) != true) Of(b.At.X, b.At.Y).Buildings.Add(b);
                _plots[b.At] = b;
                _sizes[b] = was?.Sizes.GetValueOrDefault(b) ?? 0;
                if (was != null && was.Marks.TryGetValue(b, out var mark)) _marks[b] = mark;
                if (b.Tower && Art.Computer != null) (Landmark, Label.Text) = (b, $"The computer\n{_computer}");
            }
        }
        PutDownRails(map);
        foreach (var l in was?.Laid ?? []) this.Put(l);
        var ways = map.Roads.Concat(map.Rails.Track.Keys).ToList();
        Vector2 low = new(ways.Min(c => c.X), ways.Min(c => c.Y)), high = new(ways.Max(c => c.X), ways.Max(c => c.Y));
        _all = new Rect2(low, high - low);
        _widest = Math.Max(Math.Max(_all.Size.X, _all.Size.Y) * 1.3f, 40);

        FindTower(map);
        Fill(was?.Water);

        // One tile of grass, stretched under everything that can come into view.
        _grass = new Piece(Art.Of("grass"), 0, _all.GetCenter().X, _all.GetCenter().Y);
        _ground.AddRange(Stand([_grass], 0, Math.Max(_all.Size.X, _all.Size.Y) + _widest * 4));
        foreach (var block in _blocks.Values)
        {
            _ground.AddRange(Stand(block.Roads, 0));
            DrawBlock(block);
        }
        Texture = _port.GetTexture();   // not before: until something is drawn, it's black
        Pieces = _blocks.Values.Sum(b => b.Roads.Count + b.Others.Count + b.Paving.Count) + _plots.Count;
        Fit();
    }

    static (int, int) BlockAt(float x, float y) => ((int)MathF.Floor((x + .5f) / Side), (int)MathF.Floor((y + .5f) / Side));

    // Everything but the roads. What makes way for the house that's open isn't drawn here.
    void DrawBlock(Block block)
    {
        foreach (var n in block.Standing) n.QueueFree();
        block.Standing = [.. Stand(Paved(block), 1), .. Stand(Upright(block).Where(p => !_away.Contains(p)), 3)];
    }

    IEnumerable<Piece> Paved(Block block) => block.Buildings.Select(b => Scenery.Ground(b, _sizes[b])).OfType<Piece>().Concat(block.Paving);
    IEnumerable<Piece> Upright(Block block) => block.Others.Where(p => p != _left).Concat(block.Buildings.Where(b => b != _taken).Select(b => Scenery.House(b, _sizes[b])))
        .Concat(block.Buildings.Where(_marks.ContainsKey).SelectMany(b => Scenery.Around([b.At], _marks[b])))
        .Concat(block.Buildings.Where(_boarded.Contains).SelectMany(b => Scenery.Boards(b)));

    // The building grows or shrinks to its size, at once. While the user is inside one, nothing on the map is drawn again until they leave or read it again.
    internal void Resize(Building b, int size)
    {
        if (!_sizes.TryGetValue(b, out var old) || old == size) return;
        _sizes[b] = size;
        _changed.Add(BlockAt(b.At.X, b.At.Y));
    }

    internal int SizeOf(Building b) => _sizes.GetValueOrDefault(b);   // 0 when it has just been taken away
    internal Mark? MarkOf(Building b) => _marks.TryGetValue(b, out var m) ? m : null;

    // A fence or roadworks round the building, or nothing any more.
    internal void Close(Building b, Mark? mark)
    {
        if (!_plots.ContainsKey(b.At) || MarkOf(b) == mark) return;
        if (mark is { } m) _marks[b] = m; else _marks.Remove(b);
        _changed.Add(BlockAt(b.At.X, b.At.Y));
    }

    // Where everything that moves is now. It's drawn only when there's one in view, and less often when the processor has to draw.
    internal void Move(IReadOnlyList<Piece> pieces, double delta)
    {
        pieces = Visibly(pieces);
        Moving = pieces.Count(p => !Transit.Runs(p.Model));
        Riding = pieces.Count - Moving;
        if (Indoors) return;
        var seen = Wide < 150 && pieces.Any(p => Math.Abs(p.X - Middle.X) < Wide && Math.Abs(p.Y - Middle.Y) < Wide * 1.5f);
        if (!seen && !_shown && !LampsChanged() || (_beat += delta) < (_half ? _pace.Gap(_riding ? .04 : .1) : 0)) return;
        if (!_riding && seen == _shown && !LampsChanged() && !Blinked && pieces.SequenceEqual(_placed)) return;   // they all stand where they stood, and no light changed
        (_beat, _shown) = (0, seen);
        _placed.Clear();
        _placed.AddRange(pieces);
        Moves++;
        Light();
        if (_threeD)
        {
            foreach (var many in _movers.Values) many.VisibleInstanceCount = 0;
            foreach (var g in pieces.GroupBy(p => p.Model))
            {
                if (!_movers.TryGetValue(g.Key, out var many)) MoversOf(g.Key).AddChild(In3D(g.Key, _movers[g.Key] = many = Many3D(g.Key, Room)));
                var n = g.Count();
                if (many.InstanceCount < n) many.InstanceCount = n * 2;
                many.VisibleInstanceCount = n;
                n = 0;
                foreach (var p in g) Put3D(many, n++, p, 1);
            }
        }
        else MoveOver(seen ? pieces : []);
        PutLamps();
        if (_threeD || _riding) Redraw();   // in 2D they're over the picture of the city, which stays as it is
    }
    const int Room = 32;   // at first, in the MultiMesh for what moves

    // Not for every building that changes: counting goes on for minutes.
    public override void _Process(double delta)
    {
        if (Paused) { _pace.Forget(); return; }
        if (_half && (_told += delta) >= 1)
        {
            _told = 0;
            _pace.Told(Time.GetTicksMsec() / 1e3, System.Environment.CpuUsage.TotalTime.TotalSeconds / System.Environment.ProcessorCount);
        }
        if (Indoors) Walk((float)delta);
        Fade(delta);
        if ((_since += delta) < 1 || _changed.Count == 0 || Indoors || !IsVisibleInTree()) return;
        _since = 0;
        foreach (var at in _changed) DrawBlock(_blocks[at]);
        _changed.Clear();
        Redraw();
    }

    // ---------- drawing: one MultiMesh for each model of a block, or one for all of a block's sprites ----------

    List<Node> Stand(IEnumerable<Piece> pieces, int layer, float stretch = 1)
    {
        var all = pieces.ToList();
        if (all.Count == 0) return [];
        if (_threeD) return all.GroupBy(p => p.Model).Select(g => Draw3D(g.Key, [.. g], stretch)).ToList();
        var nodes = new List<Node> { Draw2D(all, layer, false, stretch) };
        if (layer == 3) nodes.Add(Draw2D(all, 2, true, 1));
        return nodes;
    }

    Node Draw3D(int model, List<Piece> pieces, float stretch)
    {
        var many = Many3D(model, pieces.Count);
        for (var n = 0; n < pieces.Count; n++) Put3D(many, n, pieces[n], stretch);
        var node = In3D(model, many);
        if (stretch > 1) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _port.AddChild(node);
        return node;
    }

    MultiMesh Many3D(int model, int count) => new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = MeshOf(model), InstanceCount = count };

    static MultiMeshInstance3D In3D(int model, MultiMesh many) => new()
        { Multimesh = many, CastShadow = Art.Models[model].Joins != null ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On };

    static void Put3D(MultiMesh many, int n, Piece p, float stretch)
    {
        var m = Art.Models[p.Model];
        var size = (float)m.Scale;
        var basis = new Basis(Vector3.Up, -p.Turn * MathF.PI / 2 - p.Round).Scaled(new Vector3(size * stretch, size, size * stretch));
        // The grass a little lower, so that it never shows through a road.
        many.SetInstanceTransform(n, new Transform3D(basis, new Vector3(p.X, stretch > 1 ? -.03f : m.Rise + p.Up, p.Y)));
    }

    Node Draw2D(List<Piece> pieces, int layer, bool shadow, float stretch)
    {
        var many = Many2D(pieces.Count);
        for (var n = 0; n < pieces.Count; n++) Put2D(many, n, pieces[n], shadow, stretch);
        var node = In2D(shadow, many);
        _layers[layer].AddChild(node);
        return node;
    }

    MultiMesh Many2D(int count) => new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseCustomData = true, Mesh = _quad, InstanceCount = count };

    MultiMeshInstance2D In2D(bool shadow, MultiMesh many) => new() { Multimesh = many, Material = shadow ? _shadows : _top };

    static void Put2D(MultiMesh many, int n, Piece p, bool shadow, float stretch)
    {
        // A shadow's cell has the plot at its south-west.
        var at = new Vector2(p.X, p.Y) + (shadow ? new Vector2(1, -1) * (Reach - 1) / 2f : Vector2.Zero);
        many.SetInstanceTransform2D(n, new Transform2D(shadow ? 0 : p.Round, Vector2.One * (shadow ? Reach : stretch), 0, at * Tile));
        many.SetInstanceCustomData(n, new Color(Art.Models[p.Model].Cell + p.Turn, 0, 0));
    }

    void SetUp3D()
    {
        _port.Msaa3D = Viewport.Msaa.Msaa4X;
        _camera = new Camera3D { Fov = Lens, KeepAspect = Camera3D.KeepAspectEnum.Width };
        _light = new DirectionalLight3D { ShadowEnabled = true };
        _air = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, AmbientLightSource = Godot.Environment.AmbientSource.Color };
        _port.AddChild(new WorldEnvironment { Environment = _air });
        _port.AddChild(_camera);
        _port.AddChild(_light);
        _light.LookAtFromPosition(Sun, Vector3.Zero);
        Shine();
    }

    void SetUp2D()
    {
        // Every sprite is the same square, and which picture it shows comes with it.
        var shader = new Shader { Code = """
            shader_type canvas_item;
            uniform sampler2DArray sheet : filter_linear_mipmap, repeat_disable;
            uniform float strength;
            varying flat float cell;
            void vertex() { cell = INSTANCE_CUSTOM.x; }
            void fragment() { COLOR = texture(sheet, vec3(UV, cell)) * vec4(1.0, 1.0, 1.0, strength); }
            """ };
        ShaderMaterial From(string sheet, int cell, float strength)
        {
            var m = new ShaderMaterial { Shader = shader };
            m.SetShaderParameter("sheet", Cells(sheet, cell));
            m.SetShaderParameter("strength", strength);
            return m;
        }
        (_top, _shadows) = (From("top.png", Tile, 1), From("shadows.png", Shade * Reach, .3f));
        const float h = Tile / 2f;
        var parts = new Godot.Collections.Array();
        parts.Resize((int)Mesh.ArrayType.Max);
        parts[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-h, -h, 0), new(h, -h, 0), new(h, h, 0), new(-h, h, 0) };
        parts[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
        parts[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
        _quad = new ArrayMesh();
        _quad.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, parts);
        _port.AddChild(_tint = new CanvasModulate());
        Shine();
        _above = true;
        _layers = Enumerable.Range(0, 4).Select(_ => new Node2D()).ToArray();
        foreach (var l in _layers) _port.AddChild(l);
    }

    static ImageTexture Picture(string name)
    {
        using var image = new Image();
        image.LoadPngFromBuffer(Art.File(name));
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // Each cell of a sheet as a layer of its own: in one picture, the smaller copies for far away mix a cell with the next one.
    static Texture2DArray Cells(string name, int cell)
    {
        using var sheet = new Image();
        sheet.LoadPngFromBuffer(Art.File(name));
        var cells = new Godot.Collections.Array<Image>();
        for (var n = 0; n < Art.Models.Count(m => !m.Room) * 4; n++)
        {
            var one = sheet.GetRegion(new Rect2I(n % Row * cell, n / Row * cell, cell, cell));
            one.GenerateMipmaps();
            cells.Add(one);
        }
        var layers = new Texture2DArray();
        layers.CreateFromImages(cells);
        return layers;
    }

    readonly Dictionary<string, ImageTexture> _textures = [];
    ImageTexture Sheet(string name) => _textures.TryGetValue(name, out var texture) ? texture : _textures[name] = Picture(name);

    // The kit's own mesh, with simpler ones for when it's far away.
    internal Mesh MeshOf(int model)
    {
        if (_meshes.TryGetValue(model, out var mesh)) return mesh;
        var m = Art.Models[model];
        // Disposed here: left to .NET they can go after the engine has, which crashes at exit.
        using var document = new GltfDocument();
        using var state = new GltfState();
        var error = document.AppendFromBuffer(Art.File((m.SameAs ?? m.Name) + ".glb"), "", state);
        if (error != Error.Ok) throw new InvalidOperationException($"{m.Name}.glb can't be read: {error}");
        using var from = state.GetMeshes()[0];
        using var made = from.Mesh;
        for (var n = 0; n < made.GetSurfaceCount(); n++)
        {
            var paint = (BaseMaterial3D)made.GetSurfaceMaterial(n);
            paint.Metallic = 0;
            if (m.Texture is { } name)
            {
                var texture = Sheet(name);
                // A palette of plain colours, or pictures of leaves with nothing between them.
                (paint.AlbedoTexture, paint.AlbedoColor, paint.TextureFilter) = (texture, Colors.White, m.Cut ? BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps : BaseMaterial3D.TextureFilterEnum.Nearest);
                if (m.Cut) (paint.Transparency, paint.AlphaScissorThreshold, paint.CullMode) = (BaseMaterial3D.TransparencyEnum.AlphaScissor, .4f, BaseMaterial3D.CullModeEnum.Disabled);
            }
            else if (m.Paint != null && m.Paint.TryGetValue(paint.ResourceName, out var colour)) paint.AlbedoColor = new Color(colour);
        }
        if (m.Far is { Length: > 0 } far) return _meshes[model] = Levels(made, far);
        if (!m.Cut && !m.Room) made.GenerateLods(60, 25, []);   // merging flat leaves tears holes in a tree
        return _meshes[model] = made.GetMesh();
    }

    // A model that brings its simpler versions has them as further parts of its mesh, each with the size of what it leaves out.
    // Godot draws one where that's under a pixel. It leaves out the scale of a MultiMesh's instances, so the sizes are in tiles.
    static ArrayMesh Levels(ImporterMesh parts, double[] far)
    {
        if (parts.GetSurfaceCount() != far.Length + 1) throw new InvalidOperationException($"{parts.GetSurfaceCount()} parts for {far.Length} simpler versions");
        var (points, normals, uvs) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>());
        var indices = new int[far.Length + 1][];
        for (var n = 0; n <= far.Length; n++)
        {
            var (part, first) = (parts.GetSurfaceArrays(n), points.Count);
            points.AddRange(part[(int)Mesh.ArrayType.Vertex].AsVector3Array());
            normals.AddRange(part[(int)Mesh.ArrayType.Normal].AsVector3Array());
            uvs.AddRange(part[(int)Mesh.ArrayType.TexUV].AsVector2Array());
            indices[n] = part[(int)Mesh.ArrayType.Index].AsInt32Array().Select(i => i + first).ToArray();
        }
        var all = new Godot.Collections.Array();
        all.Resize((int)Mesh.ArrayType.Max);
        all[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        all[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        all[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        all[(int)Mesh.ArrayType.Index] = indices[0];
        var levels = new Godot.Collections.Dictionary();
        for (var n = 0; n < far.Length; n++) levels[(float)far[n]] = indices[n + 1];
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, all, null, levels);
        mesh.SurfaceSetMaterial(0, parts.GetSurfaceMaterial(0));
        return mesh;
    }

    // ---------- the view ----------

    void Fit()
    {
        if (_camera == null && !_above) return;
        if (Indoors) FitHouse();
        _port.Size = new Vector2I(Math.Max(2, (int)(Size.X * _sharp)), Math.Max(2, (int)(Size.Y * _sharp)));
        Redraw();
        if (Indoors) Posed?.Invoke();
    }

    internal void Look(Vector2 middle, float wide)
    {
        if (Indoors) Settle();   // the user is somewhere else already
        Wide = Math.Clamp(wide, Closest, _widest);
        Middle = middle.Clamp(_all.Position, _all.End);
        Redraw();
        Moved?.Invoke();
    }

    void Redraw()
    {
        PutOver();
        if (Indoors || _threeD)
        {
            var v = Indoors ? Between(OnMap, _inside, Ease(_time / Flight)) : OnMap;
            Distance = v.Far;
            (_camera!.Near, _camera.Far) = (v.Far * .1f, v.Far * 3);
            _camera.LookAtFromPosition(v.Middle + v.Back * v.Far, v.Middle);
            _light!.DirectionalShadowMaxDistance = v.Far * 1.6f;
        }
        else if (_above)
        {
            var zoom = _port.Size.X / (Wide * Tile);
            _port.CanvasTransform = new Transform2D(0, Vector2.One * zoom, 0, (Vector2)_port.Size / 2 - Middle * Tile * zoom);
            _layers[2].Visible = Wide < 200;   // from further away a shadow is less than a pixel, and still takes time to draw
        }
        AimWeather();
        PutUpLabel();
        PutUpSight();
        PutUpUnderground();
        PutUpSites();
        _port.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        Draws++;
        QueueRedraw();
    }

    // Over the tower's top, or as near to it as there's room for, while any of the tower is in view.
    void PutUpLabel()
    {
        if (Landmark is not { } b || Indoors || _threeD && _camera!.IsPositionBehind(new Vector3(b.At.X, 0, b.At.Y))) { Label.Visible = false; return; }
        Vector2 plot = new(b.At.X, b.At.Y), foot = On(plot), top = _threeD ? On(plot, Art.Models[Art.Computer!.Value].Height) : On(plot + new Vector2(0, -.5f)), size = Label.GetCombinedMinimumSize();
        if (!(Label.Visible = new Rect2(foot, Vector2.Zero).Expand(top).Grow(1).Intersects(new Rect2(Vector2.Zero, Size)))) return;
        Label.Size = size;
        Label.Position = (top - new Vector2(size.X / 2, size.Y + 8)).Clamp(new Vector2(4, 4), (Size - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
    }

    // The place on the ground under a point of this control, in tiles, and the other way round.
    internal Vector2 Ground(Vector2 on)
    {
        if (!_threeD) return Middle + (on - Size / 2) * Wide / Size.X;
        var (from, way) = Ray(on);
        return Flat(from - way * (from.Y / way.Y));
    }

    internal Vector2 On(Vector2 tile, float height = 0) => !_threeD ? (tile - Middle) * Size.X / Wide + Size / 2
        : _camera!.UnprojectPosition(new Vector3(tile.X, height, tile.Y)) * Size / _port.Size;

    (Vector3 from, Vector3 way) Ray(Vector2 on) { var p = on * _port.Size / Size; return (_camera!.ProjectRayOrigin(p), _camera.ProjectRayNormal(p)); }

    static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    // The building under a point. In 3D that's the first one that the line of sight meets on its way down.
    internal Building? At(Vector2 on)
    {
        Building? Over(Vector2 g, float height) =>
            _plots.TryGetValue(new Cell(Mathf.RoundToInt(g.X), Mathf.RoundToInt(g.Y)), out var b) && Scenery.House(b, _sizes[b]) is var p && Art.Models[p.Model] is var m
                && height <= m.Height && m.Covers(g.X - b.At.X, g.Y - b.At.Y, height, p.Turn) ? b : null;
        if (!_threeD) return Over(Ground(on), 0);
        var (from, way) = Ray(on);
        for (var height = Art.Tallest; height >= 0; height -= .04f)
            if (Over(Flat(from + way * ((height - from.Y) / way.Y)), height) is { } b) return b;
        return null;
    }

    // The namespace that can't be read whose ground is under a point.
    internal Settlement? ClosedAt(Vector2 on)
    {
        var g = Ground(on);
        return _closed.GetValueOrDefault(new Cell(Mathf.RoundToInt(g.X), Mathf.RoundToInt(g.Y)));
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_camera == null && !_above) return;
        if (Indoors)   // only the rooms can be clicked
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } c && RoomAt(c.Position) is { } room) RoomClicked?.Invoke(room);
            if (e is InputEventMouse) AcceptEvent();
            return;
        }
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } m:
                _held = m.Pressed ? Ground(m.Position) : null;
                if (!m.Pressed && _pressed != null && !WentBelow(m.Position) && At(m.Position) is { } clicked) Clicked?.Invoke(clicked);
                _pressed = m.Pressed ? m.Position : null;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } m:
                var under = Ground(m.Position);
                Look(Middle, Wide * (m.ButtonIndex == MouseButton.WheelUp ? 1 / 1.2f : 1.2f));
                Look(Middle + under - Ground(m.Position), Wide);   // what's under the pointer stays there
                break;
            case InputEventMouseMotion m:
                if (_pressed is { } from && from.DistanceTo(m.Position) > 5) _pressed = null;   // it's a drag
                if (_held is { } held) Look(Middle + held - Ground(m.Position), Wide);
                _pointer = m.Position;
                Pointer = m.Position;
                Pointed?.Invoke(Underground ? null : At(m.Position), Underground ? null : ClosedAt(m.Position));
                return;
            case InputEventKey { Pressed: true } k:
                Vector2? step = k.Keycode switch { Key.Left => Vector2.Left, Key.Right => Vector2.Right, Key.Up => Vector2.Up, Key.Down => Vector2.Down, _ => null };
                if (step is { } s) Look(Middle + s * Wide * .06f, Wide);
                else if (k.Keycode is Key.Plus or Key.Equal or Key.KpAdd) Look(Middle, Wide / 1.2f);
                else if (k.Keycode is Key.Minus or Key.KpSubtract) Look(Middle, Wide * 1.2f);
                else return;
                break;
            default: return;
        }
        AcceptEvent();
    }
}
