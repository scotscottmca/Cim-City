// The list of what's wrong with the device (#90), in the place of the list of classes or a building's panel for as long as it's open. It tells what each thing is, and
// what the user could do about it. It has no button that does anything to the device (statement 28).
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Alarms : VBoxContainer
{
    const int Most = 50;   // rows

    internal static readonly Dictionary<Duty, (string name, string colour)> Services = new() { [Duty.Police] = ("Police", "#7db4ff"), [Duty.Hospital] = ("Ambulance", "#ffffff"), [Duty.Fire] = ("Fire", "#ff9d80") };

    readonly List<Control> _rows = [];
    readonly VBoxContainer _all = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    readonly Label _count = Words("", 14), _unseen = Words("", 13, true);
    readonly Button _close = Inside.Edged(new Button { Text = "Close (Esc)", SizeFlagsVertical = SizeFlags.ShrinkCenter });
    Control _under = null!;   // what's there without this

    internal event Action<Trouble>? Chosen;
    internal event Action? Closed;
    internal IReadOnlyList<Control> Rows => _rows;
    internal string Unseen => _unseen.Text;

    public override void _Ready()
    {
        _under = GetNode<Control>("../Under");
        Hide();
        var (top, scroll, rest) = (new HBoxContainer(), new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var title = Inside.Line("Emergencies", 22);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(title);
        top.AddChild(_close);
        _close.Pressed += Leave;
        rest.AddChild(_all);
        rest.AddChild(_unseen);
        scroll.AddChild(rest);
        foreach (var c in new Control[] { top, _count, Words("CIM City only shows these. It never changes anything on this PC.", 13, true), scroll }) AddChild(c);
    }

    // where says which building each has, and whether the patient is in hospital.
    internal void List(IReadOnlyList<Trouble> all, IEnumerable<KeyValuePair<string, string>> unseen, Func<Trouble, (string where, bool there)> where)
    {
        // The focus stays on the same one.
        var had = _rows.FindIndex(r => ButtonOf(r).HasFocus());
        var key = had < 0 ? null : _rows[had].GetMeta("key").AsString();
        foreach (var r in _rows) { _all.RemoveChild(r); r.QueueFree(); }
        _rows.Clear();
        _count.Text = all.Count == 0 ? "Nothing is wrong, as far as this app can see." : all.Count > Most ? $"{all.Count:N0} problems. These are the first {Most}." : all.Count == 1 ? "1 problem" : $"{all.Count} problems";
        foreach (var t in all.Take(Most)) AddRow(t, where(t));
        var not = string.Join("\n", unseen.Select(u => $"{char.ToUpperInvariant(u.Key[0])}{u.Key[1..]}: {u.Value}"));
        _unseen.Text = not == "" ? "" : $"What it couldn't look at, which says nothing about whether it's fine:\n{not}";
        if (had < 0) return;
        if (_rows.Count == 0) _close.GrabFocus();
        else ButtonOf(_rows.Find(r => r.GetMeta("key").AsString() == key) ?? _rows[Math.Min(had, _rows.Count - 1)]).GrabFocus();
    }

    void AddRow(Trouble t, (string where, bool there) at)
    {
        var (row, lines) = (new PanelContainer(), new VBoxContainer());
        row.AddThemeStyleboxOverride("panel", Inside.Box("#191919", 8));
        row.SetMeta("key", t.Key.ToString());
        lines.AddThemeConstantOverride("separation", 2);
        var kind = Words($"{Services[t.Duty].name}: {t.Title}", 13);
        kind.AddThemeColorOverride("font_color", new Color(Services[t.Duty].colour));
        lines.AddChild(kind);
        lines.AddChild(Words(t.Who, 15));
        lines.AddChild(Words($"{t.Says} {(t.Past ? "At" : "Seen since")} {When(t.Since)}.", 13));
        lines.AddChild(Words($"What you can do: {t.Try}", 13, true));
        lines.AddChild(Words(at.where, 13, true));
        var go = Inside.Edged(new Button { Name = "Go", Text = "Go there", TooltipText = "Move the map to its building", Disabled = !at.there, SizeFlagsHorizontal = SizeFlags.ShrinkEnd });
        go.AddThemeFontSizeOverride("font_size", 13);
        go.Pressed += () => Chosen?.Invoke(t);
        lines.AddChild(go);
        row.AddChild(lines);
        _all.AddChild(row);
        _rows.Add(row);
    }

    static string When(DateTime utc) => utc.ToLocalTime() is var at && at.Date == DateTime.Today ? $"{at:t}" : $"{at:g}";

    internal static Button ButtonOf(Control row) => (Button)row.FindChild("Go", true, false);

    static Label Words(string text, int size, bool quiet = false)
    {
        var line = Inside.Line(text, size, quiet);
        (line.AutowrapMode, line.TextOverrunBehavior) = (TextServer.AutowrapMode.WordSmart, TextServer.OverrunBehavior.NoTrimming);
        return line;
    }

    internal void Open()
    {
        _under.Hide();
        Show();
        (_rows.Count > 0 && !ButtonOf(_rows[0]).Disabled ? ButtonOf(_rows[0]) : _close).GrabFocus();
    }

    // Somewhere else the same place is used for something else now.
    internal void Close()
    {
        if (!Visible) return;
        Hide();
        _under.Show();
    }

    void Leave() { Close(); Closed?.Invoke(); }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!Visible || !e.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Leave();
    }
}
