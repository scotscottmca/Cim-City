// The dialog with the saved cities (#91): save this one, open or delete another, and go back to the live one. Main does the work.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Cities : AcceptDialog
{
    readonly List<Control> _rows = [];
    LineEdit _name = null!;
    Button _save = null!, _live = null!;
    Label _says = null!;
    string _folder = "", _device = "";
    int _lists;
    bool _busy, _canSave;

    internal event Action<string>? Saving;    // under this name
    internal event Action<string>? Opening;   // this file
    internal event Action? GoingLive;
    internal IReadOnlyList<Control> Rows => _rows;
    internal string Says => _says.Text;

    // Such as "2 January 2027, 15:30", on this device's own clock.
    internal static string At(DateTimeOffset when) => when.ToLocalTime().ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture);

    public override void _Ready()
    {
        (_name, _save, _says) = (GetNode<LineEdit>("%Name"), GetNode<Button>("%Save"), GetNode<Label>("%Says"));
        _name.MaxLength = Saved.LongestName;
        _name.TextSubmitted += _ => Save();
        Inside.Edged(_save).Pressed += Save;
        _live = Inside.Edged(AddButton("Back to the live city"));
        _live.Name = "Live";
        _live.Pressed += () => GoingLive?.Invoke();
        VisibilityChanged += () => { if (!Visible) Empty(); };
    }

    void Save() { if (!_busy && _canSave) Saving?.Invoke(_name.Text); }

    // saved says whether a saved city is open, and canSave whether there's a live one to save. device is this one's hash, or nothing when it isn't known.
    internal void Ask(string folder, string device, bool saved, bool canSave)
    {
        (_folder, _device, _canSave) = (folder, device, canSave);
        _name.Text = $"{System.Environment.MachineName}, {DateTime.Now.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}";
        GetNode<Control>("%This").Visible = canSave;
        _live.Visible = saved;
        Say("");
        List();
        PopupCentered();
        if (canSave) { _name.GrabFocus(); _name.SelectAll(); } else if (saved) _live.GrabFocus(); else GetOkButton().GrabFocus();
    }

    internal void Say(string text) => (_says.Text, _says.Visible) = (text, text != "");

    // Nothing else can be chosen while a city is being saved or opened.
    internal void Work(string? text)
    {
        _busy = text != null;
        _save.Disabled = _live.Disabled = _busy;
        foreach (var b in _rows.SelectMany(r => r.FindChildren("*", "Button", true, false)).Cast<Button>()) b.Disabled = _busy || b.HasMeta("never");
        if (text != null) Say(text);
    }

    internal async void List()
    {
        var (list, folder) = (++_lists, _folder);
        IReadOnlyList<Saved.Entry> all = [];
        var problem = "";
        try { all = await Task.Run(() => Saved.All(folder)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { problem = $"Couldn't read the folder with the saved cities: {e.Message}"; }
        if (!IsInstanceValid(this) || !IsInsideTree() || list != _lists || !Visible) return;
        Empty();
        foreach (var one in all) AddRow(one);
        var none = GetNode<Label>("%None");
        (none.Text, none.Visible) = (problem != "" ? problem : "No cities saved yet.", all.Count == 0);
    }

    void Empty()
    {
        foreach (var r in _rows) { r.GetParent().RemoveChild(r); r.QueueFree(); }
        _rows.Clear();
    }

    void AddRow(Saved.Entry one)
    {
        var (row, both, names) = (new PanelContainer(), new HBoxContainer(), new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        row.AddThemeStyleboxOverride("panel", Inside.Box("#191919", 8));
        both.AddThemeConstantOverride("separation", 8);
        names.AddThemeConstantOverride("separation", 0);
        var title = one.Head?.Name ?? Path.GetFileName(one.File);
        var about = one.Head is { } h ? $"{At(h.When)}. {h.Classes:N0} {(h.Classes == 1 ? "class" : "classes")}{(_device != "" && h.Device != _device ? ". From another device" : "")}" : one.Problem!;
        names.AddChild(Inside.Line(title, 15));
        names.AddChild(Inside.Line(about, 13, true));
        row.TooltipText = $"{title}\n{about}";
        var (open, delete, really, keep) = (Small("Open", "Open"), Small("Delete", "Delete"), Small("Really", "Delete for good"), Small("Keep", "Keep"));
        if (one.Head == null) { open.Disabled = true; open.SetMeta("never", true); }
        open.Pressed += () => Opening?.Invoke(one.File);
        delete.Pressed += () => Ask(true);
        keep.Pressed += () => Ask(false);
        really.Pressed += () => Delete(one.File, title, row);
        foreach (var c in new Control[] { names, open, delete, really, keep }) both.AddChild(c);
        (really.Visible, keep.Visible) = (false, false);
        row.AddChild(both);
        GetNode("%Cities").AddChild(row);
        _rows.Add(row);

        // It's the user's own file, and there's no way back.
        void Ask(bool asks)
        {
            (open.Visible, delete.Visible, really.Visible, keep.Visible) = (!asks, !asks, asks, asks);
            (asks ? keep : delete).GrabFocus();
        }
    }

    static Button Small(string name, string text)
    {
        var b = Inside.Edged(new Button { Name = name, Text = text, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        b.AddThemeFontSizeOverride("font_size", 13);
        return b;
    }

    void Delete(string file, string title, Control row)
    {
        try { Saved.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say($"Couldn't delete it: {e.Message}"); return; }
        Say($"Deleted: {title}");
        _rows.Remove(row);
        row.GetParent().RemoveChild(row);
        row.QueueFree();
        GetNode<Label>("%None").Visible = _rows.Count == 0;
        (_rows.Count > 0 ? (Button)_rows[0].FindChild("Delete", true, false) : GetOkButton()).GrabFocus();
    }
}
