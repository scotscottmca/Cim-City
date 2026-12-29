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
        AssertThat(Census.Rest(TimeSpan.Zero, processors).TotalMilliseconds).IsGreaterEqual(20);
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
