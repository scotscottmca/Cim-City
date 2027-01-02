// The panel beside an open house, and the signs over its rooms (#85): who lives there, how they are, and everything the chosen one says
// about itself. CityView draws the house. A blue row and a blue sign are the same resident.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Inside : PanelContainer
{
    static readonly Color Quiet = new("#9c9c9c"), Track = new("#26364a"), Bar = new("#338ced");

    readonly List<Button> _signs = [], _rows = [];
    readonly List<Label> _floors = [];
    CityView _city = null!;
    Label _class = null!, _where = null!, _says = null!;
    ScrollContainer _body = null!;
    Tree _properties = null!;
    IReadOnlyList<Resident> _residents = [];
    Story? _story;      // of a house or a block of flats
    bool _drawn;        // whether its rooms are

    internal event Action? Left;
    internal event Action? Refreshed;                 // the class is to be read again
    internal event Action<Building>? Followed;        // a linked building was chosen
    internal IReadOnlyList<Button> Signs => _signs;   // both are one for each resident, in order. No signs where no rooms are drawn
    internal IReadOnlyList<Button> Rows => _rows;
    internal IReadOnlyList<Label> Floors => _floors;  // in a building with too many residents for a sign each, until the view moves in

    public override void _Ready()
    {
        (_city, _body, _properties) = (GetNode<CityView>("%City"), GetNode<ScrollContainer>("%Body"), GetNode<Tree>("%Properties"));
        (_class, _where, _says) = (GetNode<Label>("%Class"), GetNode<Label>("%Where"), GetNode<Label>("%Says"));
        _where.Modulate = Quiet;
        GetNode<Label>("%About").Modulate = Quiet;
        GetNode<Label>("%LinksTitle").Modulate = Quiet;
        AddThemeStyleboxOverride("panel", Box("#191919", 16));
        Edged(GetNode<Button>("%Back")).Pressed += Leave;
        Edged(GetNode<Button>("%Refresh")).Pressed += () => Refreshed?.Invoke();
        _city.Posed += PutUpSigns;
        SetUpCrowd();
        _city.RoomClicked += who => { if (_crowd != null) PickGood(who); else if (who < _rows.Count && _match?[who] != false) { _rows[who].GrabFocus(); Choose(who); } };
        _properties.CreateItem();   // the root row, which is hidden
        _properties.SetColumnTitle(0, "Property");
        _properties.SetColumnTitle(1, Value);
    }

    const string Value = "Value";

    internal static StyleBoxFlat Box(string colour, int margin)
    {
        var box = new StyleBoxFlat { BgColor = new Color(colour) };
        box.SetCornerRadiusAll(6);
        box.SetContentMarginAll(margin);
        return box;
    }

    // The panel comes at once, before anyone can be seen.
    internal void Enter(string friendly, string name, string ns)
    {
        Clear();
        (_class.Text, _where.Text) = (friendly, $"{name} in {ns}");
        Say("Reading...");
        Show();
        GetNode<Button>("%Back").GrabFocus();
    }

    internal void Say(string text)
    {
        _says.Text = text;
        _says.Visible = text != "";
        _body.Visible = text == "";
    }

    // What has changed since the class was read, or nothing. What's in the building stays as it is until the user reads it again.
    internal void PutUpNews(string text, bool reading = false)
    {
        GetNode<Label>("%NewsText").Text = text;
        GetNode<Button>("%Refresh").Disabled = reading;
        GetNode<Control>("%News").Visible = text != "";
    }
    internal string News => GetNode<Label>("%NewsText").Text;

    // Nobody lives there. What an instance of the class would tell about itself is all there is to say.
    internal void FurnishEmpty(IReadOnlyList<(string Name, string Kind)> shape) =>
        FurnishShut("In the building: nobody. The class has no instances on this device now.", shape, ("0", "instances"));

    // The building stays shut. key says why, and there's the class's definition, or null when that can't be read either.
    internal void FurnishShut(string key, IReadOnlyList<(string Name, string Kind)>? shape, params (string, string)[] tiles)
    {
        GetNode<Label>("%About").Hide();
        GetNode<Label>("%Key").Text = key;
        PutDownTiles(shape == null ? tiles : [.. tiles, ($"{shape.Count:N0}", shape.Count == 1 ? "property" : "properties")]);
        shape ??= [];
        var title = GetNode<Label>("%RowsTitle");
        (title.Text, title.Visible) = ("What an instance would tell", shape.Count > 0);
        _properties.SetColumnTitle(1, "Kind of value");
        PutDown(shape);
        _properties.Visible = shape.Count > 0;
        Say("");
    }

    // home is what's drawn, or null where no rooms are. asks answers questions about them, or is null when there's nothing to ask. told is
    // whether the first one tells everything about itself at once.
    internal void Furnish(Story story, IReadOnlyList<Resident> residents, Interior? home, Crowd? asks = null, bool told = false)
    {
        (_residents, _story, _drawn) = (residents, story, home != null);
        var about = GetNode<Label>("%About");
        (about.Text, about.Visible) = (story.About, story.About != "");
        if (asks != null) LetAsk(asks, asks.Properties.Contains("Name") ? "Name" : asks.By);
        Answer();
        var bars = story.Residents.Any(r => r.Share != null);
        for (var n = 0; n < residents.Count; n++)
        {
            var (who, says) = (n, story.Residents[n]);
            var row = AddRow(says, bars, home?.Floors.Count > 0 ? n + 1 : null, () => Choose(who));
            if (home != null) AddSign(says.Title + (says.Sign == "" ? "" : "\n" + says.Sign), () => Choose(who));
        }
        foreach (var floor in home?.Floors ?? [])
        {
            var sign = Line(floor.Text, 13);
            sign.HorizontalAlignment = HorizontalAlignment.Center;
            sign.AddThemeStyleboxOverride("normal", Box("#191919e6", 5));
            _city.AddChild(sign);
            _floors.Add(sign);
        }
        Say("");
        PutUpSigns();
        _rows[0].GrabFocus();
        if (told) Choose(0);
    }

    Button AddRow(Told told, bool bars, int? number, Action chosen)
    {
        var row = Chosen(new Button { ToggleMode = true, CustomMinimumSize = new Vector2(0, told.Long != "" ? 46 : 34), TooltipText = $"{told.Title}\n{told.Sign}".Trim() }, "#191919", 8);
        row.Pressed += chosen;
        row.AddChild(Contents(told, bars, number));
        GetNode("%Rows").AddChild(row);
        _rows.Add(row);
        return row;
    }

    Button AddSign(string text, Action chosen)
    {
        var sign = Chosen(new Button { ToggleMode = true, Text = text, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, FocusMode = FocusModeEnum.None }, "#191919e6", 6);
        sign.AddThemeFontSizeOverride("font_size", 13);
        sign.TooltipText = sign.Text;
        sign.Pressed += chosen;
        _city.AddChild(sign);
        _signs.Add(sign);
        return sign;
    }

    void PutDownTiles(IReadOnlyList<(string Value, string Label)> tiles)
    {
        foreach (var (value, label) in tiles)
        {
            var (tile, lines) = (new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }, new VBoxContainer());
            tile.AddThemeStyleboxOverride("panel", Box("#232527", 8));
            lines.AddThemeConstantOverride("separation", 0);
            lines.AddChild(Line(value, 20));
            lines.AddChild(Line(label, 13, true));
            tile.AddChild(lines);
            GetNode("%Tiles").AddChild(tile);
        }
    }

    // Blue when it's chosen, and lighter under the pointer.
    static Button Chosen(Button b, string colour, int margin)
    {
        foreach (var (state, c) in new[] { ("normal", colour), ("hover", "#333a42"), ("pressed", "#1b64be"), ("hover_pressed", "#1b64be") }) b.AddThemeStyleboxOverride(state, Box(c, margin));
        return b;
    }

    // An ordinary button, with an edge so that it can be told from the panel.
    internal static Button Edged(Button b)
    {
        foreach (var (state, c) in new[] { ("normal", "#232527"), ("hover", "#333a42"), ("pressed", "#1b64be"), ("disabled", "#232527") })   // one that's off keeps its size
        {
            var box = Box(c, 6);
            box.SetBorderWidthAll(1);
            box.BorderColor = new Color("#6e6e6e");
            b.AddThemeStyleboxOverride(state, box);
        }
        return b;
    }

    internal static Label Line(string text, int size, bool quiet = false)
    {
        var line = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        line.AddThemeFontSizeOverride("font_size", size);
        if (quiet) line.AddThemeColorOverride("font_color", new Color("#c4c4c4"));
        return line;
    }

    // A row: the name, a bar with how full or busy it is, and that in words underneath.
    // In a block with a sign for each floor, its number comes first.
    Control Contents(Told told, bool bars, int? number)
    {
        var all = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        all.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, 0);
        (all.OffsetLeft, all.OffsetRight) = (8, -8);
        all.AddThemeConstantOverride("separation", 0);
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", 10);
        if (number is { } no)
        {
            var count = Line($"{no}", 13, true);
            (count.CustomMinimumSize, count.HorizontalAlignment) = (new Vector2(20, 0), HorizontalAlignment.Right);
            top.AddChild(count);
        }
        var title = Line(told.Title, 15);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        if (bars)
        {
            var bar = new ProgressBar { ShowPercentage = false, MaxValue = 1, Step = .001, Value = told.Share ?? 0, CustomMinimumSize = new Vector2(110, 9), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore, Modulate = told.Share == null ? Colors.Transparent : Colors.White };
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = Track });
            bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Bar });
            top.AddChild(bar);
        }
        if (told.Short != "")
        {
            var says = Line(told.Short, 14);
            (says.CustomMinimumSize, says.HorizontalAlignment) = (new Vector2(_wide ?? (bars && number != null ? 88 : 76), 0), HorizontalAlignment.Right);
            says.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            top.AddChild(says);
        }
        all.AddChild(top);
        if (told.Long != "")
        {
            var more = Line(told.Long, 13, true);
            more.HorizontalAlignment = HorizontalAlignment.Right;
            all.AddChild(more);
        }
        return all;
    }

    // The buildings of the classes that this one is linked to.
    internal void Link(IReadOnlyList<(string Text, Building Building)> links)
    {
        foreach (var (text, building) in links)
        {
            var link = Edged(new Button { Text = text, TooltipText = "Go to this building", Alignment = HorizontalAlignment.Left });
            link.AddThemeFontSizeOverride("font_size", 12);
            link.Pressed += () => Followed?.Invoke(building);
            GetNode("%Links").AddChild(link);
        }
        GetNode<Control>("%LinksTitle").Visible = links.Count > 0;
    }

    void Choose(int who)
    {
        for (var n = 0; n < _rows.Count; n++) _rows[n].SetPressedNoSignal(n == who);
        for (var n = 0; n < _signs.Count; n++) _signs[n].SetPressedNoSignal(n == who);
        _city.MoveTo(who);
        ShowAll(who);
    }

    // Everything that one of them says about itself.
    async void ShowAll(int who)
    {
        PutDown(_residents[who].Properties.Select(p => (p.Name, Resident.Text(p.Value))));
        _properties.Show();
        _properties.ScrollToItem(_properties.GetRoot().GetFirstChild());
        for (var n = 0; n < 2; n++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);   // until then it has no place
        if (IsInsideTree() && _properties.IsVisibleInTree()) _body.EnsureControlVisible(_properties);
    }

    void PutDown(IEnumerable<(string Property, string Text)> all)
    {
        foreach (var row in _properties.GetRoot().GetChildren()) row.Free();
        foreach (var (property, text) in all)
        {
            var row = _properties.CreateItem();
            row.SetText(0, property);
            row.SetText(1, text);
            row.SetTooltipText(1, text);
        }
    }

    void ChooseNobody()
    {
        _city.MoveTo((int?)null);
        foreach (var b in _rows.Concat(_signs)) b.SetPressedNoSignal(false);
        _properties.Hide();
    }

    // The tiles and the rows of a house or a block of flats, for what's asked. Everyone else's room goes dark, and nothing moves.
    void Answer()
    {
        _match = _asked.Count == 0 ? null : _asks!.Matching(_asked);
        foreach (var n in GetNode("%Tiles").GetChildren()) { GetNode("%Tiles").RemoveChild(n); n.QueueFree(); }
        var found = _match?.Count(m => m) ?? 0;
        PutDownTiles(_match == null ? _story!.Tiles : [($"{found:N0}", "match"), ($"{_residents.Count:N0}", "instances"), ($"{Share(found, _residents.Count)}%", "of the building")]);
        var key = GetNode<Label>("%Key");
        key.Visible = _match == null || _drawn;
        key.Text = "In the building: " + (_match == null ? _story!.Key : "what matches stays as it was, and every other room goes dark. Nothing moves.");
        var title = GetNode<Label>("%RowsTitle");
        (title.Text, title.Visible) = (found == 0 ? "Nothing matches" : "What matches", _match != null);
        for (var n = 0; n < _rows.Count; n++) _rows[n].Visible = _match?[n] != false;
        PutUpChips();
        ChooseNobody();
        _city.Darken(_match);
        PutUpSigns();
        _body.ScrollVertical = 0;   // how many match is at the top
    }

    // From a flat that the view has moved in to, back to the whole building first.
    void Leave()
    {
        if (!Visible) return;
        if (!_city.CloseUp) { Left?.Invoke(); return; }
        if (_crowd != null) { PickNobody(); return; }
        ChooseNobody();
    }

    internal void Close()
    {
        Hide();
        Clear();
    }

    void Clear()
    {
        PutUpNews("");
        foreach (var n in _signs.Concat<Node>(_floors).Concat(new[] { "%Tiles", "%Rows", "%Links" }.SelectMany(l => GetNode(l).GetChildren()))) { n.GetParent().RemoveChild(n); n.QueueFree(); }
        _signs.Clear();
        _floors.Clear();
        _rows.Clear();
        GetNode<Button>("%Back").Text = "Back to the city";
        (_residents, _story, _drawn) = ([], null, false);
        _properties.SetColumnTitle(1, Value);
        ClearCrowd();
        _properties.Hide();
        GetNode<Control>("%LinksTitle").Hide();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!IsVisibleInTree() || !e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Leave();
    }

    // Each sign in the middle of its spot. Signs that would touch move apart, up and down.
    void PutUpSigns()
    {
        if (_city.Furnished) GetNode<Button>("%Back").Text = _city.CloseUp ? "Back to the building" : "Back to the city";
        _pins.Clear();
        _lines.QueueRedraw();
        if (_signs.Count == 0 || !_city.Furnished) return;
        const float gap = 6;
        var places = new List<Rect2>();
        var up = new List<Control>();
        for (var n = 0; n < _floors.Count; n++)
        {
            var sign = _floors[n];
            (sign.Visible, sign.Modulate) = (_city.Openness > 0 && !_city.CloseUp, new Color(1, 1, 1, _city.Openness));
            if (!sign.Visible) continue;
            var size = sign.GetThemeFont("font").GetStringSize(sign.Text, HorizontalAlignment.Left, -1, 13) + new Vector2(12, 10);
            places.Add(new Rect2(_city.FloorOf(n) - size / 2, size));
            up.Add(sign);
        }
        for (var n = 0; n < _signs.Count; n++)
        {
            var sign = _signs[n];
            var spot = _crowd != null ? _city.Spot(_spots[n].X, _spots[n].Y, _spots[n].Z) : _city.SignOf(n);
            var seen = _crowd != null ? new Rect2(Vector2.Zero, _city.Size).HasPoint(spot) : _city.SignIsUp(n) && _match?[n] != false;
            (sign.Visible, sign.Modulate) = (_city.Openness > 0 && seen, new Color(1, 1, 1, _city.Openness));
            if (!sign.Visible) continue;
            up.Add(sign);
            var font = sign.GetThemeFont("font");
            var wide = sign.Text.Split('\n').Max(l => font.GetStringSize(l, HorizontalAlignment.Left, -1, 13).X) + 16;
            var size = new Vector2(Math.Min(wide, Math.Min(_city.SignWidth(n), _city.Size.X - 8)), sign.GetCombinedMinimumSize().Y);
            // Over what it's about in a shop, where a line leads there.
            places.Add(new Rect2(spot - size / 2 - (_crowd != null ? new Vector2(0, size.Y / 2 + 14) : Vector2.Zero), size));
            if (_crowd != null) _pins.Add((sign, spot));
        }
        for (var turn = 0; turn < 40; turn++)
        {
            for (var a = 0; a < places.Count; a++)
                for (var b = 0; b < a; b++)
                {
                    var (upper, lower) = places[a].GetCenter().Y < places[b].GetCenter().Y ? (a, b) : (b, a);
                    if (!places[a].Grow(gap / 2).Intersects(places[b].Grow(gap / 2))) continue;
                    var move = Vector2.Down * ((places[upper].End.Y + gap - places[lower].Position.Y) / 2 + .5f);
                    (places[upper], places[lower]) = (new Rect2(places[upper].Position - move, places[upper].Size), new Rect2(places[lower].Position + move, places[lower].Size));
                }
            for (var n = 0; n < places.Count; n++) places[n] = new Rect2(places[n].Position.Clamp(new Vector2(4, 4), (_city.Size - places[n].Size - new Vector2(4, 4)).Max(new Vector2(4, 4))), places[n].Size);
        }
        for (var n = 0; n < places.Count; n++) (up[n].Position, up[n].Size) = (places[n].Position, places[n].Size);
    }
}
