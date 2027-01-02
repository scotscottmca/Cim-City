// What keeps Godot's own bug from crashing the app when .NET cleans up. No Godot here.
using System;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Threading;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class CleanupTest
{
    static int _gone;
    class Slow(int ms) { ~Slow() { Thread.Sleep(ms); Interlocked.Increment(ref _gone); } }

    // In a method of its own, or the last one made would still be held by this one.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Litter(int ms) { _gone = 0; for (var n = 0; n < 3; n++) _ = new Slow(ms); }

    [BeforeTest]
    public void StartTidy() { GC.Collect(); GC.WaitForPendingFinalizers(); Cleanup.Look(); }

    [TestCase]
    public void AfterACollectionItWaitsForTheCleanup()
    {
        Litter(15);
        GC.Collect();
        Cleanup.Look();
        AssertThat(_gone).IsEqual(3);
    }

    [TestCase]
    public void WithoutACollectionItDoesNotWait()
    {
        var time = Stopwatch.StartNew();
        for (var n = 0; n < 1000; n++) Cleanup.Look();
        AssertThat(time.ElapsedMilliseconds).IsLess(50L);
    }

    // Cleaning up after WMI can take as long as WMI does, and the window mustn't stand still for it.
    [TestCase]
    public void ASlowCleanupDoesNotHoldTheWindow()
    {
        Litter(400);
        GC.Collect();
        var time = Stopwatch.StartNew();
        Cleanup.Look();
        Cleanup.Look();
        AssertThat(time.ElapsedMilliseconds).IsLess(350L);
        GC.WaitForPendingFinalizers();
        AssertThat(_gone).IsEqual(3);
    }

    [TestCase]
    public void WhenTheAppClosesAllIsCleanedUpAndNothingIsCollectedAnyMore()
    {
        Litter(15);
        Cleanup.Close();
        try
        {
            var before = GC.CollectionCount(0);
            AssertThat(_gone).IsEqual(3);
            for (var n = 0; n < 4000; n++) _ = new byte[10_000];   // 40 MB, which would take several
            AssertThat(GC.CollectionCount(0)).IsEqual(before);
            Cleanup.Close();   // a second time does no harm
        }
        finally { if (GCSettings.LatencyMode == GCLatencyMode.NoGCRegion) GC.EndNoGCRegion(); }
    }
}
