using Godot;

public partial class Bomb : Node
{
    public override void _ExitTree() => System.Environment.FailFast("planned crash at exit");
}
