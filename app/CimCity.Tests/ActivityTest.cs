// What the device does, as traffic (statement 21). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class ActivityTest
{
    static readonly string[] Known = ["Win32_Process", "Win32_Service", "Win32_Processor", "Win32_LogicalDisk", "Win32_DiskDrive", "Win32_NetworkAdapter", "Msft_Providers", "Win32_Fan"];
    static readonly CityMap Map = CityMap.Lay([new Town("root", ["Win32_Process", "One"], null, null), new Town(@"root\cimv2", [.. Known, .. Enumerable.Range(0, 80).Select(n => "Thing" + n)], null, null),
        new Town(@"root\StandardCimv2", ["MSFT_NetTCPConnection"], null, null)], 7);
    static Building Of(string name, string ns = @"root\cimv2") => Map.Settlements.Single(s => s.Town.Path == ns).Districts.SelectMany(d => d.Buildings).Single(b => b.Class == name);
    static readonly DateTime Long = new(2027, 1, 1);
    static readonly TimeSpan Two = TimeSpan.FromSeconds(2);
    const int Me = 999;

    static Activity New() => new(Map, Me, 8);
    static double Rate(Activity a, string from, string to) => a.Flows.Where(f => f.From == Of(from) && f.To.Class == to).Sum(f => f.Rate);
    static double Round(Activity a, string at) => a.Flows.Where(f => f.To == Of(at) && f.From.Class.StartsWith("Thing")).Sum(f => f.Rate);

    // A process that does this much in each of five snapshots.
    static void Run(Activity a, double cpu, double io, int id = 10, string name = "chrome.exe")
    {
        for (var n = 0; n < 6; n++) a.Take(new Snapshot([new Proc(id, name, Long, 1000 + n * cpu * 2, (long)(n * io * 2))], n == 0 ? null : Two));
    }

    [TestCase]
    public void ABusyProcessFillsItsRoadsAndTheSignSaysWhy()
    {
        var (idle, busy) = (New(), New());
        Run(idle, .01, 1e4);
        Run(busy, .35, 12e6);
        AssertThat(busy.Flows.Sum(f => f.Rate)).IsGreater(idle.Flows.Sum(f => f.Rate) * 10);
        AssertThat(Rate(busy, "Win32_Process", "Win32_Processor")).IsGreater(0);
        AssertThat(Rate(busy, "Win32_Process", "Win32_LogicalDisk")).IsGreater(0);
        AssertThat(busy.Flows.Any(f => f.To == Of("Win32_Process") && f.From.Class.StartsWith("Thing"))).IsTrue();
        AssertThat(busy.Flows.Any(f => f.From == Of("Win32_Process", "root") || f.To == Of("Win32_Process", "root"))).IsFalse();   // the copy in another namespace
        AssertThat(busy.Why(Of("Win32_Process"))).IsEqual("Busy: chrome.exe 35% of a core, 12 MB/s");
        AssertThat(busy.Why(Of("Win32_Fan"))).IsNull();
        AssertThat(idle.Why(Of("Win32_Process"))).IsNull();
    }

    // The first snapshot has processor time since each process started, and so does the first after a pause.
    [TestCase]
    public void WithNothingToCompareWithNothingIsBusy()
    {
        var a = New();
        a.Take(new Snapshot([new Proc(10, "old.exe", Long, 90000, 1L << 40)], null));
        AssertThat(a.Flows.Count).IsEqual(0);
        a.Take(new Snapshot([new Proc(10, "old.exe", Long, 90000, 1L << 40)], Two));
        AssertThat(a.Flows.Count).IsEqual(0);
        a.Take(new Snapshot([new Proc(10, "old.exe", Long, 99000, 1L << 41)], null));
        AssertThat(a.Flows.Count).IsEqual(0);
    }

    [TestCase]
    public void CimCitysOwnWorkIsLeftOut()
    {
        var a = New();
        Run(a, 4, 1e9, Me, "CimCity.exe");
        a.Asked(new Query(Me, "", @"Start IWbemServices::ExecQuery - root\cimv2 : select * from Win32_Fan"));
        a.Take(new Wires([Connection(Me, "10.0.0.9")], 0, null, null));
        AssertThat(a.Flows.Count).IsEqual(0);
        // WMI's providers work for the census too, up to its share of 2% of 8 cores.
        Run(a, .15, 0, 11, "WmiPrvSE.exe");
        AssertThat(Rate(a, "Win32_Process", "Msft_Providers")).IsEqual(0);
        Run(a, 1, 0, 11, "WmiPrvSE.exe");
        AssertThat(Rate(a, "Win32_Process", "Msft_Providers")).IsGreater(.5);
        AssertThat(a.Why(Of("Msft_Providers"))!).StartsWith("Busy: WMI's providers ");
    }

    static Tcp Connection(int pid, string far, int port = 443) => new(pid, new(IPAddress.Parse("10.0.0.1"), 50000 + port), new(IPAddress.Parse(far), port));

    [TestCase]
    public void WhatAServiceDoesIsTheServicesTraffic()
    {
        var a = New();
        a.Take(new Wires([Connection(20, "10.0.0.9"), Connection(20, "10.0.0.8")], null, 5e6, new HashSet<int> { 20 }));
        Run(a, 1, 20e6, 20, "svchost.exe");
        AssertThat(Rate(a, "Win32_Service", "Win32_Processor")).IsGreater(.5);
        AssertThat(Rate(a, "Win32_Service", "Win32_NetworkAdapter")).IsGreater(0);
        AssertThat(Rate(a, "Win32_Process", "Win32_Processor")).IsEqual(0);
        AssertThat(Rate(a, "Win32_Process", "Win32_NetworkAdapter")).IsEqual(0);
        AssertThat(a.Why(Of("Win32_NetworkAdapter"))!).EndsWith("over the network");
        // Its connections, in the namespace where that class is.
        AssertThat(a.Flows.Count(f => f.To.Class == "MSFT_NetTCPConnection")).IsEqual(0);   // two of them are next to nothing
        a.Take(new Wires([.. Enumerable.Range(0, 200).Select(n => Connection(30, "10.0.0.7", n))], null, 5e6, new HashSet<int> { 20 }));
        AssertThat(Rate(a, "Win32_Process", "MSFT_NetTCPConnection")).IsGreater(.1);
        AssertThat(Rate(a, "Win32_Process", "Win32_NetworkAdapter")).IsGreater(0);
    }

    [TestCase]
    public void ProcessesThatTalkToEachOtherMakeTraffic()
    {
        var a = New();
        var near = Enumerable.Range(0, 40).Select(n => Connection(30, "127.0.0.1", n)).ToList();
        for (var n = 0; n < 4; n++) a.Take(new Wires([], 0, null, null));
        AssertThat(Rate(a, "Win32_Process", "Win32_Service")).IsEqual(0);
        for (var n = 0; n < 4; n++) a.Take(new Wires(near, 0, null, null));
        var open = Rate(a, "Win32_Process", "Win32_Service");
        AssertThat(open).IsGreater(0);
        for (var n = 0; n < 6; n++) a.Take(new Wires(near, 300 + n % 2 * 40, null, null));   // pipes that come and go
        AssertThat(Rate(a, "Win32_Process", "Win32_Service")).IsGreater(open);
    }

    [TestCase(@"Start IWbemServices::ExecQuery - root\cimv2 : select * from Win32_Fan where x = 'from y'")]
    [TestCase(@"Start IWbemServices::CreateInstanceEnum - ROOT\CIMV2 : Win32_Fan")]
    [TestCase(@"Start IWbemServices::GetObject - root\cimv2 : Win32_Fan.DeviceID=""1""")]
    [TestCase(@"Start IWbemServices::ExecNotificationQuery - \\.\root\cimv2 : select * from __InstanceCreationEvent within 5 where TargetInstance isa 'Win32_Fan'")]
    public void AQueryInWmisLogBringsCarsToItsClass(string operation)
    {
        var a = New();
        a.Asked(new Query(5, "", operation));
        AssertThat(Rate(a, "Win32_Process", "Win32_Fan")).IsGreater(0);
        AssertThat(a.Why(Of("Win32_Fan"))).IsEqual("Busy: in WMI's log once in the last minute");
        for (var n = 0; n < 40; n++) a.Take(new Snapshot([], Two));
        AssertThat(a.Flows.Count).IsEqual(0);   // a minute later
    }

    [TestCase]
    public void WhatCannotBeUnderstoodIsNobodysTraffic()
    {
        var a = New();
        foreach (var text in new[] { @"connect to namespace : root\SECURITY", "", "Start x", @"Start IWbemServices::ExecQuery - root\cimv2 : select * from Nowhere" }) a.Asked(new Query(5, "", text));
        AssertThat(a.Flows.Count).IsEqual(0);
    }

    [TestCase]
    public void AClassWithMoreInstancesThanBeforeGetsVisitors()
    {
        var a = New();
        a.Changed(Of("Win32_Fan"), 3);
        AssertThat(Round(a, "Win32_Fan")).IsGreater(0);
        for (var n = 0; n < 60; n++) a.Take(new Snapshot([], Two));
        AssertThat(a.Flows.Count).IsEqual(0);
    }

    [TestCase]
    public void AnEventOfWmisLogIsRead()
    {
        const string failed = "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>5858</EventID></System><UserData><Operation_ClientFailure xmlns='http://manifests.microsoft.com/win/2006/windows/WMI'>"
            + @"<User>A\b</User><ClientProcessId>34232</ClientProcessId><Operation>Start IWbemServices::CreateInstanceEnum - root\WMI : MSiSCSI</Operation></Operation_ClientFailure></UserData></Event>";
        const string waits = "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>5860</EventID></System><UserData><Operation_TemporaryEssStarted xmlns='http://manifests.microsoft.com/win/2006/windows/WMI'>"
            + @"<NamespaceName>ROOT\CIMV2</NamespaceName><Query>SELECT * FROM Win32_Fan</Query><Processid>292</Processid></Operation_TemporaryEssStarted></UserData></Event>";
        AssertThat(Wiring.Read(failed) == new Query(34232, "", @"Start IWbemServices::CreateInstanceEnum - root\WMI : MSiSCSI")).IsTrue();
        AssertThat(Wiring.Read(waits) == new Query(292, @"ROOT\CIMV2", "SELECT * FROM Win32_Fan")).IsTrue();
        AssertThat(Wiring.Read("<Event><System/></Event>") == null).IsTrue();
    }

    // One that fails is left out with a line in the log, the others go on, and in the background there's nothing.
    [TestCase]
    public async Task ASourceThatFailsIsAbsentAndAPauseStopsThemAll()
    {
        var (reads, open, paused) = (0, 0, false);
        var (lines, found) = (new List<string>(), new List<Wires>());
        using var stop = new CancellationTokenSource(20000);
        var from = new Wiring.Sources(() => throw new UnauthorizedAccessException("not for you"), () => { reads++; return 7; }, () => 0, () => new HashSet<int>(), _ => { open++; return new Closes(() => open--); });
        var run = Task.Run(() => Wiring.Run(from, () => paused, w => { lock (found) found.Add(w); }, _ => { }, l => { lock (lines) lines.Add(l); }, stop.Token));
        async Task Until(Func<bool> done) { while (!done()) await Task.Delay(20, stop.Token); }
        await Until(() => { lock (found) return found.Count >= 2; });
        AssertThat(open).IsEqual(1);
        AssertThat(string.Join("|", lines)).IsEqual("traffic goes on without the connections: not for you");
        AssertThat(found[0].Tcp).IsNull();
        AssertThat(found[0].Pipes).IsEqual(7);
        paused = true;
        await Until(() => open == 0);
        var before = reads;
        await Task.Delay(700);
        AssertThat(reads).IsEqual(before);
        paused = false;
        await Until(() => reads > before);
        AssertThat(open).IsEqual(1);
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        AssertThat(open).IsEqual(0);
    }
    sealed class Closes(Action close) : IDisposable { public void Dispose() => close(); }

    // This device's own, as whoever runs the tests.
    [TestCase]
    public void WindowsTellsAboutItsConnectionsPipesAndServices()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var client = new System.Net.Sockets.TcpClient(System.Net.Sockets.AddressFamily.InterNetwork);
        client.Connect((IPEndPoint)listener.LocalEndpoint);
        var time = System.Diagnostics.Stopwatch.StartNew();
        var tcp = Wiring.Windows.Tcp();
        var mine = tcp.Single(t => t.Near.Equals(client.Client.LocalEndPoint));
        AssertThat(mine.Pid).IsEqual(System.Environment.ProcessId);
        AssertThat(mine.Far.Equals(listener.LocalEndpoint)).IsTrue();
        var took = time.Elapsed.TotalMilliseconds; time.Restart();
        AssertThat(Wiring.Windows.Pipes()).IsGreater(5);
        var pipes = time.Elapsed.TotalMilliseconds; time.Restart();
        AssertThat(Wiring.Windows.Services().Count).IsGreater(5);
        var services = time.Elapsed.TotalMilliseconds; time.Restart();
        AssertThat(Wiring.Windows.Network()).IsGreaterEqual(0L);
        Console.WriteLine($"connections {took:F1} ms, pipes {pipes:F1}, services {services:F1}, network {time.Elapsed.TotalMilliseconds:F1}");
        foreach (var id in Wiring.Windows.Services()) AssertThat(id).IsGreater(0);
    }
}
