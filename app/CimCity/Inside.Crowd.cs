// The panel beside a shop or the warehouse (#85). There are too many instances for a row each, so the rows are groups of them. The user chooses what
// they're shelved by, asks a question with filters, and picks a group or one product. Everything stays where it is: what isn't asked for goes dark.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Inside
{
    internal const int Most = 10;                    // rows
    const int Signed = 6, Looks = 5, Listed = 5000;  // groups with a sign, boxes on the floor with one, and instances in the list

    readonly List<Condition> _asked = [];
    readonly List<(float X, float Y, float Z)> _spots = [];   // what each sign is about
    readonly List<(Control Sign, Vector2 At)> _pins = [];
    readonly Control _lines = new() { MouseFilter = MouseFilterEnum.Ignore };
    Crowd? _crowd;
    Crowd? _asks;     // the one that answers questions: the same in a shop, and in a house or a block of flats it only does that
    Shop? _shop;      // or null where none is drawn
    string? _by;
    bool[]? _match;   // or null without a question
    List<Group> _groups = [], _ranked = [];
    IReadOnlyList<int> _picked = [];
    string _name = "";
    int? _one;
    float? _wide;   // of what a row says at its end, so that the bars line up
    Tree _several = null!;
    OptionButton _shelved = null!, _property = null!, _test = null!;
    LineEdit _value = null!;
    Label _wrong = null!;
    Button _only = null!, _see = null!;

    internal Crowd? Crowd => _crowd;
    internal IReadOnlyList<int> Picked => _picked;

    void SetUpCrowd()
    {
        (_shelved, _property, _test) = (GetNode<OptionButton>("%By"), GetNode<OptionButton>("%Property"), GetNode<OptionButton>("%Test"));
        (_value, _wrong, _only, _see, _several) = (GetNode<LineEdit>("%Value"), GetNode<Label>("%Wrong"), GetNode<Button>("%ShowOnly"), GetNode<Button>("%See"), GetNode<Tree>("%Several"));
        foreach (var l in new[] { "%RowsTitle", "%More" }) GetNode<Label>(l).Modulate = Quiet;
        foreach (var word in Condition.Words) _test.AddItem(word);
        foreach (var b in new[] { _only, _see, GetNode<Button>("%Add") }) Edged(b);
        _shelved.ItemSelected += n => Shelve(_shelved.GetItemText((int)n));
        _only.Pressed += () => { var filter = GetNode<Control>("%Filter"); filter.Visible = !filter.Visible; if (filter.Visible) _value.GrabFocus(); };
        GetNode<Button>("%Add").Pressed += Add;
        _value.TextSubmitted += _ => Add();
        _see.Pressed += See;
        _several.CreateItem();   // the root row, which is hidden
        _several.SetColumnExpandRatio(0, 3);
        _several.ItemSelected += () => { if (_several.GetSelected() is { } row) PickOne(row.GetMetadata(0).AsInt32()); };
        _city.AddChild(_lines);
        _lines.SetAnchorsPreset(LayoutPreset.FullRect);
        _lines.Draw += () =>
        {
            foreach (var (sign, at) in _pins)
            {
                if (!IsInstanceValid(sign) || !sign.Visible) continue;
                var r = sign.GetRect();
                var from = new Vector2(Math.Clamp(at.X, r.Position.X + 6, r.End.X - 6), at.Y > r.GetCenter().Y ? r.End.Y : r.Position.Y);
                if (r.HasPoint(at)) continue;
                _lines.DrawLine(from, at, new Color("#191919e6"), 2, true);
                _lines.DrawCircle(at, 3, new Color("#191919"));
            }
        };
    }

    // shop is what's drawn, or null where nothing is.
    internal void Furnish(Crowd crowd, Shop? shop)
    {
        (_crowd, _shop, _by, _residents) = (crowd, shop, crowd.By, crowd.Residents);
        var about = GetNode<Label>("%About");
        (about.Text, about.Visible) = (crowd.About, crowd.About != "");
        foreach (var way in crowd.Ways) _shelved.AddItem(way);
        if (_by != null) _shelved.Select(crowd.Ways.ToList().IndexOf(_by));
        _shelved.Disabled = crowd.Ways.Count == 0;
        LetAsk(crowd, _by);
        Say("");
        Tell();
        if (_rows.Count > 0) _rows[0].GrabFocus();
    }

    // The filters, with this property chosen first. Only a shop has shelves to choose.
    void LetAsk(Crowd asks, string? first)
    {
        _asks = asks;
        foreach (var p in asks.Properties) _property.AddItem(p);
        if (first != null) _property.Select(asks.Properties.ToList().IndexOf(first));
        foreach (var n in new Control[] { GetNode<Control>("%ByTitle"), _shelved }) n.Visible = _crowd != null;
        GetNode<Control>("%Ask").Show();
    }

    // What the user asked, to ask it again once the class has been read again: the filters, and what the shelves are sorted by.
    internal (IReadOnlyList<Condition> Asked, string? By) Question => ([.. _asked], _by);
    internal void AskAgain((IReadOnlyList<Condition> Asked, string? By) question)
    {
        if (_asks == null) return;
        _asked.AddRange(question.Asked);
        if (_crowd != null && question.By is { } by && by != _by && _crowd.Ways.ToList().IndexOf(by) is var n and >= 0) { _shelved.Select(n); Shelve(by); }
        else if (_asked.Count > 0) AnswerAll();
    }

    // Other shelves for everything.
    void Shelve(string way)
    {
        if (_crowd == null || way == _by) return;
        _by = way;
        if (_shop != null) _city.Restock(_shop = new Shop(_city.Home, _crowd, way));
        Tell();
    }

    void Add()
    {
        if (_asks == null || _property.Selected < 0) return;
        var c = new Condition(_property.GetItemText(_property.Selected), (Test)_test.Selected, _value.Text.Trim());
        _wrong.Text = Crowd.Wrong(c) ?? "";
        _wrong.Visible = _wrong.Text != "";
        if (_wrong.Visible || _asked.Contains(c)) return;
        _asked.Add(c);
        _value.Clear();
        AnswerAll();
    }

    void AnswerAll() { if (_crowd != null) Tell(); else Answer(); }

    // A filter each, which takes itself away.
    void PutUpChips()
    {
        foreach (var n in GetNode("%Chips").GetChildren()) { GetNode("%Chips").RemoveChild(n); n.QueueFree(); }
        _only.Text = _asked.Count switch { 0 => "everything", 1 => "1 filter", var n => $"{n} filters" };
        foreach (var c in _asked)
        {
            var chip = Edged(new Button { Text = c.Text + "  ×", TooltipText = "Take this filter away" });
            chip.AddThemeFontSizeOverride("font_size", 13);
            chip.Pressed += () => { _asked.Remove(c); AnswerAll(); };
            GetNode("%Chips").AddChild(chip);
        }
    }

    // The tiles, the rows and the signs, for what's asked. Nothing is picked any more.
    void Tell()
    {
        var crowd = _crowd!;
        _match = _asked.Count == 0 ? null : crowd.Matching(_asked);
        _groups = [.. crowd.Groups(_by, _match)];
        _ranked = [.. _groups.OrderByDescending(g => g.Weight)];
        var found = _groups.Sum(g => g.Members.Count);

        foreach (var list in new[] { "%Tiles", "%Rows" }) foreach (var n in GetNode(list).GetChildren()) { GetNode(list).RemoveChild(n); n.QueueFree(); }
        _rows.Clear();
        PutDownTiles(_match == null ? crowd.Tiles(_by) : [($"{found:N0}", "match"), ($"{crowd.Residents.Count:N0}", "instances"), ($"{Share(found, crowd.Residents.Count)}%", _shop?.IsWarehouse == true ? "of the warehouse" : "of the shop")]);
        var key = GetNode<Label>("%Key");
        key.Visible = _shop != null;
        if (_shop != null) key.Text = "In the building: " + (_match == null ? crowd.Key(_shop) : "what matches keeps its colour, and everything else goes dark. Nothing moves.");
        PutUpChips();

        var title = GetNode<Label>("%RowsTitle");
        (title.Text, title.Visible) = (_match == null ? crowd.RowsTitle(_by) : found == 0 ? "Nothing matches" : $"What matches, by {_by}", _by != null || found == 0);
        var font = GetThemeFont("font", "Label");
        _wide = _ranked.Take(Most).Select(g => font.GetStringSize(crowd.InRow(g), HorizontalAlignment.Left, -1, 14).X + 2).DefaultIfEmpty(0).Max();
        var top = _ranked.Count == 0 ? 1 : Math.Max(1, _ranked[0].Weight);
        foreach (var g in _ranked.Take(Most)) AddRow(new Told(g.Name, crowd.InRow(g), Share: (double)(g.Weight / top), Sign: crowd.Says(g)), true, null, () => PickGroup(g));
        var (more, rest) = (GetNode<Label>("%More"), _ranked.Skip(Most).ToList());
        more.Visible = rest.Count > 0;
        if (rest.Count > 0) more.Text = $"{rest.Count:N0} more, {crowd.Says(new Group("", [.. rest.SelectMany(g => g.Members)], rest.Sum(g => g.Weight)))} together";
        PickNobody();
    }

    static int Share(int some, int all) => some == 0 ? 0 : Math.Max(1, (int)(some * 100L / all));

    // ---------- what's picked ----------

    void PickNobody()
    {
        (_picked, _name, _one) = ([], "", null);
        _properties.Hide();
        _several.Hide();
        if (_city.CloseUp) _city.MoveTo((double[]?)null);
        Mark();
    }

    void PickGroup(Group g) => PickSome(g.Members, g.Name);

    void PickSome(IReadOnlyList<int> who, string name)
    {
        (_picked, _name, _one) = (who, name, null);
        _properties.Hide();
        _several.Hide();
        if (_shop is { IsBig: true }) _city.MoveTo(_shop.Around(who));
        Mark();
    }

    // In a big building the first click is on a group, and only from close by on one product.
    void PickGood(int n)
    {
        if (_shop == null || n >= _shop.Goods.Count) return;
        var good = _shop.Goods[n];
        if (_match != null && !good.Who.Any(i => _match[i])) return;   // it's dark
        if (_shop.IsBig && !_city.CloseUp && good.Group >= 0 && _groups.FirstOrDefault(g => g.Name == _shop.Groups[good.Group].Name) is { } group) { PickGroup(group); return; }
        if (good.Who.Count > 1) { PickSome(good.Who, "in this box"); See(); return; }
        PickOne(good.Who[0]);
    }

    void PickOne(int who)
    {
        _one = who;
        Mark();
        ShowAll(who);
    }

    // Everyone who's picked, or who matches, in a list.
    async void See()
    {
        if (_crowd == null) return;
        if (_several.Visible) { _several.Hide(); return; }
        _properties.Hide();
        foreach (var row in _several.GetRoot().GetChildren()) row.Free();
        foreach (var i in Seen().Take(Listed))
        {
            var row = _several.CreateItem();
            row.SetText(0, _crowd.Title(i));
            row.SetText(1, _crowd.Beside(i, _by));
            row.SetTooltipText(0, row.GetText(0));
            row.SetMetadata(0, i);
        }
        _several.Show();
        for (var n = 0; n < 2; n++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);   // until then it has no place
        if (IsInsideTree() && _several.IsVisibleInTree()) _body.EnsureControlVisible(_several);
    }

    IEnumerable<int> Seen() => _picked.Count > 0 ? _picked : _ranked.SelectMany(g => g.Members);

    // Blue is what's picked, in the rows, on the signs and on the shelves.
    void Mark()
    {
        var crowd = _crowd!;
        for (var n = 0; n < _rows.Count; n++) _rows[n].SetPressedNoSignal(_picked.Count > 0 && ReferenceEquals(_ranked[n].Members, _picked));
        var count = Seen().Count();
        _see.Visible = count > 0;
        _see.Text = _picked.Count > 0 ? $"See the {count:N0} {_name}" : _match != null ? $"See these {count:N0}" : $"See all {count:N0}";
        if (count > Listed) _see.Text += $" (the first {Listed:N0})";

        foreach (var s in _signs) { _city.RemoveChild(s); s.QueueFree(); }
        _signs.Clear();
        _spots.Clear();
        if (_shop is not { } shop) return;
        var near = shop.IsBig && _picked.Count > 0 ? _picked.ToHashSet() : null;
        _city.Light(_match == null && near == null ? null : g => g.Who.Any(i => (_match == null || _match[i]) && (near == null || near.Contains(i))), _one is { } one ? shop.GoodOf(one) : null);

        void Sign(string text, IReadOnlyList<int> who, Action chosen, bool on)
        {
            AddSign(text, chosen).SetPressedNoSignal(on);
            _spots.Add(shop.SignOf(who));
        }
        // Close to one group, another one's sign could stand before the wrong shelves.
        var signed = near != null ? [] : _groups.Where(g => g.Members.Count > 1).Take(Signed).ToList();
        if (_groups.FirstOrDefault(g => ReferenceEquals(g.Members, _picked)) is { } picked && !signed.Contains(picked)) signed.Add(picked);
        foreach (var g in signed) Sign($"{g.Name}\n{crowd.Says(g)}", g.Members, () => PickGroup(g), ReferenceEquals(g.Members, _picked) && _one == null);
        foreach (var good in shop.Goods.Take(Math.Min(shop.OnTheFloor, Looks)))
            if (good.Who[0] is var i && i != _one && (_match == null || _match[i]) && near == null) Sign($"{crowd.Title(i)}\n{crowd.Problem(i)}", good.Who, () => PickOne(i), false);
        if (_one is { } who) Sign($"{crowd.Title(who)}\n{crowd.Beside(who, _by)}".Trim(), [who], () => PickOne(who), true);
        PutUpSigns();
    }

    void ClearCrowd()
    {
        (_crowd, _asks, _shop, _by, _match, _picked, _one, _wide) = (null, null, null, null, null, [], null, null);
        _asked.Clear();
        _spots.Clear();
        _pins.Clear();
        _shelved.Clear();
        _property.Clear();
        _value.Clear();
        _test.Select(0);
        foreach (var n in GetNode("%Chips").GetChildren()) { GetNode("%Chips").RemoveChild(n); n.QueueFree(); }
        foreach (var n in new[] { "%Ask", "%Filter", "%Wrong", "%RowsTitle", "%More", "%See", "%Several" }) GetNode<Control>(n).Hide();
        _only.ButtonPressed = false;
        GetNode<Control>("%Key").Show();
        _lines.QueueRedraw();
    }
}
