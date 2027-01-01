// Counting instances, which decides the size of a building (statement 12). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class CensusTest
{
    static Reader Counting(Func<string, string, int, CancellationToken, int?> count) => new((_, _) => [], (_, _) => [], (_, _, _) => { }, count);
    static (string, Building) At(string name, int x) => ("root", new Building(name, new Cell(x, 0), new Cell(x, 1)));

    static async Task<(List<string> asked, Dictionary<string, Tally> tallies)> Run(Func<string, int?> count, (float, float) middle, params (string, Building)[] all)
    {
        var asked = new List<string>();
        var tallies = new Dictionary<string, Tally>();
        var census = new Census(Counting((_, name, _, _) => { lock (asked) asked.Add(name); return count(name); }), all) { Middle = middle };
        await census.Run((b, t) => { lock (tallies) tallies[b.Class] = t; }, CancellationToken.None);
        return (asked, tallies);
    }

    [TestCase]
    public async Task WhatIsInTheMiddleOfTheViewIsCountedFirst()
    {
        var (asked, _) = await Run(_ => 1, (10, 0), At("A", 0), At("B", 9), At("C", 30), At("D", 12));
        AssertThat(string.Join(" ", asked)).IsEqual("B D A C");
    }

    [TestCase]
    public async Task OneThatFailsDoesNotStopTheRest()
    {
        var (_, tallies) = await Run(n => n == "Bad" ? throw new UnauthorizedAccessException("no") : n == "Abstract" ? null : 7, (0, 0), At("Bad", 0), At("Abstract", 1), At("Good", 2));
        AssertThat(tallies["Bad"].Problem?.Mark == Mark.Fence && tallies["Bad"].Count == null).IsTrue();
        AssertThat(tallies["Abstract"] == default).IsTrue();
        AssertThat(tallies["Good"] == new Tally(7, null)).IsTrue();
    }

    // After the first count it keeps counting, so that a building can change while the app is open.
    [TestCase]
    public async Task ItCountsAgainWhatItCouldCount()
    {
        var n = 0;
        var asked = new List<string>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var census = new Census(Counting((_, name, _, _) =>
        {
            lock (asked) asked.Add(name);
            return name switch { "Denied" => throw new UnauthorizedAccessException("no"), "Abstract" => null, "Failed" => throw new InvalidOperationException("no"), "Later" when asked.Count(a => a == "Later") > 1 => throw new InvalidOperationException("no"), _ => Interlocked.Increment(ref n) };
        }), [At("Denied", 0), At("Abstract", 1), At("Failed", 2), At("Later", 4), At("Near", 3), At("Far", 900)]) { Fresh = TimeSpan.FromMilliseconds(50) };
        await census.Run((_, _) => { }, stop.Token);
        AssertThat(asked.Count).IsEqual(6);
        var tallies = new List<(string name, Tally tally)>();
        try
        {
            await census.Again((b, t) => { lock (tallies) { tallies.Add((b.Class, t)); if (tallies.Count(x => x.name == "Far") == 3) stop.Cancel(); } }, stop.Token);
        }
        catch (OperationCanceledException) { }
        var names = tallies.Select(t => t.name).ToList();
        AssertThat(string.Join(" ", names.Distinct().Order())).IsEqual("Far Later Near");   // Windows logs every failed read, so what never could be read isn't tried again
        AssertThat(names.Count(x => x == "Far")).IsEqual(3);
        AssertThat(names.Count(x => x == "Later")).IsGreater(1);   // one that could is, although it failed
        AssertThat(tallies.Where(t => t.name == "Far").Select(t => t.tally.Count!.Value).Distinct().Count()).IsEqual(3);
    }

    // Statement 53: no class more often than once every 2 seconds.
    [TestCase]
    public async Task ItLeavesAClassAloneForAWhile()
    {
        AssertThat(new Census(Counting((_, _, _, _) => 1), []).Fresh.TotalSeconds).IsGreaterEqual(2);
        var asked = 0;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var census = new Census(Counting((_, _, _, _) => Interlocked.Increment(ref asked)), [At("Only", 0)]) { Fresh = TimeSpan.FromMilliseconds(400) };
        await census.Run((_, _) => { }, stop.Token);
        try { await census.Again((_, _) => { }, stop.Token); } catch (OperationCanceledException) { }
        AssertThat(asked).IsBetween(2, 3);
    }

    // The class whose building the user is in goes first, during the first count too. Not more often than statement 53 allows.
    [TestCase]
    public async Task TheClassTheUserIsInIsCountedMoreOften()
    {
        AssertThat(new Census(Counting((_, _, _, _) => 1), []).Often.TotalSeconds).IsGreaterEqual(2);
        var asked = new List<string>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        Census census = null!;
        var (inside, others) = (At("Inside", 0), Enumerable.Range(1, 40).Select(n => At($"Other{n}", n)).ToArray());
        census = new Census(Counting((_, name, _, _) => { lock (asked) asked.Add(name); return 1; }), [inside, .. others]) { Often = TimeSpan.FromMilliseconds(50) };
        await census.Run((b, _) => { if (b.Class == "Inside") census.Watched = b; }, stop.Token);
        var first = asked.Count(a => a == "Inside");
        AssertThat(first).IsGreater(2);
        AssertThat(asked.Count - first).IsEqual(40);
        var none = new Census(Counting((_, name, _, _) => { lock (asked) asked.Add(name); return 1; }), [inside, .. others]) { Often = TimeSpan.Zero };
        asked.Clear();
        await none.Run((_, _) => { }, stop.Token);
        AssertThat(asked.Count).IsEqual(41);   // control: nobody is inside, so each is counted once
    }

    // Its number is needed in full, to see that it has changed. The others are counted only as far as the size of a building needs.
    [TestCase(4826, 4826, false)]
    [TestCase(Art.Most + 9, Art.Most, true)]
    [TestCase(-4826, Art.Top, true)]   // counting that far takes too long
    [TestCase(1999, 1999, false)]
    public async Task TheClassTheUserIsInIsCountedInFull(int has, int says, bool more)
    {
        var tallies = new Dictionary<string, Tally>();
        var (inside, other) = (At("Inside", 0), At("Other", 1));
        var census = new Census(Counting((_, _, most, _) => has < 0 && most > Art.Top ? throw new InvalidOperationException("no") : Math.Min(Math.Abs(has), most)), [inside, other]) { Watched = inside.Item2 };
        await census.Run((b, t) => tallies[b.Class] = t, CancellationToken.None);
        AssertThat($"{tallies["Inside"].Count} {tallies["Inside"].More} {tallies["Inside"].Problem == null}").IsEqual($"{says} {more} True");
        AssertThat(tallies["Other"].Count!.Value).IsEqual(Math.Min(Math.Abs(has), Art.Top));
    }

    // One that failed from the start is tried again while the user is at its building. One that Windows denies isn't: that stays as it is.
    [TestCase("Failed", true)]
    [TestCase("Denied", false)]
    [TestCase("Abstract", false)]
    public async Task OneThatFailedIsTriedAgainWhileTheUserIsThere(string name, bool again)
    {
        var (asked, right) = (0, false);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var there = At(name, 0);
        var census = new Census(Counting((_, _, _, _) =>
        {
            asked++;
            return right ? 3 : name switch { "Failed" => throw new InvalidOperationException("no"), "Denied" => throw new UnauthorizedAccessException("no"), _ => null };
        }), [there]) { Often = TimeSpan.FromMilliseconds(50), Fresh = TimeSpan.FromMilliseconds(50) };
        await census.Run((_, _) => { }, stop.Token);
        (right, census.Watched) = (true, there.Item2);
        Tally last = default;
        try { await census.Again((_, t) => last = t, stop.Token); } catch (OperationCanceledException) { }
        AssertThat(asked > 1).IsEqual(again);
        AssertThat(last.Count == 3).IsEqual(again);
    }

    // Win32_Product makes Windows Installer check, and perhaps repair, every program. The others are slow or huge.
    [TestCase("Win32_Product", true)]
    [TestCase("win32_product", true)]
    [TestCase("CIM_DataFile", true)]
    [TestCase("Win32_NTLogEvent", true)]
    [TestCase("Win32_PerfRawData_PerfOS_Memory", true)]
    [TestCase("Win32_ProductCheck", false)]
    [TestCase("Win32_Process", false)]
    public async Task SomeClassesAreNeverRead(string name, bool never)
    {
        var (asked, tallies) = await Run(_ => 1, (0, 0), At(name, 0));
        AssertThat(asked.Count).IsEqual(never ? 0 : 1);
        AssertThat(tallies[name].Count == null).IsEqual(never);
    }

    // Statement 51: reading WMI takes 2% of the processor on average. A read's time, busy or not, is at most that share.
    [TestCase(4)]
    [TestCase(16)]
    public void ItRestsLongEnough(int processors)
    {
        var took = TimeSpan.FromMilliseconds(100);
        AssertThat(took / (took + Census.Rest(took, processors)) / processors).IsLessEqual(.0201);
        AssertThat(Census.Rest(TimeSpan.Zero, processors).TotalMilliseconds).IsGreaterEqual(5);
        AssertThat(Census.Rest(TimeSpan.FromSeconds(5), processors).TotalSeconds).IsLessEqual(10);
    }

    [TestCase]
    public async Task ItCountsThisDevice()
    {
        int? Count(string name, int most = Art.Top) => Wmi.Reader.Count(@"root\cimv2", name, most, CancellationToken.None);
        await Task.Run(() =>
        {
            AssertThat(Count("Win32_OperatingSystem") == 1).IsTrue();
            AssertThat(Count("Win32_Process") > 10).IsTrue();
            AssertThat(Count("Win32_Service", 5) == 5).IsTrue();
            AssertThat(Count("CIM_LogicalElement") == null).IsTrue();        // abstract
            AssertThat(Count("Win32_SystemUsers") == null).IsTrue();         // an association
            AssertThat(Count("Win32_ProductCheck") is null or 0).IsTrue();   // Windows Installer's
        });
    }
}
