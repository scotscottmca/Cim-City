// Another city in the same view (#91): everything of the one before goes, and the camera, the light and the models that were read stay.
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    readonly List<Node> _ground = [];   // what stands for as long as the city does: the grass and the roads
    string _computer = "";

    internal Stood Stood
    {
        get
        {
            var there = _blocks.Values.SelectMany(b => b.Buildings).ToHashSet();
            return new(new Dictionary<Building, int>(_sizes), new Dictionary<Building, Mark>(_marks), _computer)
                { Boarded = new HashSet<Building>(_boarded), Bare = _plots.Values.Where(b => !there.Contains(b)).ToHashSet(), Laid = [.. _laid], Day = _dayGoal > 0, Water = _level };
        }
    }

    // The light over a city that has just come: it doesn't get dark while the user looks, it is dark.
    internal void Begin(bool day, Sky sky)
    {
        _day = _dayGoal = day ? 1 : 0;
        _sky = _skyGoal = _skyFrom = (int)sky;
        if (Built) Relight();
    }

    internal void Clear()
    {
        if (Indoors) Settle();
        Leave(null);
        foreach (var n in new Node?[] { Sprites, _under, _below, _night }) Remove(n);   // what moves, in 2D, and the underground
        foreach (var block in _blocks.Values) foreach (var n in block.Standing) Remove(n);
        foreach (var n in _ground.Concat(_lamps)) Remove(n);
        foreach (var layer in _layers) foreach (var n in layer.GetChildren()) Remove(n);   // the rails and the water
        foreach (var n in _port.GetChildren()) if (n is MultiMeshInstance3D) Remove(n);     // and in 3D, with what moves
        foreach (var l in _names.Concat(_boards)) l.Visible = false;
        _ground.Clear();
        _blocks.Clear();
        _plots.Clear();
        _sizes.Clear();
        _marks.Clear();
        _boarded.Clear();
        _changed.Clear();
        _closed.Clear();
        _movers.Clear();
        _sprites.Clear();
        _placed.Clear();
        _lamps.Clear();
        _stations.Clear();
        _laid.Clear();
        (Sprites, _dimmed, _signals, _under, _below, _night, _tubes, _knots) = (null, null, null, null, null, null, null, null);
        (_deep, _wide, _tower, _level, _stale) = (null, null, null, null, false);
        (_shining, _put, _lights, _colours, _sites, _shownLines) = ([], [], [], [], [], []);
        (_shown, _beat, _since, _held, _pressed, Moving, Riding, Pieces) = (false, 0, 0, null, null, 0, 0, 0);
        (Landmark, Label.Visible, Texture, Underground, Chosen, Pointer) = (null, false, null, false, null, null);

        // At once, and not when .NET gets round to it: a city has thousands of these.
        static void Remove(Node? n)
        {
            if (n == null || !IsInstanceValid(n) || n.IsQueuedForDeletion()) return;
            foreach (var inside in n.GetChildren()) Remove(inside);
            using var many = n is MultiMeshInstance3D a ? a.Multimesh : (n as MultiMeshInstance2D)?.Multimesh;
            n.QueueFree();
        }
    }
}
