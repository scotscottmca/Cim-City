// What runs on this device. No Godot here.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class PulseTest
{
    [TestCase]
    public void ItListsTheSameProcessesAsWindows()
    {
        var all = Pulse.Windows().ToDictionary(p => p.Id);
        using var own = Process.GetCurrentProcess();
        var me = all[own.Id];
        AssertThat(me.Name).IsEqual(own.MainModule!.ModuleName);
        AssertThat(Math.Abs((me.Started - own.StartTime.ToUniversalTime()).TotalSeconds)).IsLess(1.0);
        AssertThat(me.Cpu).IsBetween(.01, own.TotalProcessorTime.TotalSeconds + 1);
        var want = Process.GetProcesses().Where(p => p.Id != 0).ToDictionary(p => p.Id, p => p.ProcessName);
        AssertThat(want.Keys.Count(all.ContainsKey)).IsGreater(want.Count * 9 / 10);   // some start and end in between
    }

    [TestCase]
    public async Task AfterAPauseThereIsNothingToCompareWith()
    {
        var found = new List<Snapshot>();
        var fails = false;
        var pulse = new Pulse(() => fails ? throw new InvalidOperationException("no") : []) { Every = TimeSpan.FromMilliseconds(30) };
        using var stop = new CancellationTokenSource(20000);
        var run = pulse.Run(s => { lock (found) found.Add(s); }, stop.Token);
        async Task Until(int n) { while (true) { lock (found) if (found.Count >= n) return; await Task.Delay(10, stop.Token); } }
        await Until(3);
        pulse.Paused = true;
        await Task.Delay(300);
        int n; lock (found) n = found.Count;
        await Task.Delay(200);
        lock (found) AssertThat(found.Count).IsEqual(n);
        pulse.Paused = false;
        await Until(n + 2);
        fails = true;
        await Task.Delay(200);
        int m; lock (found) m = found.Count;
        fails = false;
        await Until(m + 2);
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        AssertThat(found[0].Since).IsNull();
        AssertThat(found[1].Since).IsNotNull();
        AssertThat(found[n].Since).IsNull();
        AssertThat(found[n + 1].Since).IsNotNull();
        AssertThat(found[m].Since).IsNull();
    }
}
