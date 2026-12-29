// Inside a building with its front off: every instance in a room of its own, and the properties of the one that's chosen (#85).
// In 2D the same rooms are drawn flat, straight from the front.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Inside : VBoxContainer
{
    const float Lens = 16, Lean = 7;   // degrees: narrow, and from a little above
    static readonly Vector3 Sun = new(.35f, .7f, 1);

    readonly SubViewport _port = new() { RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, GuiDisableInput = true, OwnWorld3D = true };
    readonly Camera3D _camera = new() { KeepAspect = Camera3D.KeepAspectEnum.Height };
    readonly List<Button> _signs = [];
    readonly List<Node> _drawn = [];
    TextureRect _picture = null!;
    Tree _properties = null!;
    readonly StyleBoxFlat _board = new() { BgColor = new Color("#16324a"), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 }, _pointed = new() { BgColor = new Color("#8a4b00"), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 };
    Label _class = null!, _says = null!, _legend = null!;
    Func<int, Mesh> _mesh = null!;
    string _name = "";
    float _sharp = 1;
    House? _house;
    IReadOnlyList<Resident> _residents = [];
    Vector3 _aim;
    float _far = 60;

    internal event Action? Left;
    internal IReadOnlyList<Button> Signs => _signs;   // one for each resident, in order

    public override void _Ready()
    {
        _picture = GetNode<TextureRect>("%House");
        _properties = GetNode<Tree>("%Properties");
        (_class, _says, _legend) = (GetNode<Label>("%Class"), GetNode<Label>("%Says"), GetNode<Label>("%Legend"));
        AddChild(_port);
        _port.AddChild(_camera);
        GetNode<Button>("%Back").Pressed += Leave;
        _picture.Resized += Frame;
        _picture.GuiInput += Click;
        _properties.CreateItem();   // the root row, which is hidden
        _properties.SetColumnTitle(0, "Property");
        _properties.SetColumnTitle(1, "Value");
    }

    // mesh gives a model's mesh. half draws a quarter of the pixels, for when the processor has to draw.
    internal void SetUp(Func<int, Mesh> mesh, bool threeD, bool half)
    {
        _mesh = mesh;
        _sharp = GetWindow().ContentScaleFactor / (half ? 2 : 1);
        _camera.Projection = threeD ? Camera3D.ProjectionType.Perspective : Camera3D.ProjectionType.Orthogonal;
        _camera.Fov = Lens;
        _port.Msaa3D = Viewport.Msaa.Msaa4X;
        var air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("#cfe3ee"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("#eef2f6"), AmbientLightEnergy = .55f
        };
        _port.AddChild(new WorldEnvironment { Environment = air });
        var light = new DirectionalLight3D { LightEnergy = .6f, LightColor = new Color("#fff6e8") };
        _port.AddChild(light);
        light.LookAtFromPosition(Sun, Vector3.Zero);
        _picture.Texture = _port.GetTexture();
    }

    // The door opens at once, before anyone can be seen.
    internal void Enter(string name, string named)
    {
        Clear();
        (_name, _class.Text) = (name, named);
        Say("Reading...");
        Show();
        GetNode<Button>("%Back").GrabFocus();
    }

    internal void Say(string text)
    {
        _says.Text = text;
        _says.Visible = text != "";
        _picture.Visible = text == "";
    }

    // model is the building on the map. named is said again, because the count can be older than what was read just now.
    internal void Furnish(string model, IReadOnlyList<Resident> residents, string named)
    {
        _class.Text = named;
        (_house, _residents) = (new House(_name, model, residents), residents);
        var grass = Art.Of("grass");
        var (size, scale) = (Art.Models[grass].Size, 80f);
        // One tile of grass, stretched under the house and to the horizon behind it.
        var things = _house.Things.Append(new Thing(grass, _house.Wide / 2, -.16f - (float)size[1], 0, 0, scale / (float)size[0], 1, scale / 2 / (float)size[2]));
        foreach (var g in things.GroupBy(t => t.Model))
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = _mesh(g.Key), InstanceCount = g.Count() };
            foreach (var (t, n) in g.Select((t, n) => (t, n)))
            {
                var basis = new Basis(Vector3.Up, Mathf.DegToRad(t.Degrees)) * Basis.FromScale(new Vector3(t.Wide, t.High, t.Deep));
                many.SetInstanceTransform(n, new Transform3D(basis, new Vector3(t.X, t.Y - (float)Art.Models[t.Model].Low * t.High, t.Z)));
            }
            var node = new MultiMeshInstance3D { Multimesh = many };
            _port.AddChild(node);
            _drawn.Add(node);
        }
        for (var n = 0; n < residents.Count; n++)
        {
            var (who, note) = (n, House.Note(_name, residents[n]));
            var sign = new Button { Text = House.Title(_name, residents[n], n) + (note == "" ? "" : "\n" + note), ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            sign.TooltipText = sign.Text;
            sign.AddThemeStyleboxOverride("normal", _board);
            sign.AddThemeStyleboxOverride("hover", _pointed);
            sign.AddThemeStyleboxOverride("pressed", _pointed);
            sign.Pressed += () => Choose(who);
            _picture.AddChild(sign);
            _signs.Add(sign);
        }
        _legend.Text = House.Legend(_name);
        _legend.Visible = _legend.Text != "";
        Say("");
        Frame();
        _signs[0].GrabFocus();
    }

    void Choose(int who)
    {
        foreach (var row in _properties.GetRoot().GetChildren()) row.Free();
        foreach (var (property, value) in _residents[who].Properties)
        {
            var (row, text) = (_properties.CreateItem(), Resident.Text(value));
            row.SetText(0, property);
            row.SetText(1, text);
            row.SetTooltipText(1, text);
        }
        _properties.Show();
        _properties.ScrollToItem(_properties.GetRoot().GetFirstChild());
    }

    void Leave() { if (Visible) Left?.Invoke(); }

    internal void Close()
    {
        Hide();
        Clear();
    }

    void Clear()
    {
        foreach (var n in _drawn.Concat(_signs)) n.QueueFree();
        _drawn.Clear();
        _signs.Clear();
        (_house, _residents) = (null, []);
        _properties.Hide();
        _legend.Hide();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!IsVisibleInTree() || !e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Leave();
    }

    void Click(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } m || _house == null) return;
        for (var n = 0; n < _signs.Count; n++) if (RoomOf(n).HasPoint(m.Position)) { _signs[n].GrabFocus(); Choose(n); return; }
    }

    // ---------- the view ----------

    static readonly Vector3 Up = new(0, MathF.Cos(Mathf.DegToRad(Lean)), -MathF.Sin(Mathf.DegToRad(Lean))), Back = new(0, MathF.Sin(Mathf.DegToRad(Lean)), MathF.Cos(Mathf.DegToRad(Lean)));

    // How many metres there are from the middle of the picture to its top, where the camera is aimed.
    float Half => _far * MathF.Tan(Mathf.DegToRad(Lens / 2));

    // Where a place in the house is, in the picture.
    Vector2 On(Vector3 at)
    {
        var from = at - _aim;
        var near = _camera.Projection == Camera3D.ProjectionType.Perspective ? _far / (_far - from.Dot(Back)) : 1;
        var tall = _picture.Size.Y / 2;
        return _picture.Size / 2 + new Vector2(from.X, -from.Dot(Up)) * near / Half * tall;
    }

    // A resident's room in the picture, at its open front.
    internal Rect2 RoomOf(int who)
    {
        var r = _house!.Rooms.First(r => r.Resident == who);
        var low = On(new Vector3(r.X, r.Y, House.Deep / 2));
        return new Rect2(low, On(new Vector3(r.X + House.RoomWide, r.Y + House.FloorHigh, House.Deep / 2)) - low).Abs();
    }

    // Fits the whole house into the picture, with room for the signs below it, and puts the signs up: the ground floor's under the
    // house and the upper floor's on the roof, so that they hide nothing in a room.
    void Frame()
    {
        if (_house == null || _picture.Size.X < 50 || _picture.Size.Y < 50) return;
        const float edge = 12, below = 68;
        var (low, high) = (new Vector3(-.5f, -.2f, -House.Deep / 2), new Vector3(_house.Wide + .5f, _house.High + 4, House.Deep / 2 + .3f));
        if (Art.HasRooms) high.Y = _house.Things.Max(t => t.Y + (float)Art.Models[t.Model].Size[1] * t.High);
        var free = _picture.Size - new Vector2(edge * 2, edge + below);
        (_aim, _far) = ((low + high) / 2, 60);
        for (var n = 0; n < 40; n++)
        {
            Vector2 least = new(1e9f, 1e9f), most = -least;
            foreach (var x in new[] { low.X, high.X }) foreach (var y in new[] { low.Y, high.Y }) foreach (var z in new[] { low.Z, high.Z }) { var p = On(new Vector3(x, y, z)); (least, most) = (least.Min(p), most.Max(p)); }
            var off = ((least + most) / 2 - new Vector2(edge, edge) - free / 2) * Half / (_picture.Size.Y / 2);
            _aim += new Vector3(off.X, 0, 0) - Up * off.Y;
            _far *= 1 + (Math.Max((most.X - least.X) / free.X, (most.Y - least.Y) / free.Y) - 1) * .8f;
        }
        (_camera.Near, _camera.Far, _camera.Size) = (Math.Max(_far - 30, .5f), _far + 60, Half * 2);
        _camera.LookAtFromPosition(_aim + Back * _far, _aim);
        for (var n = 0; n < _signs.Count; n++)
        {
            var (room, sign) = (RoomOf(n), _signs[n]);
            // Two signs side by side have the width of the picture between them, and never touch.
            var wide = _house.Rooms.Count == 1 ? _picture.Size.X - 8 : Math.Min(_picture.Size.X / 2 - 8, room.Size.X * (House.RoomWide + House.Hall) / House.RoomWide - 8);
            sign.Size = new Vector2(Math.Min(wide, 300), 0);   // as high as its text
            var y = _house.Rooms[n].Y > 0 ? room.Position.Y - sign.Size.Y - 6 : room.End.Y + 8;
            sign.Position = new Vector2(room.GetCenter().X - sign.Size.X / 2, y).Clamp(new Vector2(2, 2), _picture.Size - sign.Size - new Vector2(2, 2));
        }
        _port.Size = new Vector2I(Math.Max(2, (int)(_picture.Size.X * _sharp)), Math.Max(2, (int)(_picture.Size.Y * _sharp)));
        _port.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
}
