using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

// New records of an event log since the last time it was asked.
sealed record Feed(Func<IReadOnlyList<LogEvent>> Next, Action Close);

// How the app looks for trouble. Each of these only reads, throws when it can't, and works for a standard user unless it says so. The tests replace them.
sealed record Looks
{
    public Func<IReadOnlyList<HungWindow>> Hung { get; init; } = () => [];
    public Func<IReadOnlyList<ServiceLook>> Services { get; init; } = () => [];
    public Func<string, ServiceStart?> Start { get; init; } = _ => null;
    public Func<string, Feed> Events { get; init; } = _ => new(() => [], () => { });   // of the log with this name
    public Func<string, string, CancellationToken, IReadOnlyList<IReadOnlyDictionary<string, object?>>> Ask { get; init; } = (_, _, _) => [];   // a namespace and a WMI query
    public Func<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Zones { get; init; } = () => [];   // how warm each thermal zone is
    public Func<Proc, Exit?> Hold { get; init; } = _ => null;
    public Func<TimeSpan> Up { get; init; } = () => TimeSpan.FromDays(1);
    public Func<DateTime> Clock { get; init; } = () => DateTime.UtcNow;

    public static readonly Looks Windows = new()
    {
        Hung = HungWindows, Services = ListServices, Start = StartOf, Events = Subscribe, Ask = Wmi.Ask, Zones = ThermalZones, Hold = HoldProcess, Up = () => TimeSpan.FromMilliseconds(Environment.TickCount64)
    };

    // ---------- windows that don't answer, of this user's own session ----------

    delegate bool Each(IntPtr window, IntPtr more);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr more);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr HungWindowFromGhostWindow(IntPtr ghost);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int InternalGetWindowText(IntPtr window, StringBuilder text, int size);   // it doesn't ask the window, which wouldn't answer
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int what, out int value, int size);

    static IReadOnlyList<HungWindow> HungWindows()
    {
        var all = new List<HungWindow>();
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window)) return true;
            // Windows puts a picture of a window that hangs over it, which belongs to the desktop itself.
            var name = new StringBuilder(64);
            _ = GetClassName(window, name, name.Capacity);
            if (name.ToString() == "Ghost") { if ((window = HungWindowFromGhostWindow(window)) == 0) return true; }
            else if (!IsHungAppWindow(window) || DwmGetWindowAttribute(window, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;   // one of a Store app that Windows has suspended isn't shown, and is fine
            var title = new StringBuilder(200);
            _ = InternalGetWindowText(window, title, title.Capacity);
            if (GetWindowThreadProcessId(window, out var process) != 0) all.Add(new(process, NameOf(process), title.ToString()));
            return true;
        }, 0);
        return all;
    }

    [DllImport("kernel32.dll", SetLastError = true)] static extern SafeProcessHandle OpenProcess(uint rights, bool inherit, int process);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeProcess(SafeProcessHandle process, out int code);
    [DllImport("kernel32.dll", SetLastError = true)] static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageName(SafeProcessHandle process, int how, StringBuilder name, ref int size);
    const uint Ask_ = 0x1000, Wait = 0x100000;   // the least that tells the name and the exit code. Neither can change the process

    static string NameOf(int process)
    {
        using var p = OpenProcess(Ask_, false, process);
        var (name, size) = (new StringBuilder(1024), 1024);
        return !p.IsInvalid && QueryFullProcessImageName(p, 0, name, ref size) ? Path.GetFileName(name.ToString()) : $"Process {process}";
    }

    static Exit? HoldProcess(Proc proc)
    {
        var p = OpenProcess(Ask_ | Wait, false, proc.Id);
        if (p.IsInvalid) { p.Dispose(); return null; }
        return new(() => WaitForSingleObject(p, 0) == 0 && GetExitCodeProcess(p, out var code) ? code : null, p.Dispose);
    }

    // ---------- services ----------

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManager(string? machine, string? database, uint rights);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr handle);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EnumServicesStatusEx(IntPtr manager, int level, int type, int state, IntPtr into, int size, out int needed, out int count, ref int resume, string? group);

    // All of them, in a few milliseconds, where WMI's provider takes over a hundred.
    static unsafe IReadOnlyList<ServiceLook> ListServices()
    {
        var manager = OpenSCManager(null, null, 0x0004);   // the right to list, and nothing else
        if (manager == 0) throw new Win32Exception();
        try
        {
            for (var size = 1 << 18; ; size *= 2)
            {
                var (at, resume) = (Marshal.AllocHGlobal(size), 0);
                try
                {
                    if (!EnumServicesStatusEx(manager, 0, 0x30, 3, at, size, out _, out var count, ref resume, null))
                    {
                        if (Marshal.GetLastWin32Error() == 234 && size < 1 << 26) continue;   // it doesn't fit
                        throw new Win32Exception();
                    }
                    var all = new List<ServiceLook>(count);
                    for (var n = 0; n < count; n++)
                    {
                        // ENUM_SERVICE_STATUS_PROCESS: two names, and nine numbers
                        var one = (byte*)at + n * 56;
                        var status = (int*)(one + 16);
                        all.Add(new(Marshal.PtrToStringUni(*(IntPtr*)one)!, Marshal.PtrToStringUni(*(IntPtr*)(one + 8))!, status[1], status[3], (uint)status[5], status[0]));
                    }
                    return all;
                }
                finally { Marshal.FreeHGlobal(at); }
            }
        }
        finally { CloseServiceHandle(manager); }
    }

    static ServiceStart? StartOf(string name)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{name}");
            if (key?.GetValue("Start") is not int start) return null;
            if (start != 2) return new(start);
            using var triggers = key.OpenSubKey("TriggerInfo");
            return new(start, key.GetValue("DelayedAutostart") is 1, triggers?.SubKeyCount > 0);
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }

    // ---------- heat ----------

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string? from, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref int size, out int count, IntPtr into);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);

    // What Win32_PerfFormattedData_Counters_ThermalZoneInformation says, from Windows' own counters: reading that class would start a service, the WMI
    // Performance Adapter, for two minutes each time.
    static unsafe IReadOnlyList<IReadOnlyDictionary<string, object?>> ThermalZones()
    {
        static void Check(uint status) { if (status != 0) throw new InvalidOperationException($"Windows didn't give its counters: 0x{status:X8}"); }
        Check(PdhOpenQuery(null, 0, out var query));
        try
        {
            var counters = new List<(string name, IntPtr counter)>();
            foreach (var (name, path) in new[] { ("HighPrecisionTemperature", "High Precision Temperature"), ("ThrottleReasons", "Throttle Reasons"), ("PercentPassiveLimit", "% Passive Limit") })
            {
                var status = PdhAddEnglishCounter(query, $@"\Thermal Zone Information(*)\{path}", 0, out var counter);
                if (status is 0xC0000BB8 or 0xC0000BB9) return [];   // this PC, such as a virtual one, has no such counters
                Check(status);
                counters.Add((name, counter));
            }
            var collected = PdhCollectQueryData(query);
            if (collected is 0x800007D5) return [];   // it has no zones
            Check(collected);
            var zones = new Dictionary<string, Dictionary<string, object?>>();
            foreach (var (name, counter) in counters)
            {
                var size = 0;
                if (PdhGetFormattedCounterArray(counter, 0x400, ref size, out _, 0) != 0x800007D2) continue;   // it always asks for more room first
                var at = Marshal.AllocHGlobal(size);
                try
                {
                    if (PdhGetFormattedCounterArray(counter, 0x400, ref size, out var count, at) != 0) continue;
                    for (var n = 0; n < count; n++)
                    {
                        // PDH_FMT_COUNTERVALUE_ITEM: a name, whether the value is good, and the value
                        var one = (byte*)at + n * 24;
                        var zone = Marshal.PtrToStringUni(*(IntPtr*)one)!;
                        if (*(uint*)(one + 8) > 1) continue;
                        if (!zones.TryGetValue(zone, out var row)) zones[zone] = row = new() { ["Name"] = zone };
                        row[name] = *(long*)(one + 16);
                    }
                }
                finally { Marshal.FreeHGlobal(at); }
            }
            return [.. zones.Values];
        }
        finally { _ = PdhCloseQuery(query); }
    }

    // ---------- the event logs: Windows is asked once, and keeps what's new for us ----------

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr EvtSubscribe(IntPtr session, SafeWaitHandle signal, string log, string query, IntPtr bookmark, IntPtr context, IntPtr callback, int flags);
    [DllImport("wevtapi.dll", SetLastError = true)] static extern bool EvtNext(IntPtr set, int size, [Out] IntPtr[] events, int wait, int flags, out int count);
    [DllImport("wevtapi.dll", SetLastError = true)] static extern bool EvtRender(IntPtr context, IntPtr one, int how, int size, IntPtr into, out int used, out int properties);
    [DllImport("wevtapi.dll")] static extern bool EvtClose(IntPtr handle);

    internal static string Query(string log)
    {
        static string Of(string source, params int[] ids) => $"(Provider[@Name='{source}'] and ({string.Join(" or ", ids.Select(i => $"EventID={i}"))}))";
        return $"*[System[({(log == "System" ? Of(Rules.Scm, Rules.ScmIds) : $"{Of(Rules.Error, 1000)} or {Of(Rules.Hang, 1002)} or {Of(Rules.Reporting, 1001)}")}) and TimeCreated[timediff(@SystemTime) <= {Rules.Recent.TotalMilliseconds:0}]]]";
    }

    static Feed Subscribe(string log)
    {
        var signal = new AutoResetEvent(false);
        var set = EvtSubscribe(0, signal.SafeWaitHandle, log, Query(log), 0, 0, 0, 2);   // 2: what's there already comes first
        if (set == 0) { var e = new Win32Exception(); signal.Dispose(); throw e; }
        return new(() =>
        {
            var (all, some) = (new List<LogEvent>(), new IntPtr[64]);
            while (EvtNext(set, some.Length, some, 0, 0, out var count))
                for (var n = 0; n < count; n++)
                    try { if (Read(some[n]) is { } e) all.Add(e); } finally { EvtClose(some[n]); }
            return Marshal.GetLastWin32Error() is 259 or 1460 or 4317 ? all : throw new Win32Exception();   // nothing more for now
        }, () => { EvtClose(set); signal.Dispose(); });
    }

    static LogEvent? Read(IntPtr one)
    {
        EvtRender(0, one, 1, 0, 0, out var size, out _);
        if (size == 0) return null;
        var at = Marshal.AllocHGlobal(size);
        try { return EvtRender(0, one, 1, size, at, out _, out _) ? Read(Marshal.PtrToStringUni(at)!) : null; }
        finally { Marshal.FreeHGlobal(at); }
    }

    internal static LogEvent? Read(string xml)
    {
        try
        {
            var e = XDocument.Parse(xml).Root!;
            XNamespace ns = e.Name.Namespace;
            var system = e.Element(ns + "System")!;
            return new((string)system.Element(ns + "Provider")!.Attribute("Name")!, (int)system.Element(ns + "EventID")!, ((DateTimeOffset)system.Element(ns + "TimeCreated")!.Attribute("SystemTime")!).UtcDateTime,
                [.. e.Element(ns + "EventData")?.Elements(ns + "Data").Select(d => d.Value) ?? []]);
        }
        catch (Exception x) when (x is System.Xml.XmlException or FormatException or NullReferenceException or ArgumentNullException) { return null; }   // a record that no one can read says nothing
    }
}
