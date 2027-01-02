using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

// What the emergency services come for (statements 24 to 27).
enum Ill { Hung, StuckService, NotRunning, ServiceFailed, Crashed, KeepsRestarting, Device, Disk, Heat, Battery }

// One thing that's wrong with the device: who has it, what it is, and what the user could do about it. CIM City itself never does anything about it
// (statement 28). Past is for what happened at Since and is over, such as a crash. The others last for as long as they're reported.
sealed record Trouble(Ill Kind, string Who, string Says, string Try, DateTime Since, bool Past = false)
{
    public Duty Duty => Kind switch { Ill.Hung or Ill.StuckService => Duty.Police, >= Ill.Device => Duty.Fire, _ => Duty.Hospital };

    public string Title => Kind switch
    {
        Ill.Hung => "Not responding", Ill.StuckService => "Stuck service", Ill.NotRunning => "Service isn't running", Ill.ServiceFailed => "Service failed", Ill.Crashed => "Crashed",
        Ill.KeepsRestarting => "Keeps failing and restarting", Ill.Device => "Device problem", Ill.Disk => "Disk in bad health", Ill.Heat => "Too hot", _ => "Battery problem"
    };

    // The classes it can be about. The first that the city has gets the visit.
    public string[] Classes => Kind switch
    {
        Ill.StuckService or Ill.NotRunning or Ill.ServiceFailed => ["Win32_Service", "Win32_BaseService", "CIM_Service", CityMap.Computer],
        Ill.Device => ["Win32_PnPEntity", "CIM_LogicalDevice", CityMap.Computer],
        Ill.Disk => ["Win32_DiskDrive", "MSFT_PhysicalDisk", "MSFT_Disk", CityMap.Computer],
        Ill.Heat => ["MSAcpi_ThermalZoneTemperature", "Win32_TemperatureProbe", "Win32_PerfFormattedData_Counters_ThermalZoneInformation", "Win32_Processor", CityMap.Computer],
        Ill.Battery => ["Win32_Battery", "BatteryStatus", "Win32_PortableBattery", CityMap.Computer],
        _ when Service => ["Win32_Service", "Win32_BaseService", "CIM_Service", CityMap.Computer],
        _ => ["Win32_Process", "CIM_Process", CityMap.Computer]
    };
    public bool Service { get; init; }   // for what keeps restarting: a service, and not a program

    public (Ill, string, bool) Key => (Kind, Who, Service);
}

// A window that doesn't answer, as Windows itself says, and the program it's from.
sealed record HungWindow(int Process, string Program, string Title);

// A service as the Service Control Manager has it. State is 1 stopped, 2 starting, 3 stopping, 4 running. Check goes up while it's getting somewhere.
sealed record ServiceLook(string Name, string Display, int State, int Exit = 0, uint Check = 0, int Type = 0x10);

// How it should start: 2 is automatically.
sealed record ServiceStart(int Start, bool Delayed = false, bool Triggered = false);

// One record of an event log, with the values it has in its own order.
sealed record LogEvent(string Source, int Id, DateTime At, IReadOnlyList<string> Data);

// What's wrong, from what was read. Everything here is a rule and reads nothing, and a read that fails never gets this far (statement 17). No Godot here.
static class Rules
{
    public static readonly TimeSpan Recent = TimeSpan.FromHours(1);   // how long something that happened stays current

    // The app itself, and WMI's own host: when that fails, the app's own read may be what it failed on.
    static readonly string[] Ours = [System.IO.Path.GetFileName(Environment.ProcessPath ?? "CimCity.exe"), "CimCity.exe", "WmiPrvSE.exe"];
    public static bool IsOurs(string program) => Ours.Contains(program, StringComparer.OrdinalIgnoreCase);

    // ---------- the event logs ----------

    public const string Scm = "Service Control Manager", Error = "Application Error", Hang = "Application Hang", Reporting = "Windows Error Reporting";
    public static readonly int[] ScmIds = [7000, 7001, 7009, 7011, 7022, 7023, 7024, 7031, 7034, 7038];

    public static Trouble? Of(LogEvent e)
    {
        string At(int n) => n < e.Data.Count ? e.Data[n].Trim() : "";
        Trouble? Past(Ill kind, string who, string says, string tip) => who == "" ? null : new(kind, who, says, tip, e.At, true);
        const string look = "Look it up in Event Viewer, under Windows Logs, System. Then start it in Services.";
        Trouble? Service(int who, string says) => Past(Ill.ServiceFailed, At(who), says, look);
        Trouble? Program(Ill kind, string who, string says, string tip) => IsOurs(who) ? null : Past(kind, who, says, tip);
        const string repair = "Start it again. If it goes on, update, repair or reinstall it, or ask its maker, with what Event Viewer says under Windows Logs, Application.";
        switch (e.Source)
        {
            case Scm:
                return e.Id switch
                {
                    7000 => Service(0, $"It failed to start{Why(At(1))}"),
                    7001 => Service(0, $"It couldn't start, because it needs {(At(1) == "" ? "another service" : At(1))}, which failed to start{Why(At(2))}"),
                    7009 => Service(1, "It didn't answer in time when Windows started it."),
                    7011 => Service(1, "It didn't answer in time when Windows asked it something."),
                    7022 => Service(0, "It hung while it was starting."),
                    7023 => Service(0, $"It ended with an error{Why(At(1))}"),
                    7024 => Service(0, $"It ended with an error of its own{(At(1) == "" ? "" : $" ({At(1).TrimStart('%')})")}."),
                    7031 or 7034 => Service(0, "It stopped unexpectedly."),
                    7038 => Service(0, $"It couldn't sign in as {(At(1) == "" ? "its account" : At(1))}{Why(At(2))}") is { } t ? t with { Try = "Check the account and its password in Services, on the service's Log On tab." } : null,
                    _ => null
                };
            case Error when e.Id == 1000:
                return Program(Ill.Crashed, At(0), $"It crashed{(At(3) == "" ? "" : $" in {At(3)}")}{(At(6) == "" ? "" : $", with code 0x{At(6).ToUpperInvariant()}")}.", repair);
            case Hang when e.Id == 1002:
                return Program(Ill.Hung, At(0), "It stopped responding and was closed.", repair);
            case Reporting when e.Id == 1001:
                // Windows reports much more here, such as updates that failed.
                var what = At(2);
                return what.Contains("Hang", StringComparison.OrdinalIgnoreCase) ? Program(Ill.Hung, At(5), "It stopped responding and was closed.", repair)
                    : Crashes.Any(c => what.StartsWith(c, StringComparison.OrdinalIgnoreCase)) ? Program(Ill.Crashed, At(5), $"It crashed. Windows reported it as {what}.", repair) : null;
            default: return null;
        }
    }
    static readonly string[] Crashes = ["APPCRASH", "MoAppCrash", "BEX", "MoBEX", "CLR", "InPageError"];

    // "%%1053" is the number of one of Windows' own messages.
    static string Why(string code) => code == "" ? "." : int.TryParse(code.TrimStart('%'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? $": {Message(n)}" : $": {code.TrimStart('%')}.";
    static string Message(int code) => $"{new Win32Exception(code).Message.TrimEnd('.')} ({code}).";

    // ---------- hardware. Each row is one instance, and a value that isn't there says nothing ----------

    static long? Number(IReadOnlyDictionary<string, object?> row, string name)
    {
        var value = row.GetValueOrDefault(name);
        if (value is Array { Length: > 0 } many) value = many.GetValue(0);
        return value is sbyte or byte or short or ushort or int or uint or long or ulong ? (long)Convert.ToDecimal(value) : null;
    }
    static string Text(IReadOnlyDictionary<string, object?> row, string name) => (row.GetValueOrDefault(name) as string)?.Trim() ?? "";
    static string Named(string name, string or) => name == "" ? or : name;

    public static Trouble? Device(IReadOnlyDictionary<string, object?> row, DateTime now)
    {
        if (Number(row, "ConfigManagerErrorCode") is not { } code || code == 0) return null;
        return new(Ill.Device, Named(Text(row, "Name"), Named(Text(row, "DeviceID"), "A device with no name")), $"{Problem((int)code)} (code {code}).", code switch
        {
            22 => "If that isn't on purpose, switch it on again in Device Manager.",
            14 or 38 or 42 or 46 or 54 => "Restart this PC.",
            47 => "Unplug it, or plug it in again to use it.",
            1 or 3 or 18 or 28 or 31 or 37 or 39 or 40 or 48 or 52 => "Get its driver from the maker of the PC or the device, or through Windows Update. Device Manager shows which one it is.",
            _ => "Look at it in Device Manager. Updating its driver, or unplugging it and plugging it in again, often helps."
        }, now);
    }

    // Microsoft's own list of what Device Manager's codes mean, in short.
    static string Problem(int code) => code switch
    {
        1 => "It isn't set up properly", 3 => "Its driver may be damaged, or the PC is short of memory", 10 => "It can't start", 12 => "It can't get the resources it needs",
        14 => "It works only after a restart", 18 => "Its driver has to be installed again", 19 => "Its settings in the registry are damaged", 21 => "Windows is removing it",
        22 => "It's switched off in Device Manager", 24 => "It isn't there, or it doesn't work properly", 28 => "It has no driver", 29 => "The PC's firmware has switched it off",
        31 => "Windows can't load its driver", 32 => "Its driver is switched off", 33 or 34 or 35 or 36 => "Windows can't tell which resources it needs", 37 => "Its driver failed to start",
        38 => "An old copy of its driver is still in memory", 39 => "Its driver is missing or damaged", 40 => "Its driver's settings in the registry are wrong", 41 => "Its driver works, but Windows can't find the device",
        42 => "There's another one like it already", 43 => "It reported a problem, so Windows stopped it", 44 => "A program or service has shut it down", 45 => "It isn't connected",
        46 => "Windows is shutting down", 47 => "It's ready to be unplugged", 48 => "Windows blocks its driver, because of known problems", 49 => "The registry is too full for it",
        51 => "It's waiting for another device", 52 => "Its driver has no valid signature", 53 => "A debugger uses it", 54 => "It failed, and it's being reset",
        _ => "Windows reports a problem with it"
    };

    const string Backup = "Make a backup of what's on it now, and then replace it.";

    // MSFT_PhysicalDisk, which a standard user may read: 1 is warning, 2 is unhealthy, and 5 is not known. Of its states, 5 is that it will fail soon.
    public static Trouble? Disk(IReadOnlyDictionary<string, object?> row, DateTime now)
    {
        var health = Number(row, "HealthStatus");
        var fails = row.GetValueOrDefault("OperationalStatus") is ushort[] states && states.Contains((ushort)5);
        return health is not (1 or 2) && !fails ? null
            : new(Ill.Disk, Named(Text(row, "FriendlyName"), "A disk"), fails ? "It says that it will fail soon." : health == 2 ? "Windows calls it unhealthy." : "Windows gives a warning about its health.", Backup, now);
    }

    // MSStorageDriver_FailurePredictStatus: the disk's own SMART. It takes administrator's rights.
    public static Trouble? Smart(IReadOnlyDictionary<string, object?> row, DateTime now) =>
        row.GetValueOrDefault("PredictFailure") is not true ? null : new(Ill.Disk, Named(Text(row, "InstanceName"), "A disk"), "Its own check (SMART) says that it will fail soon.", Backup, now);

    const string Cool = "Check that the fans turn and that the vents are free of dust, and close what keeps the processor busy.";
    const long Hot = 95;   // degrees, for a zone that doesn't tell its own limit

    // MSAcpi_ThermalZoneTemperature, in tenths of a kelvin. It takes administrator's rights.
    public static Trouble? Heat(IReadOnlyDictionary<string, object?> row, DateTime now)
    {
        if (Celsius(Number(row, "CurrentTemperature")) is not { } t) return null;
        var limit = Celsius(Number(row, "CriticalTripPoint")) is { } critical and > 40 ? critical - 5 : Hot;
        return t < limit ? null : new(Ill.Heat, Named(Text(row, "InstanceName"), "A thermal zone"), $"It's {t:0} °C.", Cool, now);
    }

    // The same zones as Windows' performance counters, which a standard user may read. Bit 1 of the reasons is that heat is what slows it down.
    public static Trouble? Zone(IReadOnlyDictionary<string, object?> row, DateTime now)
    {
        var t = Celsius(Number(row, "HighPrecisionTemperature"));
        var slowed = (Number(row, "ThrottleReasons") & 1) == 1 && Number(row, "PercentPassiveLimit") < 100;
        return !(t >= Hot) && !slowed ? null
            : new(Ill.Heat, Named(Text(row, "Name"), "A thermal zone"), $"{(t is { } d ? $"It's {d:0} °C" : "It's hot")}{(slowed ? ", so Windows slows the PC down" : "")}.", Cool, now);
    }

    // Many a PC reports something that can't be: no temperature at all, or hotter than any chip survives.
    static double? Celsius(long? tenths) => tenths / 10.0 - 273.15 is { } t and > -40 and < 150 ? t : null;

    public static Trouble? Battery(IReadOnlyDictionary<string, object?> row, DateTime now)
    {
        var (who, state) = (Named(Text(row, "Name"), "The battery"), Text(row, "Status"));
        if (state is "Error" or "Degraded" or "Pred Fail" or "NonRecover") return new(Ill.Battery, who, $"Windows gives its state as {state}.", "Have it checked, and replaced if need be.", now);
        return Number(row, "BatteryStatus") != 5 ? null : new(Ill.Battery, who, "It's almost empty.", "Plug this PC in.", now);
    }

    // What it can still hold, of what it was made for. Under half of that, makers call it worn out.
    public static Trouble? Worn(long? designed, long? full, DateTime now) => designed is not > 0 || full is not > 0 || full * 2 >= designed ? null
        : new(Ill.Battery, "The battery", $"It's worn: it holds {100 * full / designed}% of what it did when it was new.", "Have it replaced when it no longer lasts as long as you need.", now);
    public static long? Capacity(IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, string name) => rows.Count == 1 ? Number(rows[0], name) : null;   // with more than one, nobody knows which is which
}

// Windows that don't answer, seen on two looks one after the other: many a program is busy for a moment.
sealed class HungWatch
{
    Dictionary<int, DateTime> _before = [];

    public IReadOnlyList<Trouble> Look(IReadOnlyList<HungWindow> windows, DateTime now)
    {
        var hung = windows.GroupBy(w => w.Process).Select(g => g.First()).Where(w => !Rules.IsOurs(w.Program)).ToList();
        var all = hung.Where(w => _before.ContainsKey(w.Process)).Select(w => new Trouble(Ill.Hung, w.Program, $"Its window {(w.Title == "" ? "" : $"\"{w.Title}\" ")}doesn't respond.",
            "Wait a minute, because it may be busy. After that, save your work elsewhere and end it in Task Manager.", _before[w.Process])).GroupBy(t => t.Key).Select(g => g.First()).ToList();
        _before = hung.ToDictionary(w => w.Process, w => _before.GetValueOrDefault(w.Process, now));
        return all;
    }
}

// Services that stay in "starting" or "stopping", and automatic ones that aren't running.
sealed class ServiceWatch
{
    public static readonly TimeSpan Stuck = TimeSpan.FromSeconds(10);
    static readonly TimeSpan Gap = TimeSpan.FromMinutes(1);   // between two looks: after that, nobody knows what happened meanwhile

    sealed record Seen(int State, uint Check, DateTime Since, bool Told = false);
    Dictionary<string, Seen> _before = new(StringComparer.OrdinalIgnoreCase);
    DateTime _last;

    // start says how a service should start, or null when that can't be read: then nothing is said about it. up is how long ago Windows started.
    public IReadOnlyList<Trouble> Look(IReadOnlyList<ServiceLook> services, Func<string, ServiceStart?> start, DateTime now, TimeSpan up)
    {
        var (all, seen, gone) = (new List<Trouble>(), new Dictionary<string, Seen>(StringComparer.OrdinalIgnoreCase), now - _last > Gap);
        foreach (var s in services)
        {
            if (s.State is not (1 or 2 or 3) || (s.Type & 0xC0) == 0x40) continue;   // the last is only what Windows makes each user's own service from
            if (s.State == 1 && !ShouldRun(s, start(s.Name), up)) continue;
            var before = _before.GetValueOrDefault(s.Name);
            var same = before != null && before.State == s.State && before.Check == s.Check && (!gone || before.Told);
            var now_ = same ? before! : new Seen(s.State, s.Check, now);
            if (same && (s.State == 1 || now - now_.Since > Stuck))
            {
                now_ = now_ with { Told = true };
                all.Add(s.State == 1 ? new(Ill.NotRunning, s.Display, $"It's set to start automatically, but it isn't running{Left(s.Exit)}",
                        "Start it in Services if you need it. If it stops again, Event Viewer says why, under Windows Logs, System.", now_.Since)
                    : new(Ill.StuckService, s.Display, $"It has been {(s.State == 2 ? "starting" : "stopping")} for longer than {Stuck.TotalSeconds:0} seconds.",
                        "Give it a few minutes. If it stays like this, restart this PC.", now_.Since));
            }
            seen[s.Name] = now_;
        }
        (_before, _last) = (seen, now);
        return all;
    }

    // Not one that waits for something to start it, and not before Windows had the time for it. Updaters and the like start late, do their work and end
    // without an error: nothing is wrong with those.
    static bool ShouldRun(ServiceLook s, ServiceStart? start, TimeSpan up) =>
        start is { Start: 2, Triggered: false } && up > TimeSpan.FromMinutes(start.Delayed ? 10 : 3) && !(start.Delayed && s.Exit == 0);

    static string Left(int exit) => exit switch { 0 => ".", 1077 => ". Nothing has started it since Windows did.", _ => $". It ended with an error: {new Win32Exception(exit).Message.TrimEnd('.')} ({exit})." };
}

// What's hot on two looks one after the other.
sealed class HeatWatch
{
    Dictionary<string, DateTime> _before = [];
    public IReadOnlyList<Trouble> Look(IEnumerable<Trouble?> hot)
    {
        var all = hot.OfType<Trouble>().GroupBy(t => t.Who).Select(g => g.First()).ToList();
        var twice = all.Where(t => _before.ContainsKey(t.Who)).Select(t => t with { Since = _before[t.Who] }).ToList();
        _before = all.ToDictionary(t => t.Who, t => _before.GetValueOrDefault(t.Who, t.Since));
        return twice;
    }
}

// Programs and services that the event logs say have failed again and again within an hour.
sealed class Repeats
{
    public const int Several = 3;
    readonly Dictionary<(string who, bool service), List<DateTime>> _all = [];

    public void Add(LogEvent e)
    {
        // Each failure once: most have a second record, by Windows Error Reporting.
        if (e is not ({ Source: Rules.Scm, Id: 7031 or 7034 } or { Source: Rules.Error, Id: 1000 }) || Rules.Of(e) is not { } t) return;
        var key = (t.Who, e.Source == Rules.Scm);
        if (!_all.TryGetValue(key, out var times)) _all[key] = times = [];
        times.Add(e.At);
    }

    public IReadOnlyList<Trouble> Now(DateTime now)
    {
        foreach (var (key, times) in _all.ToList()) { times.RemoveAll(t => now - t > Rules.Recent); if (times.Count == 0) _all.Remove(key); }
        return [.. _all.Where(a => a.Value.Count >= Several).Select(a => Of(a.Key.who, a.Key.service, $"It failed {a.Value.Count} times in the last hour.", a.Value.Min()))];
    }

    internal static Trouble Of(string who, bool service, string says, DateTime since) => new(Ill.KeepsRestarting, who, says, service
        ? "Event Viewer says why, under Windows Logs, System and Application. Until it's mended, its start type in Services can be set to Manual."
        : "Update, repair or reinstall it. What starts it again may be another program, a service or a scheduled task.", since) { Service = service };
}

// How a process ended, once it has: null while it runs, and when Windows doesn't say.
sealed record Exit(Func<int?> Code, Action Close);

// Programs that end badly and are started again, several times within minutes, from what runs every 2 seconds. Tools such as git or conhost come and go all the
// time too, so how each one ended is what counts. hold keeps a process so that it can be asked that later, or gives null where Windows doesn't allow it.
sealed class RestartWatch(Func<Proc, Exit?> hold)
{
    static readonly TimeSpan Within = TimeSpan.FromMinutes(10), Over = TimeSpan.FromMinutes(5), Tool = TimeSpan.FromSeconds(3);
    const int Most = 32;   // held at once

    Dictionary<(int, DateTime), Proc> _before = [];
    readonly Dictionary<(int, DateTime), Exit?> _held = [];
    readonly Dictionary<string, DateTime> _ended = new(StringComparer.OrdinalIgnoreCase);          // the programs that ended lately: only those are held
    readonly Dictionary<string, List<DateTime>> _failed = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Trouble> Look(Snapshot s, DateTime now)
    {
        var all = new Dictionary<(int, DateTime), Proc>();
        foreach (var p in s.All) all[(p.Id, p.Started)] = p;
        if (s.Since == null) Drop();   // nobody knows what ended meanwhile
        else
            foreach (var (key, p) in _before)
            {
                if (all.ContainsKey(key) || p.Name == "" || Rules.IsOurs(p.Name)) continue;
                _ended[p.Name] = now;
                if (!_held.Remove(key, out var exit) || exit == null) continue;
                if (exit.Code() is { } code && Badly(code, now - p.Started))
                {
                    if (!_failed.TryGetValue(p.Name, out var times)) _failed[p.Name] = times = [];
                    times.Add(now);
                }
                exit.Close();
            }
        _before = all;
        foreach (var (name, at) in _ended.ToList()) if (now - at > Within) _ended.Remove(name);
        foreach (var (key, p) in all) if (_held.Count < Most && _ended.ContainsKey(p.Name) && !_held.ContainsKey(key)) _held[key] = hold(p);
        foreach (var (name, times) in _failed.ToList()) { times.RemoveAll(t => now - t > Within); if (times.Count == 0) _failed.Remove(name); }
        return [.. _failed.Where(f => f.Value.Count >= Repeats.Several && now - f.Value[^1] < Over)
            .Select(f => Repeats.Of(f.Key, false, $"It ended with an error {f.Value.Count} times within {Within.TotalMinutes:0} minutes, and was started again.", f.Value[0]))];
    }

    // A crash has a code from Windows or .NET. A small number is an error too, but many tools answer with one, and those take no time. Ctrl+C, and being ended by
    // another program, are no errors.
    static bool Badly(int code, TimeSpan ran) => code < 0 ? code is not (-1 or unchecked((int)0xC000013A)) : code is > 0 and < 0x40000000 && ran > Tool;

    public void Drop()
    {
        foreach (var e in _held.Values) e?.Close();
        _held.Clear();
    }
}

// All that's wrong right now, whoever found it.
sealed class Troubles
{
    readonly Dictionary<string, IReadOnlyList<Trouble>> _lasting = [];
    readonly Dictionary<(Ill, string, bool), Trouble> _past = [];

    // What couldn't be looked at, and why. It's never a trouble itself.
    public SortedDictionary<string, string> Unseen { get; } = new(StringComparer.Ordinal);
    public bool Looked { get; set; }   // everywhere, at least once

    // All that one watch has found. It replaces what the same watch found before. Since is when it was first found.
    public void Report(string watch, IReadOnlyList<Trouble> found)
    {
        var before = _lasting.GetValueOrDefault(watch, []).ToDictionary(t => t.Key, t => t.Since);
        _lasting[watch] = [.. found.GroupBy(t => t.Key).Select(g => g.First()).Select(t => before.TryGetValue(t.Key, out var since) ? t with { Since = since } : t)];
    }

    // One failure can have several records within a minute: the first stands.
    public void Happened(Trouble t)
    {
        if (!_past.TryGetValue(t.Key, out var old) || t.Since - old.Since > TimeSpan.FromMinutes(1)) _past[t.Key] = t;
    }

    public IReadOnlyList<Trouble> Now(DateTime now)
    {
        foreach (var (key, t) in _past.ToList()) if (now - t.Since > Rules.Recent) _past.Remove(key);
        return [.. _lasting.Values.SelectMany(l => l).Concat(_past.Values).GroupBy(t => t.Key).Select(g => g.First()).OrderBy(t => t.Duty switch { Duty.Police => 0, Duty.Hospital => 1, _ => 2 }).ThenByDescending(t => t.Since).ThenBy(t => t.Who, StringComparer.OrdinalIgnoreCase)];
    }
}
