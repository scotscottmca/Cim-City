// Going into a house without leaving the city (#85): the camera flies to it, what stands in the way sinks, the roof lifts off and the
// two walls nearest the viewer go down. Out is the same backwards. With no graphics card, or where Windows is set to show no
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

    // A place to look from: what's in the middle, how far away that is, how far round from the south and how far up, in radians.
    readonly record struct View(Vector3 Middle, float Far, float Round, float High)
    {
        public Vector3 Back => new(MathF.Sin(Round) * MathF.Cos(High), MathF.Sin(High), MathF.Cos(Round) * MathF.Cos(High));
    }

    Building? _home;    // the user is inside, or on the way in or out
    Building? _taken;   // the same, when its model has been taken apart
    Model _model = null!;
    House? _house;
    Transform3D _place;   // from metres in the house to tiles
    View _inside;
    float _time, _goal;
    readonly HashSet<Piece> _away = [];
    readonly List<Node> _visit = [];   // everything that's there for the visit
    readonly List<GeometryInstance3D> _roof = [], _front = [], _sinking = [];
    float _sink;
    bool _atOnce, _paused;

    internal Model Home => _model;   // the model of the house the user is in
    internal bool Indoors => _home != null;
    internal bool Furnished => _house != null;
    internal bool Open => Indoors && _time > 0 && _time == _goal && (_house != null || !Art.HasRooms);
    internal float Openness => _house == null ? 0 : Ease((_time - 2.1f) / (Opened - 2.1f));
    internal float Distance { get; private set; }   // of the camera
    internal event Action? Posed;                    // the picture of the open house has changed
    internal event Action<int>? RoomClicked;

    static float Ease(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
    static View Between(View a, View b, float u) => new(a.Middle.Lerp(b.Middle, u), a.Far * MathF.Pow(b.Far / a.Far, u), Mathf.Lerp(a.Round, b.Round, u), Mathf.Lerp(a.High, b.High, u));
    View OnMap => new(new Vector3(Middle.X, 0, Middle.Y), Wide / 2 / MathF.Tan(Mathf.DegToRad(Lens / 2)), 0, Mathf.DegToRad(Tilt));

    internal void GoIn(Building b)
    {
        if (Indoors) Settle();
        var piece = Scenery.House(b, _bands[b]);
        (_home, _model, _time, _goal, _paused) = (b, Art.Models[piece.Model], 0, Flight, false);
        _atOnce = !_threeD || _half || DisplayServer.AccessibilityShouldReduceAnimation() == 1;
        if (_camera == null) SetUp3D();
        if (!_threeD) { _port.Disable3D = false; _camera!.MakeCurrent(); foreach (var l in _layers) l.Hide(); }

        _place = new Transform3D(Basis.FromScale(Vector3.One * (float)_model.Scale) * new Basis(Vector3.Up, -piece.Turn * MathF.PI / 2), new Vector3(piece.X, -(float)(_model.Low * _model.Scale), piece.Y));
        var way = _place.Basis * From;
        _inside = new View(Vector3.Zero, 1, MathF.Atan2(way.X, way.Z), MathF.Atan2(way.Y, new Vector2(way.X, way.Z).Length()));
        FitHouse();

        // What stands between the viewer and the house. A viewer who isn't there yet looks from the south.
        var near = _blocks.Values.SelectMany(Upright).Where(p => Math.Abs(p.X - piece.X) < 4 && Math.Abs(p.Y - piece.Y) < 4 && p != piece).ToList();
        foreach (var p in near) if (new[] { 0, _inside.Round }.Any(round => Hides(p, round))) _away.Add(p);
        if (_model.InView != null)
        {
            _taken = b;
            foreach (var (part, list) in new (string, List<GeometryInstance3D>?)[] { ("shell", null), ("front", _front), ("roof", _roof) }) Bring(Art.Of($"{part}-{_model.Scheme}"), Transform3D.Identity, list);
        }
        if (_threeD)
        {
            _sink = _away.Select(p => Art.Models[p.Model].Height).DefaultIfEmpty().Max() + .1f;
            foreach (var g in _away.GroupBy(p => p.Model)) { var node = (GeometryInstance3D)Draw3D(g.Key, [.. g], 1); _sinking.Add(node); _visit.Add(node); }
        }
        else
        {
            var all = _blocks.Values.SelectMany(k => k.Roads.Concat(Paved(k)).Concat(Upright(k))).Where(p => Math.Abs(p.X - piece.X) < 5 && Math.Abs(p.Y - piece.Y) < 5 && !_away.Contains(p));
            foreach (var g in all.GroupBy(p => p.Model)) _visit.Add(Draw3D(g.Key, [.. g], 1));
            _visit.Add(Draw3D(_grass.Model, [_grass], Math.Max(_all.Size.X, _all.Size.Y) + _widest * 4));
        }
        DrawAround();
        Walk(0);

        bool Hides(Piece p, float round)
        {
            Vector2 from = new(p.X - piece.X, p.Y - piece.Y), to = new(MathF.Sin(round), MathF.Cos(round));
            var along = from.Dot(to);
            return along > .3f && Math.Abs(from.Cross(to)) < 1.2f && Art.Models[p.Model].Height > (along - .95f) * 1.3f;
        }
    }

    // The blocks round the house once more, without what's away now, or with it again.
    void DrawAround()
    {
        var (x, y) = (_home!.At.X, _home.At.Y);
        foreach (var at in new[] { -4, 4 }.SelectMany(i => new[] { -4, 4 }.Select(j => BlockAt(x + i, y + j))).Distinct()) if (_blocks.TryGetValue(at, out var block)) DrawBlock(block);
    }

    // Who lives there is known: once the camera has arrived, the roof comes off.
    internal void Furnish(House house)
    {
        (_house, _goal) = (house, Opened);
        foreach (var (model, part) in house.Parts) if (part == Part.Stays && !Art.Models[model].Name.StartsWith("shell-")) Bring(model, Transform3D.Identity, null);
        foreach (var b in house.Boxes) Bring(b.Model, new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(b.Degrees)), new Vector3(b.X, b.Y, b.Z)), null);
        if (_air != null && !_half && _threeD) (_air.SsaoEnabled, _air.SsaoRadius, _air.SsaoIntensity) = (true, .6f * (float)_model.Scale, 2);   // where things touch
        Walk(0);
    }

    void Bring(int model, Transform3D at, List<GeometryInstance3D>? list)
    {
        var node = new MeshInstance3D { Mesh = MeshOf(model), Transform = _place * at };
        _port.AddChild(node);
        _visit.Add(node);
        list?.Add(node);
    }

    // Closes the house, and goes back to where the view was.
    internal void GoOut()
    {
        if (!Indoors) return;
        (_goal, _paused) = (0, false);
        Walk(0);
    }

    void Walk(float delta)
    {
        if (_paused || _time == _goal && delta > 0) return;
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
        foreach (var n in _roof) { n.Transform = _place * new Transform3D(Basis.Identity, Vector3.Up * Up * lift); n.Transparency = fade; n.Visible = fade < 1; n.CastShadow = lift > 0 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On; }
        foreach (var n in _front) { n.Transform = _place * new Transform3D(Basis.Identity, Vector3.Down * Down * fall); n.Visible = fall < 1; }
        foreach (var n in _sinking) { n.Position = Vector3.Down * _sink * Ease(time / .6f); n.Visible = time < .6f; }
        if (_air != null) _air.AmbientLightEnergy = Ambient + .15f * Openness;   // the walls keep much of the sun out of the rooms
        Redraw();
        Posed?.Invoke();
    }

    // Out of the house, and everything stands where it was.
    void Settle()
    {
        foreach (var n in _visit) n.QueueFree();
        foreach (var l in new[] { _roof, _front, _sinking }) l.Clear();
        _visit.Clear();
        _away.Clear();
        _taken = null;
        DrawAround();
        (_home, _house, _time, _goal) = (null, null, 0, 0);
        if (_air != null) (_air.SsaoEnabled, _air.AmbientLightEnergy) = (false, Ambient);
        if (!_threeD) { _camera!.ClearCurrent(false); _port.Disable3D = true; foreach (var l in _layers) l.Show(); }
        Redraw();
    }

    // Where the viewer has to be to see all of the house, however wide the picture is, with room for the signs.
    void FitHouse()
    {
        if (Size.X < 50 || Size.Y < 50) return;
        var s = _model.Size;
        var fit = _model.InView ?? [-s[0] / 2, 0, -s[2] / 2, s[0] / 2, s[1], s[2] / 2];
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
        _inside = v;
    }

    // ---------- the rooms in the picture ----------

    Vector2 InPicture(Vector3 metres) => _camera!.UnprojectPosition(_place * metres) * Size / _port.Size;

    internal Vector2 SignOf(int who) => _house!.Rooms[who].Sign is var s ? InPicture(new Vector3((float)s[0], (float)s[1], (float)s[2])) : default;

    internal IEnumerable<Vector2> Boxes => _house!.Boxes.Select(b => InPicture(new Vector3(b.X, b.Y + .15f, b.Z)));   // for the tests

    // The middle of a resident's room.
    internal Vector2 RoomOf(int who) => _house!.Rooms[who].Room is var r ? InPicture(new Vector3((float)(r[0] + r[3]) / 2, (float)r[1], (float)(r[2] + r[5]) / 2)) : default;

    internal int? RoomAt(Vector2 on)
    {
        if (!Open || _house!.Rooms.Count == 0) return null;
        var (from, way) = Ray(on);
        var back = _place.AffineInverse();
        (from, way) = (back * from, back.Basis * way);
        var at = from + way * (((float)_house.Rooms[0].Room[1] - from.Y) / way.Y);
        for (var n = 0; n < _house.Rooms.Count; n++) if (_house.Rooms[n].Room is var r && at.X >= r[0] && at.X <= r[3] && at.Z >= r[2] && at.Z <= r[5]) return n;
        return null;
    }
}
