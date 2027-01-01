// Going into a building without leaving the city (#85): the camera flies to it, what stands in the way sinks, the roof of a house lifts off and the
// two walls nearest the viewer go down, as do a shop's, or the front of a block of flats lifts off. Out is the same backwards. With no graphics card, or where Windows is set to show no
// animations, it's there at once. In 2D the house and its neighbourhood are drawn in 3D for as long as the user is inside.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    const float Flight = 1.5f, Opened = 2.5f, Hurry = 1.6f;   // in seconds: when the camera has arrived, and when the house is open. The way out is faster
    const float Up = 5, Down = 2.6f;                          // in metres: how far the roof and the front go
    static readonly Vector3 From = new(-7.6f, 17.5f, -10.9f); // where the viewer is from an open house, whose front is towards -z
    static readonly Vector3 Facing = new(-8, 8.5f, -31);      // and from a block of flats
    static readonly Vector3 Above = new(6.6f, 12.6f, -10.6f); // and from a shop
    static readonly Vector3 Toward = new(46, 50, -84);        // and from the computer's tower, which has no inside: the camera only flies to it
    static readonly Vector3 Away = new(0, 8.5f, -2.5f);       // in metres: where the front of a block goes
    const float Nearer = .7f;                                 // in seconds: how long the view takes to move in to one flat

    // A place to look from: what's in the middle, how far away that is, how far round from the south and how far up, in radians.
    readonly record struct View(Vector3 Middle, float Far, float Round, float High)
    {
        public Vector3 Back => new(MathF.Sin(Round) * MathF.Cos(High), MathF.Sin(High), MathF.Cos(Round) * MathF.Cos(High));
    }

    Building? _home;    // the user is inside, or on the way in or out
    Building? _taken;   // the same, when its model has been taken apart
    Model _model = null!;
    Interior? _house;
    Transform3D _place;   // from metres in the house to tiles
    View _inside, _whole, _near;   // where the viewer is, to see all of it, and to see one flat
    int? _who;                     // whose flat that is
    float _closer;                 // from 0, for all of it, to 1
    float _time, _goal;
    readonly HashSet<Piece> _away = [];
    readonly List<Node> _visit = [];   // everything that's there for the visit
    readonly List<(GeometryInstance3D node, Vector3 at)> _roof = [], _front = [], _within = [];
    readonly List<(MeshInstance3D node, int surface, int flat)> _panes = [];
    readonly List<GeometryInstance3D> _sinking = [];
    float _sink;
    bool _atOnce, _paused;
    internal bool AtOnce { get => _atOnce; set => _atOnce = value; }   // whether the rest of this visit has no flights
    internal bool Flies;   // whether there's a way in and out to see at all

    double[]? _box;   // what the view has moved in to

    internal Model Home => _model;   // the model of the house the user is in
    internal static Model ModelOf(Building b, int size) => Art.Models[Scenery.House(b, size).Model];
    internal bool Indoors => _home != null;
    internal bool Furnished => _house != null;
    internal bool Open => Indoors && _time > 0 && _time == _goal && _closer == (_box == null ? 0 : 1) && (_house != null || !Art.HasRooms || _model.InView == null);   // some never open: the computer's tower, and the house of a class with no instances
    internal float Openness => _house == null ? 0 : Ease((_time - 2.1f) / (Opened - 2.1f));
    internal float Distance { get; private set; }   // of the camera
    internal bool CloseUp => _box != null;           // the view has moved in to one flat or some shelves, or is on its way there
    internal event Action? Posed;                    // the picture of the open house has changed
    internal event Action<int>? RoomClicked;

    static float Ease(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
    static View Between(View a, View b, float u) => new(a.Middle.Lerp(b.Middle, u), a.Far * MathF.Pow(b.Far / a.Far, u), Mathf.Lerp(a.Round, b.Round, u), Mathf.Lerp(a.High, b.High, u));
    View OnMap => new(new Vector3(Middle.X, 0, Middle.Y), Wide / 2 / MathF.Tan(Mathf.DegToRad(Lens / 2)), 0, Mathf.DegToRad(Tilt));

    // atOnce skips the flight where there would be one. size is the building's, if not the one it has on the map.
    internal void GoIn(Building b, bool atOnce = false, int? size = null)
    {
        if (Indoors) Settle();
        var piece = Scenery.House(b, size ?? _sizes[b]);
        (_home, _model, _time, _goal, _paused, _who, _box, _closer) = (b, Art.Models[piece.Model], 0, Flight, false, null, null, 0);
        _atOnce = atOnce || !Flies;
        if (_camera == null) SetUp3D();
        if (!_threeD) { _port.Disable3D = false; _camera!.MakeCurrent(); foreach (var l in _layers) l.Hide(); }

        _place = new Transform3D(Basis.FromScale(Vector3.One * (float)_model.Scale) * new Basis(Vector3.Up, -piece.Turn * MathF.PI / 2), new Vector3(piece.X, _model.Rise, piece.Y));
        // A model that never opens can have its front on the far side. The viewer stays on the near one, as on the map.
        var way = (_model.InView == null && _model.Narrow == null ? new Basis(Vector3.Up, MathF.PI) : _place.Basis) * (_model.Flats != null ? Facing : _model.Trade != null ? Above : _model.Narrow != null ? Toward : From);
        _inside = new View(Vector3.Zero, 1, MathF.Atan2(way.X, way.Z), MathF.Atan2(way.Y, new Vector2(way.X, way.Z).Length()));
        FitHouse();

        // What stands between the viewer and the house. A viewer who isn't there yet looks from the south.
        var near = _blocks.Values.SelectMany(Upright).Where(p => Math.Abs(p.X - piece.X) < 4 && Math.Abs(p.Y - piece.Y) < 4 && p != piece).ToList();
        foreach (var p in near) if (new[] { 0, _inside.Round }.Any(round => Hides(p, round))) _away.Add(p);
        if (_model.InView != null)
        {
            _taken = b;
            foreach (var part in _model.Flats != null ? Flats.Outside(_model) : _model.Trade != null ? Shop.Outside(_model) : House.Outside(_model)) Bring(part);
        }
        if (_threeD)
        {
            _sink = _away.Select(p => Art.Models[p.Model].Height).DefaultIfEmpty().Max() + .1f;
            foreach (var g in _away.GroupBy(p => p.Model)) { var node = (GeometryInstance3D)Draw3D(g.Key, [.. g], 1); _sinking.Add(node); _visit.Add(node); }
        }
        else
        {
            var reach = _model.Narrow != null ? 12 : 5;   // the tower is seen from further away
            var all = _blocks.Values.SelectMany(k => k.Roads.Concat(Paved(k)).Concat(Upright(k))).Where(p => Math.Abs(p.X - piece.X) < reach && Math.Abs(p.Y - piece.Y) < reach && !_away.Contains(p));
            foreach (var g in all.GroupBy(p => p.Model)) _visit.Add(Draw3D(g.Key, [.. g], 1));
            _visit.Add(Draw3D(_grass.Model, [_grass], Math.Max(_all.Size.X, _all.Size.Y) + _widest * 4));
        }
        DrawAround();
        Walk(0);

        bool Hides(Piece p, float round)
        {
            Vector2 from = new(p.X - piece.X, p.Y - piece.Y), to = new(MathF.Sin(round), MathF.Cos(round));
            var along = from.Dot(to);
            return along > .3f && Math.Abs(from.Cross(to)) < 1.2f && Art.Models[p.Model].Height > (along - .95f) * MathF.Tan(_inside.High);
        }
    }

    // The blocks round the house once more, without what's away now, or with it again.
    void DrawAround()
    {
        var (x, y) = (_home!.At.X, _home.At.Y);
        foreach (var at in new[] { -4, 4 }.SelectMany(i => new[] { -4, 4 }.Select(j => BlockAt(x + i, y + j))).Distinct()) if (_blocks.TryGetValue(at, out var block)) DrawBlock(block);
    }

    // Who lives there is known: the windows light up, and once the camera has arrived, the building opens.
    internal void Furnish(Interior house)
    {
        (_house, _goal) = (house, Opened);
        foreach (var part in house.Parts) if (part.Part == Part.Inside) Bring(part);
        foreach (var b in house.Boxes) Bring(new Fitting(b.Model, Part.Inside, b.X, b.Y, b.Z), b.Degrees);
        if (house is Shop shop) Stock(shop);
        LightWindows();
        if (_air != null && !_half && _threeD) (_air.SsaoEnabled, _air.SsaoRadius, _air.SsaoIntensity) = (true, .6f * (float)_model.Scale, 2);   // where things touch
        Walk(0);
    }

    void Bring(Fitting f, float degrees = 0)
    {
        var (mesh, at) = (MeshOf(f.Model), new Vector3(f.X, f.Y, f.Z));
        var node = new MeshInstance3D { Mesh = mesh, Transform = _place * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(degrees)), at) };
        // A block of flats comes in two colours, which are two pictures for the same model.
        var picture = _model.Flats != null && Art.Models[f.Model].Texture is "flats-1.png" ? $"flats-{_model.Scheme}.png" : Art.Models[f.Model].Texture;
        for (var n = 0; n < mesh.GetSurfaceCount(); n++)
        {
            var side = mesh.SurfaceGetMaterial(n).ResourceName switch { "glass-left" => f.Left, "glass-right" => f.Right, _ => -1 };
            if (side >= 0) _panes.Add((node, n, side));
            else if (picture != null && (f.Warm || picture != Art.Models[f.Model].Texture)) node.SetSurfaceOverrideMaterial(n, Painted(picture, f.Warm));
        }
        _port.AddChild(node);
        _visit.Add(node);
        _rooms.Add((node, f.Flat));
        (f.Part switch { Part.Roof => _roof, Part.Front => _front, Part.Inside => _within, _ => null })?.Add((node, at));
    }

    // A question: the rooms of those that match stay as they were, and the others go dark. Null for no question.
    internal void Darken(bool[]? match)
    {
        if (_house == null || _house.Rooms.Count == 0) return;
        _dark = [.. Enumerable.Range(0, _house.Rooms.Count).Where(n => match != null && !match[n])];
        foreach (var (node, _) in _rooms) node.MaterialOverlay = null;
        LightWindows();
        if (_dark.Count > 0)
        {
            // A flat has its own walls and furniture. A house has them all in one model, so there it goes by where each room is.
            var flats = (_house as Flats)?.Homes;
            var dark = flats == null ? null : _dark.Select(n => flats[n]).ToHashSet();
            var rooms = _dark.Select(n => _house.Rooms[n].Room).ToList();
            var shade = new ShaderMaterial { Shader = Gloom };
            shade.SetShaderParameter("strength", AsItLooks ? .7f : .9f);
            shade.SetShaderParameter("back", new Projection(_place.AffineInverse()));
            shade.SetShaderParameter("count", dark == null ? rooms.Count : 0);
            if (dark == null)
            {
                // The rooms of a house, with up to four values each: the least x and z, then the most.
                var floors = new Vector4[House.Most];
                for (var n = 0; n < rooms.Count; n++) floors[n] = new((float)rooms[n][0] - .03f, (float)rooms[n][2] - .03f, (float)rooms[n][3] + .03f, (float)rooms[n][5] + .03f);
                shade.SetShaderParameter("floors", floors);
            }
            foreach (var (node, flat) in _rooms) if (dark == null || dark.Contains(flat)) node.MaterialOverlay = shade;
        }
        Redraw();
        Posed?.Invoke();
    }
    readonly List<(GeometryInstance3D node, int flat)> _rooms = [];   // everything in the building, and the flat it's in
    HashSet<int> _dark = [];

    internal bool IsDark(int who) => _dark.Contains(who);

    // Shadow over what's already drawn: over all of a model, or over some of the rooms in it.
    Shader Gloom => _gloom ??= new Shader { Code = """
        shader_type spatial;
        render_mode unshaded, cull_back, depth_draw_never, shadows_disabled, fog_disabled;
        uniform float strength;
        uniform mat4 back;
        uniform int count;
        uniform vec4 floors[4];
        varying vec3 at;
        void vertex() { at = (back * MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
        void fragment() {
            bool dark = count == 0;
            for (int n = 0; n < count; n++) if (at.x > floors[n].x && at.z > floors[n].y && at.x < floors[n].z && at.z < floors[n].w) dark = true;
            if (!dark) discard;
            ALBEDO = vec3(0.0);
            ALPHA = strength;
        }
        """ };
    Shader? _gloom;

    void LightWindows()
    {
        if (_house is not Flats flats) return;
        var dark = _dark.Select(n => flats.Homes[n]).ToHashSet();
        foreach (var (node, surface, flat) in _panes) node.SetSurfaceOverrideMaterial(surface, flats.Lit[flat] && !dark.Contains(flat) ? Lamp : null);
    }

    // Glass with a light behind it.
    StandardMaterial3D Lamp => _lamp ??= new() { AlbedoColor = new Color("#ffd27d"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    StandardMaterial3D? _lamp;

    // The same paint from another picture, or as it looks where the lights are on.
    StandardMaterial3D Painted(string picture, bool warm)
    {
        if (_paints.TryGetValue((picture, warm), out var paint)) return paint;
        var texture = Sheet(picture);
        paint = new StandardMaterial3D { AlbedoTexture = texture, TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest, Roughness = 1 };
        if (warm) (paint.EmissionEnabled, paint.EmissionTexture, paint.Emission, paint.EmissionOperator, paint.EmissionEnergyMultiplier) = (true, texture, new Color("#ffdcaa"), BaseMaterial3D.EmissionOperatorEnum.Multiply, .35f);
        return _paints[(picture, warm)] = paint;
    }
    readonly Dictionary<(string, bool), StandardMaterial3D> _paints = [];

    // Closes the house, and goes back to where the view was.
    internal void GoOut()
    {
        if (!Indoors) return;
        (_goal, _paused) = (0, false);
        Walk(0);
    }

    void Walk(float delta)
    {
        if (_paused) return;
        var closer = _box != null && _goal > 0 ? 1 : 0;
        if (_closer != closer)
        {
            _closer = _atOnce ? closer : Mathf.MoveToward(_closer, closer, delta / Nearer);
            _inside = Between(_whole, _near, Ease(_closer));
            if (_time == _goal && delta > 0) { Redraw(); Posed?.Invoke(); }
        }
        if (_time == _goal && delta > 0) return;
        _time = _atOnce ? _goal : Mathf.MoveToward(_time, _goal, delta * (_goal == 0 ? Hurry : 1));
        if (_time == 0 && _goal == 0) Settle(); else Stage(_time);
    }

    // For the tests: stops the way in after this many seconds.
    internal void Pose(float time)
    {
        _paused = true;
        Stage(time);
    }

    void Stage(float time)
    {
        _time = time;
        var (lift, fade, fall) = (Ease((time - Flight) / .9f), Ease((time - 1.9f) / .45f), Ease((time - 1.6f) / .75f));
        var down = _model.Trade != null ? (float)_model.Size[1] : Down;
        foreach (var (n, _) in _roof) { n.Transform = _place * new Transform3D(Basis.Identity, Vector3.Up * Up * lift); n.Transparency = fade; n.Visible = fade < 1; n.CastShadow = lift > 0 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On; }
        foreach (var (n, at) in _front)
        {
            var flats = _model.Flats != null;
            n.Transform = _place * new Transform3D(Basis.Identity, at + (flats ? Away * lift : Vector3.Down * down * fall));
            (n.Transparency, n.Visible) = (flats ? fade : 0, flats ? fade < 1 : fall < 1);
        }
        foreach (var (n, _) in _within) n.Visible = _model.Flats == null && _model.Trade == null || lift > 0;   // seen through no window, so not drawn before
        foreach (var n in _sinking) { n.Position = Vector3.Down * _sink * Ease(time / .6f); n.Visible = time < .6f; }
        if (_air != null) _air.AmbientLightEnergy = Ambient + .15f * Openness;   // the walls keep much of the sun out of the rooms
        Redraw();
        Posed?.Invoke();
    }

    // Out of the house, and everything stands where it was.
    void Settle()
    {
        foreach (var n in _visit) n.QueueFree();
        foreach (var l in new[] { _roof, _front, _within }) l.Clear();
        _sinking.Clear();
        _shelves.Clear();
        _stock.Clear();
        _panes.Clear();
        _rooms.Clear();
        _dark = [];
        _visit.Clear();
        _away.Clear();
        _taken = null;
        DrawAround();
        (_home, _house, _time, _goal, _who, _box, _closer) = (null, null, 0, 0, null, null, 0);
        if (_air != null) (_air.SsaoEnabled, _air.AmbientLightEnergy) = (false, Ambient);
        if (!_threeD) { _camera!.ClearCurrent(false); _port.Disable3D = true; foreach (var l in _layers) l.Show(); }
        Redraw();
    }

    // Where the viewer has to be to see all of the house, or one flat and the ones round it.
    void FitHouse()
    {
        if (Size.X < 50 || Size.Y < 50) return;
        var s = _model.Size;
        double[] all = [.. _model.InView ?? [-s[0] / 2, 0, -s[2] / 2, s[0] / 2, s[1], s[2] / 2]];
        if (_model.Flats is [> Flats.Few, _]) all[3] += 3;   // the signs of the floors
        _whole = Fit(all);
        if (_box != null) _near = Fit(_box);
        _inside = _box == null && _closer == 0 ? _whole : Between(_whole, _near, Ease(_closer));
    }

    // Moves in to someone's flat where they're too small to read from outside, or back out to see them all.
    internal void MoveTo(int? who)
    {
        if (_house == null || _house.Floors.Count == 0 || _who == who) return;
        _who = who;
        double[]? box = who is { } n && _house.Rooms[n].Room is var r ? [r[0] - 3, r[1] - 1.6, r[2], r[3] + 3, r[4] + 1.2, r[2] + .1] : null;
        MoveTo(box);
    }

    // The least x, y and z of what to look at, then the most, or null for the whole building.
    internal void MoveTo(double[]? box)
    {
        if (_house == null || box == null && _box == null) return;
        if (box != null && _closer > 0) (_whole, _closer) = (_inside, 0);   // from one flat to another, not by way of the whole block
        _box = box;
        if (box != null)
        {
            var from = _whole;
            FitHouse();
            (_whole, _inside) = (from, from);
        }
        else
        {
            _near = _inside;
            _closer = 1;
            FitHouse();
        }
        Walk(0);
        Posed?.Invoke();
    }

    // The place to look from that has a box in view, however wide the picture is, with room for the signs.
    View Fit(double[] fit)
    {
        var corners = (from x in new[] { 0, 3 } from y in new[] { 1, 4 } from z in new[] { 2, 5 } select _place * new Vector3((float)fit[x], (float)fit[y], (float)fit[z])).ToList();
        var half = MathF.Tan(Mathf.DegToRad(Lens / 2));
        Vector2 edge = new(14, 34), free = Size - edge * 2;
        var v = _inside with { Middle = corners.Aggregate((a, b) => a + b) / 8, Far = (corners[0] - corners[7]).Length() * 2 };
        var right = new Vector3(MathF.Cos(v.Round), 0, -MathF.Sin(v.Round));
        var up = v.Back.Cross(right);
        for (var n = 0; n < 30; n++)
        {
            var seen = corners.Select(c => c - v.Middle).Select(c => new Vector2(c.Dot(right), c.Dot(up)) / (v.Far - c.Dot(v.Back)) / half * Size.X / 2).ToList();
            Vector2 low = seen.Aggregate((a, b) => a.Min(b)), high = seen.Aggregate((a, b) => a.Max(b)), off = (low + high) / 2 * v.Far * half / (Size.X / 2);
            v = v with { Middle = v.Middle + right * off.X + up * off.Y, Far = v.Far * (1 + (Math.Max((high.X - low.X) / free.X, (high.Y - low.Y) / free.Y) - 1) * .8f) };
        }
        return v;
    }

    // ---------- the rooms in the picture ----------

    Vector2 InPicture(Vector3 metres) => _camera!.UnprojectPosition(_place * metres) * Size / _port.Size;

    internal Vector2 SignOf(int who) => _house!.Rooms[who].Sign is var s ? InPicture(new Vector3((float)s[0], (float)s[1], (float)s[2])) : default;

    internal IEnumerable<Vector2> Boxes => _house!.Boxes.Select(b => InPicture(new Vector3(b.X, b.Y + .15f, b.Z)));   // for the tests

    internal Vector2 FloorOf(int n) => _house!.Floors[n] is var f ? InPicture(new Vector3(f.X, f.Y, f.Z)) : default;

    // Everyone has a sign where there's room for all of them, or else the flat that was chosen and the ones round it.
    internal bool SignIsUp(int n)
    {
        if (_house!.Floors.Count == 0) return true;
        if (_who is not { } who) return false;
        var (a, b) = (_house.Rooms[who].Room, _house.Rooms[n].Room);
        return Math.Abs(a[0] - b[0]) < 6.5 && Math.Abs(a[1] - b[1]) < 3.5;
    }

    // In a block of flats a sign is no wider than its flat, or it would hide the next one's.
    internal float SignWidth(int n) => _house is Flats && _house.Rooms[n].Room is var r ? MathF.Abs(InPicture(new Vector3((float)r[3], (float)r[1], (float)r[2])).X - InPicture(new Vector3((float)r[0], (float)r[1], (float)r[2])).X) - 6 : 260;

    // The middle of a resident's room. In a flat that's in the opening where its front was.
    internal Vector2 RoomOf(int who) => _house!.Rooms[who].Room is var r ? _house is Flats ? InPicture(new Vector3((float)(r[0] + r[3]) / 2, (float)(r[1] + r[4]) / 2, (float)r[2])) : InPicture(new Vector3((float)(r[0] + r[3]) / 2, (float)r[1], (float)(r[2] + r[5]) / 2)) : default;

    // In a shop it's the number of a product.
    internal int? RoomAt(Vector2 point)
    {
        if (!Open || _house is null || _house.Rooms.Count == 0 && Shop == null) return null;
        var (from, way) = Ray(point);
        var back = _place.AffineInverse();
        (from, way) = (back * from, back.Basis * way);
        if (Shop is { } shop) return GoodAt(shop, from, way);
        if (_house is Flats)
        {
            var on = from + way * (((float)_house.Rooms[0].Room[2] - from.Z) / way.Z);
            for (var n = 0; n < _house.Rooms.Count; n++) if (_house.Rooms[n].Room is var r && on.X >= r[0] && on.X <= r[3] && on.Y >= r[1] && on.Y <= r[4]) return n;
            return null;
        }
        var at = from + way * (((float)_house.Rooms[0].Room[1] - from.Y) / way.Y);
        for (var n = 0; n < _house.Rooms.Count; n++) if (_house.Rooms[n].Room is var r && at.X >= r[0] && at.X <= r[3] && at.Z >= r[2] && at.Z <= r[5]) return n;
        return null;
    }
}
