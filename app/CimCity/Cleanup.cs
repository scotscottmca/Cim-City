// Godot hands its own code the address of a C# object without holding the object still. When .NET frees such an object on its own thread while a
// collection moves it, the app crashes (godotengine/godot#123707). Godot's thread makes nearly all of them, so it waits while .NET cleans up.
using System;
using System.Runtime;
using System.Threading.Tasks;
using Godot;

static class Cleanup
{
    const int Frame = 100, End = 2000;   // ms, at most: cleaning up after WMI can take as long as WMI does
    const long Spare = 64 << 20;         // bytes that closing the app may still use without a collection

    static int _seen;
    static Task _wait = Task.CompletedTask;

    internal static void Start(SceneTree tree)
    {
        tree.ProcessFrame -= Look;   // the tests open the app many times
        tree.ProcessFrame += Look;
        tree.Root.TreeExiting -= Close;
        tree.Root.TreeExiting += Close;   // after everything in it has left
    }

    // In every frame: waits if there was a collection since the last one.
    internal static void Look()
    {
        if (GC.CollectionCount(0) == _seen || !_wait.IsCompleted) return;
        _seen = GC.CollectionCount(0);
        Wait(Frame);
    }

    // The app closes: one last collection, and then no more while Godot takes itself apart.
    internal static void Close()
    {
        try { GC.TryStartNoGCRegion(Spare); }
        catch (InvalidOperationException) { }   // it's already so
        _wait.Wait(End);
        Wait(End);
    }

    static void Wait(int ms) => (_wait = Task.Run(GC.WaitForPendingFinalizers)).Wait(ms);
}
