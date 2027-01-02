// The building sites on the map (#89): a plot is cleared for a class that's new and gets its building, and the sites near the middle of the view have a sign.
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    const int Signs = 3;
    readonly List<Label> _boards = [];
    IReadOnlyList<(Building building, string text)> _sites = [];
    internal IEnumerable<Label> SiteSigns => _boards.Where(l => l.Visible);

    // The park makes way. Until the building stands there, it can be pointed at but isn't drawn.
    internal void Clear(Building b)
    {
        (_plots[b.At], _sizes[b]) = (b, 0);
        var at = BlockAt(b.At.X, b.At.Y);
        foreach (var p in Scenery.Park(b.At)) _blocks[at].Others.Remove(p);
        _changed.Add(at);
    }

    internal void Raise(Building b)
    {
        var at = BlockAt(b.At.X, b.At.Y);
        _blocks[at].Buildings.Add(b);
        _changed.Add(at);
    }

    internal void Show(IReadOnlyList<(Building, string)> sites)
    {
        if (sites.SequenceEqual(_sites)) return;
        _sites = sites;
        PutUpSites();
    }

    // Over the buildings and their cranes. From higher up they'd only be in the way, and so they'd be during a tour.
    void PutUpSites()
    {
        var near = Indoors || _riding || Wide > 40 || _sites.Count == 0 ? [] : _sites.Where(s => new Rect2(Vector2.Zero, Size).HasPoint(Over(s.building)))
            .OrderBy(s => new Vector2(s.building.At.X, s.building.At.Y).DistanceSquaredTo(Middle)).Take(Signs).ToList();
        while (_boards.Count < near.Count)
        {
            var sign = BlueSign();
            var box = (StyleBoxFlat)sign.GetThemeStylebox("normal").Duplicate();
            box.BgColor = new Color("#f2a81d");
            sign.AddThemeStyleboxOverride("normal", box);
            sign.AddThemeColorOverride("font_color", new Color("#1a1a1a"));
            sign.AddThemeFontSizeOverride("font_size", 12);
            AddChild(sign);
            MoveChild(sign, 0);
            _boards.Add(sign);
        }
        for (var n = 0; n < _boards.Count; n++)
        {
            if (!(_boards[n].Visible = n < near.Count)) continue;
            _boards[n].Text = Main.Lines(near[n].text, 40);
            var size = _boards[n].GetCombinedMinimumSize();
            _boards[n].Size = size;
            _boards[n].Position = (Over(near[n].building) - new Vector2(size.X / 2, size.Y + 6)).Clamp(new Vector2(4, 4), (Size - size - new Vector2(4, 4)).Max(new Vector2(4, 4)));
        }
    }

    Vector2 Over(Building b) => _threeD ? On(new(b.At.X, b.At.Y), System.Math.Max(Art.Models[Scenery.House(b, _sizes[b]).Model].Height, Art.Models[Art.Of("crane")].Height)) : On(new Vector2(b.At.X, b.At.Y - .55f));
}
