// Another city in the same view (#91): everything of the one before goes, and the camera, the light and the models that were read stay.
using System.Collections.Generic;
using Godot;

public partial class CityView
{
    readonly List<Node> _ground = [];   // what stands for as long as the city does: the grass and the roads
    string _computer = "";

    internal Stood Stood => new(new Dictionary<Building, int>(_sizes), new Dictionary<Building, Mark>(_marks), _computer);

    internal void Clear()
    {
        if (Indoors) Settle();
        Leave(null);
        foreach (var block in _blocks.Values) foreach (var n in block.Standing) Remove(n);
        foreach (var n in _ground) Remove(n);
        foreach (var layer in _layers) foreach (var n in layer.GetChildren()) Remove(n);   // what moves, in 2D
        foreach (var n in _port.GetChildren()) if (n is MultiMeshInstance3D) Remove(n);     // and in 3D
        _ground.Clear();
        _blocks.Clear();
        _plots.Clear();
        _sizes.Clear();
        _marks.Clear();
        _changed.Clear();
        _closed.Clear();
        _movers.Clear();
        _sprites.Clear();
        (_shown, _beat, _since, _held, _pressed, Moving, Pieces) = (false, 0, 0, null, null, 0, 0);
        (Landmark, Label.Visible, Texture) = (null, false, null);

        // At once, and not when .NET gets round to it: a city has thousands of these.
        static void Remove(Node n)
        {
            if (!IsInstanceValid(n) || n.IsQueuedForDeletion()) return;
            using var many = n is MultiMeshInstance3D a ? a.Multimesh : (n as MultiMeshInstance2D)?.Multimesh;
            n.QueueFree();
        }
    }
}
