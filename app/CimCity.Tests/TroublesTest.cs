// What the emergency services come for (statements 25 to 27), from made-up readings: each trigger, and beside it what looks like it and isn't one. No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class TroublesTest
{
    static readonly DateTime T = new(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);
    static DateTime At(double seconds) => T.AddSeconds(seconds);
    static readonly TimeSpan Day = TimeSpan.FromDays(1);
    static string Say(IEnumerable<Trouble?> all) => string.Join(", ", all.OfType<Trouble>().Select(t => $"{t.Duty} {t.Kind} {t.Who}"));
    static string Say(Trouble? t) => Say([t]);

    // ---------- police: what's stuck (statement 25) ----------

    [TestCase]
    public void AWindowThatHangsOnTwoLooksIsATrouble()
    {
        var watch = new HungWatch();
        HungWindow[] hung = [new(7, "notes.exe", "My notes"), new(7, "notes.exe", "Another window of it")];
        AssertThat(Say(watch.Look(hung, At(0)))).IsEqual("");   // it may only be busy
        var found = watch.Look(hung, At(4));
        AssertThat(Say(found)).IsEqual("Police Hung notes.exe");
        AssertThat(found[0].Says).Contains("My notes");
        AssertThat(found[0].Since).IsEqual(At(0));
        AssertThat(Say(watch.Look([], At(8)))).IsEqual("");
        AssertThat(Say(watch.Look(hung, At(12)))).IsEqual("");   // it answered in between
    }

    [TestCase]
    public void TheAppsOwnWindowIsNone()
    {
        var watch = new HungWatch();
        for (var n = 0; n < 3; n++) AssertThat(Say(watch.Look([new(1, "CimCity.exe", "CIM City")], At(n * 4)))).IsEqual("");
    }

    // Looks at the same services every 10 seconds, and gives what was found each time.
    static List<string> Look(IEnumerable<ServiceLook[]> looks, Func<string, ServiceStart?>? start = null, TimeSpan? up = null, double every = 10)
    {
        var watch = new ServiceWatch();
        return [.. looks.Select((l, n) => Say(watch.Look(l, start ?? (_ => new(2)), At(n * every), up ?? Day)))];
    }
    static string Last(ServiceLook s, ServiceStart? start, TimeSpan? up = null) => Look([[s], [s], [s]], _ => start, up)[^1];

    [TestCase(2)]
    [TestCase(3)]
    public void AServiceThatStaysInStartingOrStoppingIsATrouble(int state)
    {
        ServiceLook[] stuck = [new("Spooler", "Print Spooler", state)], fine = [new("Spooler", "Print Spooler", 4)];
        AssertThat(string.Join("|", Look([stuck, stuck, stuck, fine]))).IsEqual("||Police StuckService Print Spooler|");
        // It starts in time, or it's slow and gets on with it, or it's stopped halfway and started again.
        AssertThat(string.Concat(Look([stuck, fine, stuck, fine, stuck]))).IsEqual("");
        AssertThat(string.Concat(Look(Enumerable.Range(0, 5).Select(n => new[] { stuck[0] with { Check = (uint)n } })))).IsEqual("");
        AssertThat(string.Concat(Look([stuck, [stuck[0] with { State = 5 - state }], stuck, [stuck[0] with { State = 5 - state }]]))).IsEqual("");
    }

    [TestCase]
    public void NobodyKnowsHowLongAfterTheBackground() =>
        AssertThat(string.Concat(Look([[new("A", "A", 2)], [new("A", "A", 2)]], every: 3600))).IsEqual("");

    // ---------- ambulances: an automatic service that isn't running (statement 26) ----------

    [TestCase]
    public void AnAutomaticServiceThatIsNotRunningIsATrouble()
    {
        ServiceLook stopped = new("Spooler", "Print Spooler", 1);
        AssertThat(Last(stopped, new(2))).IsEqual("Hospital NotRunning Print Spooler");
        AssertThat(Last(stopped with { Exit = 1077 }, new(2))).IsEqual("Hospital NotRunning Print Spooler");
        AssertThat(Last(stopped with { Exit = 1067 }, new(2, Delayed: true))).IsEqual("Hospital NotRunning Print Spooler");
        AssertThat(string.Join("|", Look([[stopped], [stopped], [stopped with { State = 4 }]]))).IsEqual("|Hospital NotRunning Print Spooler|");   // not while it's only restarted
    }

    [TestCase]
    public void AServiceThatIsMeantToBeStoppedIsNone()
    {
        ServiceLook stopped = new("Spooler", "Print Spooler", 1);
        AssertThat(Last(stopped, new(3))).IsEqual("");                                   // started by hand, and stopped by hand
        AssertThat(Last(stopped, new(4))).IsEqual("");                                   // disabled
        AssertThat(Last(stopped, new(2, Triggered: true))).IsEqual("");                  // waits for something to start it
        AssertThat(Last(stopped, new(2, Delayed: true))).IsEqual("");                    // an updater that did its work
        AssertThat(Last(stopped, new(2), TimeSpan.FromMinutes(1))).IsEqual("");          // Windows has only just started
        AssertThat(Last(stopped with { Exit = 1077 }, new(2, Delayed: true), TimeSpan.FromMinutes(5))).IsEqual("");
        AssertThat(Last(stopped with { Type = 0x60 }, new(2))).IsEqual("");              // the template of each user's own one
        AssertThat(Last(stopped with { State = 7 }, new(2))).IsEqual("");                // paused
        AssertThat(Last(stopped, null)).IsEqual("");                                     // how it starts can't be read
    }

    // ---------- ambulances: the event logs ----------

    static LogEvent Scm(int id, params string[] data) => new("Service Control Manager", id, T, data);

    [TestCase(7000, "Print Spooler|%%1053")]
    [TestCase(7001, "Print Spooler|HTTP Service|%%1068")]
    [TestCase(7009, "30000|Print Spooler")]
    [TestCase(7011, "30000|Print Spooler")]
    [TestCase(7022, "Print Spooler")]
    [TestCase(7023, "Print Spooler|%%126")]
    [TestCase(7024, "Print Spooler|%%3221225547")]
    [TestCase(7031, "Print Spooler|1|60000|1|Restart the service")]
    [TestCase(7034, "Print Spooler|2")]
    [TestCase(7038, "Print Spooler|.\\printer|%%1326")]
    public void AServiceThatFailsIsATrouble(int id, string data)
    {
        var t = Rules.Of(Scm(id, data.Split('|')))!;
        AssertThat(Say(t)).IsEqual("Hospital ServiceFailed Print Spooler");
        AssertThat(t.Past && t.Since == T && t.Says.EndsWith('.') && t.Try != "").IsTrue();
    }

    [TestCase]
    public void WhatElseTheServicesLogIsNone()
    {
        AssertThat(Say(Rules.Of(Scm(7036, "Print Spooler", "stopped")))).IsEqual("");                       // by hand, for one
        AssertThat(Say(Rules.Of(Scm(7040, "Print Spooler", "auto start", "demand start")))).IsEqual("");
        AssertThat(Say(Rules.Of(Scm(7045, "New service")))).IsEqual("");
        AssertThat(Say(Rules.Of(Scm(7000)))).IsEqual("");                                                  // of nobody
        AssertThat(Say(Rules.Of(new("Another source", 7000, T, ["Print Spooler"])))).IsEqual("");
    }

    static LogEvent Crash(string who, double at = 0) => new("Application Error", 1000, At(at), [who, "1.0", "0", "ntdll.dll", "1.0", "0", "c0000005", "00", "0x1"]);
    static LogEvent Wer(string what, string who) => new("Windows Error Reporting", 1001, T, ["1", "4", what, "Not available", "0", who, "1.0"]);

    [TestCase]
    public void AProgramThatCrashesIsATrouble()
    {
        AssertThat(Say(Rules.Of(Crash("notes.exe")))).IsEqual("Hospital Crashed notes.exe");
        AssertThat(Rules.Of(Crash("notes.exe"))!.Says).IsEqual("It crashed in ntdll.dll, with code 0xC0000005.");
        foreach (var what in new[] { "APPCRASH", "BEX64", "CLR20r3", "MoAppCrash", "InPageError" }) AssertThat(Say(Rules.Of(Wer(what, "notes.exe")))).IsEqual("Hospital Crashed notes.exe");
        foreach (var what in new[] { "AppHangB1", "MoAppHang" }) AssertThat(Say(Rules.Of(Wer(what, "notes.exe")))).IsEqual("Police Hung notes.exe");
        AssertThat(Say(Rules.Of(new("Application Hang", 1002, T, ["notes.exe", "1.0", "0x1"])))).IsEqual("Police Hung notes.exe");
    }

    [TestCase]
    public void WhatElseWindowsReportsIsNone()
    {
        foreach (var what in new[] { "WindowsUpdateFailure3", "StoreAgentScanForUpdatesFailure0", "RADAR_PRE_LEAK_64", "PnPDriverInstallError", "" }) AssertThat(Say(Rules.Of(Wer(what, "notes.exe")))).IsEqual("");
        AssertThat(Say(Rules.Of(new("MsiInstaller", 1000, T, ["notes.exe"])))).IsEqual("");
        // The app's own trouble, and WMI's host, which may have failed on the app's own read.
        AssertThat(Say(Rules.Of(Crash("CimCity.exe")))).IsEqual("");
        AssertThat(Say(Rules.Of(Crash("WmiPrvSE.exe")))).IsEqual("");
        AssertThat(Say(Rules.Of(Wer("APPCRASH", "wmiprvse.exe")))).IsEqual("");
    }

    [TestCase]
    public void WhatFailsAgainAndAgainKeepsRestarting()
    {
        var all = new Repeats();
        foreach (var at in new[] { 0.0, 900 }) { all.Add(Crash("server.exe", at)); all.Add(Scm(7034, "Server", "1") with { At = At(at + 2) }); }
        all.Add(Wer("APPCRASH", "server.exe"));   // the same crash once more
        AssertThat(Say(all.Now(At(1000)))).IsEqual("");   // twice
        all.Add(Crash("server.exe", 1800));
        all.Add(Scm(7031, "Server", "3") with { At = At(1802) });
        AssertThat(Say(all.Now(At(1810)))).IsEqual("Hospital KeepsRestarting server.exe, Hospital KeepsRestarting Server");
        AssertThat(string.Join(",", all.Now(At(1810)).Select(t => t.Classes[0]))).IsEqual("Win32_Process,Win32_Service");
        AssertThat(Say(all.Now(At(4000)))).IsEqual("");   // it goes well again
    }

    // ---------- ambulances: a crash loop, from what runs ----------

    // The program runs for so long and ends with this code, over and over. Gives what was found at any time.
    static string Loop(string name, int? code, double runs, int times, bool held = true)
    {
        var (found, id) = ("", 10);
        var open = 0;
        var watch = new RestartWatch(p => held ? new Exit(() => { AssertThat(p.Name).IsEqual(name); return code; }, () => open--) : null);
        List<Proc> Now(double at) => [new(4, "System", T, 1, 1), new(id, name, At(Math.Floor(at / runs) * runs), 0, 0)];
        for (var at = 0.0; at < runs * times; at += 2)
        {
            id = 10 + (int)(at / runs);
            found = Say(watch.Look(new Snapshot(Now(at), at == 0 ? null : TimeSpan.FromSeconds(2)), At(at))) is var f and not "" ? f : found;
        }
        return found;
    }

    [TestCase]
    public void AProgramThatKeepsEndingBadlyIsATrouble()
    {
        AssertThat(Loop("server.exe", unchecked((int)0xC0000005), 2, 8)).IsEqual("Hospital KeepsRestarting server.exe");
        AssertThat(Loop("server.exe", unchecked((int)0xE0434352), 30, 8)).IsEqual("Hospital KeepsRestarting server.exe");
        AssertThat(Loop("server.exe", 1, 20, 8)).IsEqual("Hospital KeepsRestarting server.exe");
    }

    [TestCase]
    public void ToolsThatComeAndGoAreNone()
    {
        AssertThat(Loop("git.exe", 0, 2, 50)).IsEqual("");
        AssertThat(Loop("conhost.exe", 0, 30, 20)).IsEqual("");
        AssertThat(Loop("grep.exe", 1, 2, 50)).IsEqual("");                            // that's its answer
        AssertThat(Loop("shell.exe", unchecked((int)0xC000013A), 20, 8)).IsEqual("");   // Ctrl+C
        AssertThat(Loop("shell.exe", -1, 20, 8)).IsEqual("");                           // ended by another program
        AssertThat(Loop("server.exe", -5, 20, 3)).IsEqual("");                          // not often
        AssertThat(Loop("server.exe", -5, 900, 6)).IsEqual("");                         // not within minutes
        AssertThat(Loop("server.exe", -5, 20, 8, held: false)).IsEqual("");             // Windows doesn't say how it ended
        AssertThat(Loop("server.exe", null, 20, 8)).IsEqual("");
        AssertThat(Loop("WmiPrvSE.exe", -5, 20, 8)).IsEqual("");
    }

    [TestCase]
    public void WhatEndedInTheBackgroundIsNotHeldAgainstIt()
    {
        var watch = new RestartWatch(_ => new Exit(() => -5, () => { }));
        for (var n = 0; n < 10; n++) AssertThat(Say(watch.Look(new Snapshot([new(n + 10, "server.exe", At(n), 0, 0)], null), At(n * 20)))).IsEqual("");
    }

    // ---------- fire crews: hardware (statement 27) ----------

    static Dictionary<string, object?> Row(params (string, object?)[] values) => values.ToDictionary(v => v.Item1, v => v.Item2);

    [TestCase]
    public void ADeviceWithAProblemCodeIsATrouble()
    {
        foreach (var code in new uint[] { 1, 10, 14, 22, 28, 31, 43, 52, 99 })
        {
            var t = Rules.Device(Row(("Name", "Ethernet Controller"), ("ConfigManagerErrorCode", code)), T)!;
            AssertThat(Say(t)).IsEqual("Fire Device Ethernet Controller");
            AssertThat(t.Says).EndsWith($" (code {code}).");
        }
        AssertThat(Rules.Device(Row(("Name", "X"), ("ConfigManagerErrorCode", 22u)), T)!.Says).StartsWith("It's switched off in Device Manager");
        AssertThat(Say(Rules.Device(Row(("DeviceID", @"PCI\1"), ("ConfigManagerErrorCode", 28u)), T))).IsEqual(@"Fire Device PCI\1");
        AssertThat(Say(Rules.Device(Row(("Name", "X"), ("ConfigManagerErrorCode", 0u)), T))).IsEqual("");
        AssertThat(Say(Rules.Device(Row(("Name", "X"), ("ConfigManagerErrorCode", null)), T))).IsEqual("");
        AssertThat(Say(Rules.Device(Row(("Name", "X")), T))).IsEqual("");
    }

    [TestCase]
    public void ADiskInBadHealthIsATrouble()
    {
        AssertThat(Say(Rules.Disk(Row(("FriendlyName", "Disk"), ("HealthStatus", (ushort)1), ("OperationalStatus", new ushort[] { 2 })), T))).IsEqual("Fire Disk Disk");
        AssertThat(Say(Rules.Disk(Row(("FriendlyName", "Disk"), ("HealthStatus", (ushort)2), ("OperationalStatus", null)), T))).IsEqual("Fire Disk Disk");
        AssertThat(Say(Rules.Disk(Row(("FriendlyName", "Disk"), ("HealthStatus", (ushort)0), ("OperationalStatus", new ushort[] { 5 })), T))).IsEqual("Fire Disk Disk");
        AssertThat(Say(Rules.Disk(Row(("FriendlyName", "Disk"), ("HealthStatus", (ushort)0), ("OperationalStatus", new ushort[] { 2 })), T))).IsEqual("");
        AssertThat(Say(Rules.Disk(Row(("FriendlyName", "Disk"), ("HealthStatus", (ushort)5), ("OperationalStatus", null)), T))).IsEqual("");   // not known, as a virtual disk's often is
        AssertThat(Say(Rules.Smart(Row(("InstanceName", "Disk"), ("PredictFailure", true)), T))).IsEqual("Fire Disk Disk");
        AssertThat(Say(Rules.Smart(Row(("InstanceName", "Disk"), ("PredictFailure", false)), T))).IsEqual("");
        AssertThat(Say(Rules.Smart(Row(("InstanceName", "Disk")), T))).IsEqual("");
    }

    static Dictionary<string, object?> Acpi(double celsius, double? critical) => Row(("InstanceName", "TZ0"), ("CurrentTemperature", (uint)((celsius + 273.2) * 10)), ("CriticalTripPoint", critical is { } c ? (uint)((c + 273.2) * 10) : null));
    static Dictionary<string, object?> Zone(double celsius, uint reasons = 0, uint limit = 100) => Row(("Name", "TZ0"), ("HighPrecisionTemperature", (uint)((celsius + 273.2) * 10)), ("ThrottleReasons", reasons), ("PercentPassiveLimit", limit));

    [TestCase]
    public void HeatIsATrouble()
    {
        AssertThat(Say(Rules.Heat(Acpi(101, 105), T))).IsEqual("Fire Heat TZ0");
        AssertThat(Say(Rules.Heat(Acpi(96, null), T))).IsEqual("Fire Heat TZ0");
        AssertThat(Say(Rules.Heat(Acpi(96, 119), T))).IsEqual("");        // its own limit counts
        AssertThat(Say(Rules.Heat(Acpi(45, 105), T))).IsEqual("");
        AssertThat(Say(Rules.Heat(Acpi(45, 0), T))).IsEqual("");          // a limit that can't be
        AssertThat(Say(Rules.Heat(Row(("CurrentTemperature", 0u)), T))).IsEqual("");
        AssertThat(Say(Rules.Heat(Row(("CurrentTemperature", 9999u)), T))).IsEqual("");
        AssertThat(Say(Rules.Zone(Zone(97), T))).IsEqual("Fire Heat TZ0");
        AssertThat(Say(Rules.Zone(Zone(80, 1, 60), T))).IsEqual("Fire Heat TZ0");   // Windows slows it down
        AssertThat(Say(Rules.Zone(Zone(28), T))).IsEqual("");
        AssertThat(Say(Rules.Zone(Zone(50, 2, 60), T))).IsEqual("");      // for another reason, such as the power plan
        var watch = new HeatWatch();
        AssertThat(Say(watch.Look([Rules.Zone(Zone(97), T)]))).IsEqual("");   // for a moment
        AssertThat(Say(watch.Look([Rules.Zone(Zone(97), At(120))]))).IsEqual("Fire Heat TZ0");
        AssertThat(Say(watch.Look([Rules.Zone(Zone(60), At(240))]))).IsEqual("");
    }

    [TestCase]
    public void ABadBatteryIsATrouble()
    {
        AssertThat(Say(Rules.Battery(Row(("Name", "B"), ("Status", "Degraded"), ("BatteryStatus", (ushort)2)), T))).IsEqual("Fire Battery B");
        AssertThat(Say(Rules.Battery(Row(("Name", "B"), ("Status", "OK"), ("BatteryStatus", (ushort)5)), T))).IsEqual("Fire Battery B");
        AssertThat(Say(Rules.Battery(Row(("Name", "B"), ("Status", "OK"), ("BatteryStatus", (ushort)1)), T))).IsEqual("");   // it's in use
        AssertThat(Say(Rules.Battery(Row(("Name", "B")), T))).IsEqual("");
        AssertThat(Say(Rules.Worn(50000, 20000, T))).IsEqual("Fire Battery The battery");
        AssertThat(Say(Rules.Worn(50000, 30000, T))).IsEqual("");
        AssertThat(Say(Rules.Worn(0, 0, T))).IsEqual("");
        AssertThat(Say(Rules.Worn(null, 20000, T))).IsEqual("");
    }

    // ---------- all together ----------

    [TestCase]
    public void WhatHappenedStaysForAnHourAndWhatLastsUntilItIsOver()
    {
        var all = new Troubles();
        all.Happened(Rules.Of(Crash("a.exe"))!);
        all.Happened(Rules.Of(Wer("APPCRASH", "a.exe") with { At = At(2) })!);   // the same crash
        Trouble device = Rules.Device(Row(("Name", "X"), ("ConfigManagerErrorCode", 28u)), T)!;
        all.Report("devices", [device]);
        AssertThat(Say(all.Now(At(10)))).IsEqual("Hospital Crashed a.exe, Fire Device X");
        AssertThat(all.Now(At(10))[0].Says).Contains("ntdll");
        all.Report("devices", [device with { Since = At(300) }]);   // found again
        AssertThat(all.Now(At(310))[1].Since).IsEqual(T);
        all.Happened(Rules.Of(Crash("a.exe", 600))!);   // another crash
        AssertThat(all.Now(At(610))[0].Since).IsEqual(At(600));
        AssertThat(Say(all.Now(At(3700)))).IsEqual("Hospital Crashed a.exe, Fire Device X");
        all.Report("devices", []);
        AssertThat(Say(all.Now(At(4300)))).IsEqual("");
    }

    // Runs the patrol until it has looked everywhere, and gives what it found and what it wrote in the log.
    static async Task<(Troubles all, List<string> log)> Patrolling(Looks looks, double pace = .01, int ms = 0)
    {
        var (all, log, stop) = (new Troubles(), new List<string>(), new CancellationTokenSource());
        var patrol = new Patrol(looks, l => { lock (log) log.Add(l); }) { Pace = pace };
        var run = Task.Run(() => patrol.Run(change => { lock (all) change(all); }, stop.Token));
        for (var n = 0; n < 600 && !all.Looked; n++) await Task.Delay(100);
        await Task.Delay(ms);
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        AssertThat(all.Looked).IsTrue();
        return (all, log);
    }

    // Statement 17: what the app itself fails to read is never a trouble. It's one line in the log, however often it's tried.
    [TestCase("denied")]
    [TestCase("failed")]
    [TestCase("slow")]
    public async Task AReadThatFailsIsNoTrouble(string how)
    {
        Exception No() => how switch { "denied" => new UnauthorizedAccessException("not for you"), "slow" => new TimeoutException("no answer"), _ => new InvalidOperationException("broken") };
        var looks = new Looks { Hung = () => throw No(), Services = () => throw No(), Events = _ => throw No(), Ask = (_, _, _) => throw No(), Zones = () => throw No() };
        var (all, log) = await Patrolling(looks, .0005, 1500);
        AssertThat(Say(all.Now(DateTime.UtcNow))).IsEqual("");
        AssertThat(all.Unseen.Count).IsEqual(10);
        AssertThat(log.Count).IsEqual(10);
        AssertThat(log.Distinct().Count()).IsEqual(10);
    }

    [TestCase]
    public async Task ThePatrolFindsEveryKind()
    {
        var hung = new HungWindow(7, "notes.exe", "My notes");
        IReadOnlyList<IReadOnlyDictionary<string, object?>> Ask(string ns, string query, CancellationToken _) => query.Split(" FROM ")[1].Split(' ')[0] switch
        {
            "Win32_PnPEntity" => [Row(("Name", "Device"), ("ConfigManagerErrorCode", 28u))],
            "MSFT_PhysicalDisk" => [Row(("FriendlyName", "Disk"), ("HealthStatus", (ushort)2))],
            "Win32_Battery" => [Row(("Name", "Battery"), ("Status", "Pred Fail"))],
            "BatteryStaticData" => [Row(("DesignedCapacity", 50000u))],
            "BatteryFullChargedCapacity" => [Row(("FullChargedCapacity", 10000u))],
            var other => throw new InvalidOperationException(other)
        };
        var looks = new Looks
        {
            Hung = () => [hung], Services = () => [new("A", "A", 1), new("B", "B", 2)], Start = _ => new(2), Ask = Ask, Zones = () => [Zone(99)],
            Clock = Faster(20),
            Events = log => { var first = true; return new(() => { if (!first) return []; first = false; return log == "System" ? [Scm(7034, "C", "1") with { At = DateTime.UtcNow }] : [Crash("d.exe") with { At = DateTime.UtcNow }]; }, () => { }); }
        };
        var (all, _) = await Patrolling(looks, .05, 2000);
        AssertThat(string.Join(" ", all.Now(DateTime.UtcNow).Select(t => t.Kind).Distinct().Order())).IsEqual("Hung StuckService NotRunning ServiceFailed Crashed Device Disk Heat Battery");
    }
    static Func<DateTime> Faster(double times) { var start = DateTime.UtcNow; return () => start + (DateTime.UtcNow - start) * times; }

    [TestCase]
    public void AnEventIsReadFromItsXml()
    {
        var e = Looks.Read("<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='Service Control Manager' Guid='{1}'/><EventID Qualifiers='49152'>7034</EventID>"
            + "<TimeCreated SystemTime='2027-01-02T00:27:25.7408841Z'/></System><EventData><Data Name='param1'>Server</Data><Data Name='param2'>3</Data><Binary>00</Binary></EventData></Event>")!;
        AssertThat($"{e.Source} {e.Id} {e.At:s} {e.At.Kind} {string.Join("|", e.Data)}").IsEqual("Service Control Manager 7034 2027-01-02T00:27:25 Utc Server|3");
        AssertThat(Looks.Read("<Event/>") == null && Looks.Read("no") == null).IsTrue();
    }

    [TestCase]
    public void HowAProcessEndedCanBeAskedLater()
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c pause & exit 5") { RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        var exit = Looks.Windows.Hold(new Proc(p.Id, "cmd.exe", DateTime.UtcNow, 0, 0))!;
        AssertThat(exit.Code() == null).IsTrue();   // it still runs
        p.StandardInput.WriteLine();
        AssertThat(p.WaitForExit(20000)).IsTrue();
        AssertThat(exit.Code() == 5).IsTrue();
        exit.Close();
        AssertThat(Looks.Windows.Hold(new Proc(4, "System", DateTime.UtcNow, 0, 0))?.Code() == null).IsTrue();
    }

    // Every watch works for whoever runs this, or says why it can't. What it finds depends on the device, and nothing is fine too.
    [TestCase]
    public async Task ItLooksAtThisDevice()
    {
        var time = System.Diagnostics.Stopwatch.StartNew();
        var used = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
        var (all, log) = await Patrolling(Looks.Windows, 1, 12000);
        Console.WriteLine($"{time.Elapsed.TotalSeconds:F1} s, {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - used).TotalMilliseconds:F0} ms of processor time in this process");
        foreach (var t in all.Now(DateTime.UtcNow)) Console.WriteLine($"{t.Duty}: {t.Kind}: {t.Who}: {t.Says} Since {t.Since:s}. {t.Try}");
        foreach (var l in log) Console.WriteLine(l);
        foreach (var what in new[] { "services", "windows that don't respond", "the System event log", "the Application event log", "devices", "the health of disks" })
            AssertThat(all.Unseen.GetValueOrDefault(what, "seen")).IsEqual("seen");
        AssertThat(all.Unseen.Values.All(v => v.Length > 5)).IsTrue();
        foreach (var z in Looks.Windows.Zones()) Console.WriteLine(string.Join(", ", z.Select(v => $"{v.Key} {v.Value}")));
        AssertThat(Looks.Windows.Services().Count).IsGreater(50);
        AssertThat(Looks.Windows.Start("EventLog")!.Start).IsEqual(2);
    }
}
