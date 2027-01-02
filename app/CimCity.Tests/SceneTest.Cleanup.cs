// That the app really does what CleanupTest.cs tests.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using GdUnit4;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    static int _cleaned, _cleanedLate;
    class Litter { ~Litter() { Thread.Sleep(40); Interlocked.Increment(ref _cleaned); } }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Drop() => _ = new Litter();

    // In every frame after a collection, the cleanup is over before anything else is done. The first frame here comes within those 40 ms.
    [TestCase]
    public async Task TheWindowWaitsForTheCleanupAfterACollection()
    {
        Main.Reader = Fake;
        await Open();
        var tree = _runner!.Scene().GetTree();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        (_cleaned, _cleanedLate) = (0, 0);
        for (var n = 0; n < 5; n++)
        {
            await _runner.AwaitMillis(50);
            var before = _cleaned;
            Drop();
            GC.Collect();
            await tree.ToSignal(tree, Godot.SceneTree.SignalName.ProcessFrame);
            if (_cleaned == before) _cleanedLate++;
        }
        AssertThat(_cleanedLate).IsEqual(0);
    }
}
