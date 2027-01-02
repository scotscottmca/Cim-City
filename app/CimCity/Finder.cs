// What a search finds (#86), in the place of the list or the panel for as long as there's something in the search box. Every result
// has both ways there on it (statement 30).
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Finder : VBoxContainer
{
    internal const int Page = 50;   // results at a time: some classes are in every namespace

    readonly List<Control> _rows = [];
    LineEdit _box = null!;
    Label _found = null!;
    Button _more = null!;
    Control _under = null!;   // what's there without a search
    Search? _search;
    IReadOnlyList<Found> _all = [];

    internal event Action<Building, Travel>? Chosen;
    internal event Action? Asked;              // something else was typed
    internal IReadOnlyList<Control> Rows => _rows;

    public override void _Ready()
    {
        (_box, _found, _more, _under) = (GetNode<LineEdit>("%Search"), GetNode<Label>("%Found"), GetNode<Button>("%MoreFound"), GetNode<Control>("%Under"));
        _box.TextChanged += Look;
        _box.TextSubmitted += _ => { if (_all.Count > 0) Chosen?.Invoke(_all[0].Building, Main.Settings.Travel); };
        _box.GuiInput += Keys;
        Inside.Edged(_more).Pressed += () =>
        {
            var first = _rows.Count;
            ShowMore();
            UsualOf(_rows[first]).GrabFocus();
        };
    }

    // The city is there, so its classes can be found. Null when there's none any more.
    internal void Open(Search? search)
    {
        _search = search;
        _box.Editable = search != null;
    }
    internal Search? Search => _search;

    internal void Add(Building b, Settlement place, District district) => _search?.Add(b, place, district);

    internal void Ask()
    {
        if (!_box.Editable) return;
        _box.Edit();
        _box.SelectAll();
    }

    void Look(string text)
    {
        Asked?.Invoke();
        foreach (var r in _rows) { r.GetParent().RemoveChild(r); r.QueueFree(); }
        _rows.Clear();
        _all = _search?.For(text) ?? [];
        Visible = text.Trim() != "";
        _under.Visible = !Visible;
        if (!Visible) return;
        GetNode<ScrollContainer>("%FoundScroll").ScrollVertical = 0;
        ShowMore();
    }

    // Its class was deleted while it was among the results.
    internal void Forget(Building b)
    {
        var n = _all.ToList().FindIndex(f => f.Building == b);
        if (n < 0) return;
        _all = [.. _all.Where(f => f.Building != b)];
        if (n < _rows.Count) { _rows[n].GetParent().RemoveChild(_rows[n]); _rows[n].QueueFree(); _rows.RemoveAt(n); }
        Say();
    }

    void Say()
    {
        _found.Text = _all.Count switch { 0 => "No class has that in its name", 1 => "1 class", var n => $"{n:N0} classes" };
        _more.Visible = _rows.Count < _all.Count;
    }

    void ShowMore()
    {
        foreach (var f in _all.Skip(_rows.Count).Take(Page).ToList()) AddRow(f);
        Say();
    }

    void AddRow(Found f)
    {
        var (row, both, names, ways) = (new PanelContainer(), new HBoxContainer(), new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }, new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter });
        row.AddThemeStyleboxOverride("panel", Inside.Box("#191919", 8));
        row.TooltipText = $"{f.Friendly}\n{f.Building.Class}\n{f.Place.Town.Path}, {f.District.Name}";
        both.AddThemeConstantOverride("separation", 8);
        names.AddThemeConstantOverride("separation", 0);
        ways.AddThemeConstantOverride("separation", 4);
        names.AddChild(Inside.Line(f.Friendly, 15));
        names.AddChild(Inside.Line(f.Building.Class, 13, true));
        names.AddChild(Inside.Line($"{f.Place.Town.Path}, {f.District.Name}", 13, true));
        var direct = Way("Direct", "Go direct", "Be there at once");
        direct.Pressed += () => Chosen?.Invoke(f.Building, Travel.Direct);
        var tour = Way("Tour", "Take the tour", "Go there in a taxi, by way of root, its namespace and its district");
        tour.Pressed += () => Chosen?.Invoke(f.Building, Travel.Tour);
        (Main.Settings.Travel == Travel.Tour ? tour : direct).AddThemeStyleboxOverride("normal", Inside.Box("#1b64be", 7));   // what Enter does
        ways.AddChild(direct);
        ways.AddChild(tour);
        both.AddChild(names);
        both.AddChild(ways);
        row.AddChild(both);
        GetNode("%Results").AddChild(row);
        if (_rows.Count == 0) direct.FocusNeighborTop = _box.GetPath();
        _rows.Add(row);
    }

    static Button Way(string name, string text, string more)
    {
        var way = Inside.Edged(new Button { Name = name, Text = text, TooltipText = more });
        way.AddThemeFontSizeOverride("font_size", 13);
        return way;
    }

    // The way there that the user chose last, or the tour the first time (statement 31).
    static Button UsualOf(Control row) => (Button)row.FindChild(Main.Settings.Travel.ToString(), true, false);

    // In the box, down goes to the first result.
    void Keys(InputEvent e)
    {
        if (e.IsActionPressed("ui_cancel") && Visible) Leave();
        else if (e.IsActionPressed("ui_down") && _rows.Count > 0) UsualOf(_rows[0]).GrabFocus();
        else return;
        _box.AcceptEvent();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!Visible || !e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Leave();
    }

    // Nothing was chosen: back to what was there before.
    void Leave()
    {
        Close();
        var (list, back) = (GetNode<Control>("%Region"), GetNode<Control>("%Back"));
        (list.IsVisibleInTree() ? list : back).GrabFocus();
    }

    internal void Close()
    {
        _box.Text = "";
        Look("");
        _box.Unedit();
    }
}
