// Every namespace is read, and what can't be read is marked, not dropped (#82, statements 7 and 17). No Godot here.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Microsoft.Management.Infrastructure;
using static GdUnit4.Assertions;

[TestSuite]
public class RegionTest
{
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    // A made-up device: root holds a, denied, broken and slow; a holds b.
    static Reader Fake(Func<string, IReadOnlyList<string>>? classes = null, Func<string, IReadOnlyList<string>>? inside = null) => new(
        (ns, _) => inside?.Invoke(ns) ?? ns switch { "root" => ["broken", "a", "denied"], @"root\a" => ["b"], _ => [] },
        (ns, _) => classes?.Invoke(ns) ?? ["One", "Two"],
        (_, _, _) => { },
        (_, _, _, _) => 0);

    static Town Find(IEnumerable<Town> towns, string path) => towns.Single(t => t.Path == path);
    static string Text(Unreadable? u) => u == null ? "read" : $"{u.Mark} | {u.Sign} | {u.Reason}";

    // Walked another way: PowerShell's Get-CimInstance does this query, one namespace at a time, as the same user.
    static ConcurrentDictionary<string, bool> Walk()
    {
        var all = new ConcurrentDictionary<string, bool>();
        var level = new List<string> { "root" };
        while (level.Count > 0)
        {
            var next = new ConcurrentBag<string>();
            var threads = level.Select(ns => new Thread(() =>
            {
                try
                {
                    using var s = CimSession.Create(null);
                    foreach (var i in s.QueryInstances(ns, "WQL", "SELECT * FROM __NAMESPACE")) next.Add($@"{ns}\{i.CimInstanceProperties["Name"].Value}");
                    all[ns] = true;
                }
                catch (CimException) { all[ns] = false; }
            })).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
            level = next.ToList();
        }
        return all;
    }

    [TestCase]
    public async Task EveryNamespaceOnThisDeviceIsATownOrFencedOff()
    {
        var want = Walk();
        AssertThat(want.Count).IsGreater(20);
        var towns = await Region.Read(Wmi.Reader, _ => { }, Limit, CancellationToken.None);
        AssertThat(string.Join(", ", want.Keys.Except(towns.Select(t => t.Path)))).IsEqual("");
        AssertThat(string.Join(", ", towns.Select(t => t.Path).Except(want.Keys))).IsEqual("");
        AssertThat(string.Join(", ", towns.Where(t => t.InsideProblem == null != want[t.Path]).Select(t => t.Path))).IsEqual("");
        // The same user is refused the class list exactly where the namespace refuses them.
        AssertThat(string.Join(", ", towns.Where(t => t.Problem == null != want[t.Path]).Select(t => $"{t.Path}: {t.Problem}"))).IsEqual("");
        AssertThat(Find(towns, @"root\CIMV2").Classes.Contains("Win32_Process")).IsTrue();
    }

    [TestCase]
    public async Task TownsComeSortedAndEachIsReportedOnce()
    {
        var found = new ConcurrentBag<string>();
        var towns = await Region.Read(Fake(), t => found.Add(t.Path), Limit, CancellationToken.None);
        AssertThat(string.Join(" ", towns.Select(t => t.Path))).IsEqual(@"root root\a root\a\b root\broken root\denied");
        AssertThat(string.Join(" ", found.Order(StringComparer.OrdinalIgnoreCase))).IsEqual(string.Join(" ", towns.Select(t => t.Path)));
        AssertThat(string.Join(" ", Find(towns, @"root\a\b").Classes)).IsEqual("One Two");
    }

    // Found on Windows Server 2025: the first read of root\virtualization\v2 lists 12 classes twice, and later ones don't.
    [TestCase]
    public async Task AClassThatWmiListsTwiceIsListedOnce()
    {
        var towns = await Region.Read(Fake(_ => ["CIM_Indication", "CIM_Indication", "One"]), _ => { }, Limit, CancellationToken.None);
        AssertThat(string.Join(" ", Find(towns, "root").Classes)).IsEqual("CIM_Indication One");
    }

    [TestCase]
    public async Task ADeniedNamespaceIsFencedAndAnyOtherFailureIsRoadworks()
    {
        IReadOnlyList<string>? Fail(string ns) => ns switch
        {
            @"root\denied" => throw new UnauthorizedAccessException("no entry"),
            @"root\broken" => throw new InvalidOperationException("the planned reason"),
            _ => null
        };
        var towns = await Region.Read(Fake(ns => Fail(ns)!, ns => Fail(ns)!), _ => { }, Limit, CancellationToken.None);
        AssertThat(towns.Count).IsEqual(5);
        AssertThat(Text(Find(towns, @"root\denied").Problem)).IsEqual("Fence | Fenced off: you don't have permission | no entry");
        AssertThat(Text(Find(towns, @"root\broken").Problem)).IsEqual("Roadworks | Couldn't read: an error | the planned reason");
        AssertThat(Find(towns, @"root\a\b").Problem == null).IsTrue();
    }

    // A namespace whose classes can be read keeps them when only the list of namespaces inside it fails.
    [TestCase]
    public async Task ClassesAreKeptWhenOnlyTheNamespacesInsideCannotBeListed()
    {
        var towns = await Region.Read(Fake(inside: ns => { if (ns == @"root\a") throw new UnauthorizedAccessException("no entry"); return null!; }), _ => { }, Limit, CancellationToken.None);
        var a = Find(towns, @"root\a");
        AssertThat(a.Classes.Count).IsEqual(2);
        AssertThat(a.Problem == null).IsTrue();
        AssertThat(a.InsideProblem?.Mark == Mark.Fence).IsTrue();
    }

    // A provider can ignore both the time limit and the cancellation, so the app stops waiting for it.
    [TestCase]
    public async Task AReadThatHangsIsRoadworksAndHoldsUpNothingElse()
    {
        using var never = new ManualResetEventSlim();
        try
        {
            var time = Stopwatch.StartNew();
            var towns = await Region.Read(Fake(ns => { if (ns == @"root\broken") never.Wait(20000); return null!; }), _ => { }, TimeSpan.FromSeconds(1), CancellationToken.None);
            AssertThat(time.Elapsed.TotalSeconds < 10).IsTrue();
            AssertThat(Find(towns, @"root\broken").Problem?.Mark == Mark.Roadworks).IsTrue();
            AssertThat(Find(towns, @"root\broken").Problem?.Sign).IsEqual("Couldn't read: timed out");
            AssertThat(Find(towns, @"root\a\b").Classes.Count).IsEqual(2);
        }
        finally { never.Set(); }
    }

    [TestCase]
    public async Task ClosingTheAppStopsTheRead()
    {
        using var stop = new CancellationTokenSource();
        var read = Region.Read(Fake(ns => { stop.Cancel(); return null!; }), _ => { }, Limit, stop.Token);
        var stopped = false;
        try { await read; } catch (OperationCanceledException) { stopped = true; }
        AssertThat(stopped).IsTrue();
    }

    // MI result codes and HRESULTs as WMI gave them on Windows Server 2025, and the ones today's app knows.
    [TestCase(2, 0x80041003u, true, "Fenced off: you don't have permission")]
    [TestCase(1, 0x80041003u, true, "Fenced off: you don't have permission")]
    [TestCase(1, 0x80070005u, true, "Fenced off: you don't have permission")]
    [TestCase(1, 0x80041062u, true, "Fenced off: you don't have permission")]
    [TestCase(1, 0x00040004u, false, "Couldn't read: timed out")]
    [TestCase(1, 0x800705B4u, false, "Couldn't read: timed out")]
    [TestCase(7, 0x8004100Cu, false, "Couldn't read: its provider doesn't support it")]
    [TestCase(1, 0x80041024u, false, "Couldn't read: its provider doesn't support it")]
    [TestCase(1, 0x80041014u, false, "Couldn't read: its provider failed")]
    [TestCase(1, 0x80041013u, false, "Couldn't read: its provider failed")]
    [TestCase(5, 0x80041010u, false, "Couldn't read: it's no longer there")]
    [TestCase(1, 0x80041001u, false, "Couldn't read: an error")]
    public void TheSignNamesTheReason(int native, uint hr, bool fence, string sign) =>
        AssertThat(Text(Unreadable.From(native, hr, "in full"))).IsEqual($"{(fence ? Mark.Fence : Mark.Roadworks)} | {sign} | in full");

    [TestCase]
    public async Task ARealClassIsReadAndAFailedOneSaysWhy()
    {
        Task<Unreadable?> Open(string name) => Region.Try(stop => Wmi.ReadClass(@"root\cimv2", name, stop), Limit, CancellationToken.None);
        AssertThat(Text(await Open("Win32_OperatingSystem"))).IsEqual("read");
        AssertThat((await Open("Win32_NotAClass"))?.Sign).IsEqual("Couldn't read: it's no longer there");
        // Win32_SID can only be read by key.
        AssertThat((await Open("Win32_SID"))?.Sign).IsEqual("Couldn't read: its provider doesn't support it");
    }

    // Reading a Windows Installer class makes Windows check, and perhaps repair, every installed product. Here the provider
    // is asked about, not the name.
    [TestCase]
    public async Task AClassWhoseReadingChangesTheDeviceIsNotRead()
    {
        var no = await Region.Try(stop => Wmi.ReadClass(@"root\cimv2", "Win32_SoftwareFeature", stop), Limit, CancellationToken.None);
        AssertThat(no?.Mark == Mark.Roadworks).IsTrue();
        AssertThat(no?.Sign).IsEqual("Not read: reading it could change this device");
    }
}
