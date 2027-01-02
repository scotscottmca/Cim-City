using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// How busy the device is, as cars on the roads (statement 21). What its processes do, what they say to each other, and what's asked of WMI all end up as so many
// trips a second between the buildings that it's about. CIM City's own work is left out. No Godot here.
sealed class Activity(CityMap map, int own, int cores)
{
    const double Busiest = 2.5;       // cars a second for one flow, however busy it gets
    const double Minute = 60, Fades = 15;
    readonly Dictionary<string, Building?> _buildings = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Building, Settlement> _places = map.Settlements.SelectMany(s => s.Districts.SelectMany(d => d.Buildings).Select(b => (b, s))).ToDictionary(p => p.b, p => p.s);
    Dictionary<(int, DateTime), Proc> _before = [];
    Dictionary<string, (double cpu, double io)> _busy = [];   // by program: processor cores in use, and bytes a second
    double _programs, _services, _programsIo, _servicesIo, _providers, _came;
    Wires _wires = new(null, null, null, null);
    HashSet<Tcp>? _talked;
    double _talk, _net, _now;
    int? _pipes;
    readonly List<(Building b, double at)> _asked = [];
    readonly Dictionary<Building, double> _changed = [];

    // ---------- the sources ----------

    // What every process has done since the last time. Some of it is a service's.
    public void Take(Snapshot s)
    {
        var all = s.All.Where(p => p.Id != own).ToDictionary(p => (p.Id, p.Started));
        if (s.Since is { TotalSeconds: > .1 } since)
        {
            var seconds = since.TotalSeconds;
            _now += seconds;
            _asked.RemoveAll(a => a.at < _now - Minute);
            foreach (var b in _changed.Keys.ToList()) if ((_changed[b] *= Math.Exp(-seconds / Fades)) < .05) _changed.Remove(b);
            double programs = 0, services = 0, programsIo = 0, servicesIo = 0, providers = 0;
            var busy = new Dictionary<string, (double cpu, double io)>();
            foreach (var (key, p) in all)
            {
                // One that has just started did all of it since.
                var old = _before.GetValueOrDefault(key);
                double cpu = Math.Max(p.Cpu - old.Cpu, 0) / seconds, io = Math.Max(p.Io - old.Io, 0) / seconds;
                if (p.Name.Equals("WmiPrvSE.exe", StringComparison.OrdinalIgnoreCase)) providers += cpu;
                else if (_wires.Services?.Contains(p.Id) == true) (services, servicesIo) = (services + cpu, servicesIo + io);
                else (programs, programsIo) = (programs + cpu, programsIo + io);
                busy[p.Name] = busy.GetValueOrDefault(p.Name) is var b ? (b.cpu + cpu, b.io + io) : default;
            }
            Ease(ref _programs, programs); Ease(ref _services, services); Ease(ref _programsIo, programsIo); Ease(ref _servicesIo, servicesIo);
            // WMI's providers also work for the census, which has a share of the processor that it keeps to. What's above that is for somebody else.
            Ease(ref _providers, Math.Max(providers - Census.Share * cores, 0));
            Ease(ref _came, (all.Keys.Count(k => !_before.ContainsKey(k)) + _before.Keys.Count(k => !all.ContainsKey(k))) / seconds);
            _busy = busy;
        }
        _before = all;
    }
    static void Ease(ref double value, double now) => value = (value + now) / 2;

    // The connections, the pipes, the network and the services' processes. What can't be read is null, and then that source is just absent.
    public void Take(Wires w)
    {
        _wires = w;
        Ease(ref _net, w.Network ?? 0);
        var open = (w.Tcp ?? []).Where(t => t.Pid != own).ToHashSet();
        var made = _talked == null ? 0 : open.Count(t => !_talked.Contains(t));
        // Every pipe there is stands for a little talk between processes, and each that comes or goes for some more.
        var moved = w.Pipes is { } n && _pipes is { } was ? Math.Abs(n - was) : 0;
        Ease(ref _talk, open.Count(Here) / 2 * .01 + (w.Pipes ?? 0) * .0005 + made * .05 + moved * .05);
        (_talked, _pipes) = (w.Tcp == null ? null : open, w.Pipes);
    }
    static bool Here(Tcp t) => System.Net.IPAddress.IsLoopback(t.Far.Address) || t.Far.Address.Equals(t.Near.Address);

    // Somebody asked WMI for a class, as far as Windows logs that.
    static readonly Regex Asks = new(@"^(?:(?:Start|Poll) )?\w+::\w+ - (?<ns>[^:]+?) : (?<what>.+)$", RegexOptions.Singleline),
        From = new(@"\bfrom\s+[""']?(?<class>\w+)", RegexOptions.IgnoreCase), IsA = new(@"\bisa\s+[""']?(?<class>\w+)", RegexOptions.IgnoreCase),
        First = new(@"^\s*(?:\\\\[^:]*:)?(?<class>\w+)\s*(?:$|[.=:])");
    public void Asked(Query q)
    {
        if (q.Client == own) return;
        var (ns, what) = (q.Namespace, q.Text);
        if (ns == "" && Asks.Match(what) is { Success: true } m) (ns, what) = (m.Groups["ns"].Value, m.Groups["what"].Value);
        // In an event query it's the class in ISA that it's about, and not the event's own.
        var named = new[] { IsA, From, First }.Select(r => r.Match(what)).FirstOrDefault(m => m.Success);
        if (named != null && Find(named.Groups["class"].Value, Path(ns)) is { } b && _asked.Count < 1000) _asked.Add((b, _now));
    }
    static string Path(string ns) => ns.Replace('/', '\\').TrimStart('\\') is var path && path.StartsWith(@".\") ? path[2..] : ns.StartsWith(@"\\") && ns.IndexOf('\\', 2) is var n and > 0 ? ns[(n + 1)..] : ns;

    // The class has another number of instances than the last time it was counted.
    public void Changed(Building b, int by) => _changed[b] = Math.Min(_changed.GetValueOrDefault(b) + by, 20);

    // ---------- what it comes to ----------

    // A class's building: where the class really is, rather than one of the copies that other namespaces have.
    Building? Find(string name, string ns = @"root\cimv2")
    {
        var key = $"{ns}:{name}";
        if (_buildings.TryGetValue(key, out var b)) return b;
        return _buildings[key] = _places.Where(p => p.Key.Class.Equals(name, StringComparison.OrdinalIgnoreCase)).OrderByDescending(p => p.Value.Town.Path.Equals(ns, StringComparison.OrdinalIgnoreCase))
            .ThenBy(p => p.Value.Town.Path, StringComparer.OrdinalIgnoreCase).Select(p => p.Key).FirstOrDefault();
    }

    static double Rate(double load) => Busiest * (1 - Math.Exp(-load));

    // A flow for everything that goes on, from nothing at all to Busiest.
    public IReadOnlyList<Flow> Flows
    {
        get
        {
            var flows = new List<Flow>();
            void Add(string from, string to, double load, bool goods = false)
            {
                if (load > .005 && Find(from) is { } a && Find(to) is { } b && a != b) flows.Add(new Flow(a, b, Rate(load), goods));
            }
            // Those who come for the building itself: from a few others in its district, and always the same ones.
            void Round(Building b, double load)
            {
                var near = Neighbours(b);
                if (load > .005) foreach (var n in near) flows.Add(new Flow(n, b, Rate(load) / near.Count));
            }
            const string process = "Win32_Process", service = "Win32_Service";
            foreach (var (who, cpu, io) in new[] { (process, _programs, _programsIo), (service, _services, _servicesIo) })
            {
                Add(who, "Win32_Processor", cpu * 2);
                Add(who, "Win32_LogicalDisk", io / 15e6, true);
                Add(who, "Win32_DiskDrive", io / 30e6, true);
            }
            if (Find(process) is { } home) Round(home, _programs * 2 + _came * .3 + _talk / 2);
            var far = (_wires.Tcp ?? []).Where(t => t.Pid != own && !Here(t)).ToList();
            var ofServices = far.Count == 0 ? 0 : far.Count(t => _wires.Services?.Contains(t.Pid) == true) / (double)far.Count;
            Add(process, "Win32_NetworkAdapter", _net / 5e6 * (1 - ofServices));
            Add(service, "Win32_NetworkAdapter", _net / 5e6 * ofServices);
            Add(process, service, _talk / 2);
            Add(process, "MSFT_NetTCPConnection", far.Count * .002);
            Add(process, "Msft_Providers", _providers);
            foreach (var g in _asked.GroupBy(a => a.b))
                if (Find(process) is { } p && p != g.Key) flows.Add(new Flow(p, g.Key, Rate(g.Count() / 20.0)));
                else Round(g.Key, g.Count() / 20.0);
            foreach (var (b, n) in _changed) Round(b, n / 20);
            return flows;
        }
    }

    readonly Dictionary<Building, List<Building>> _neighbours = [];
    List<Building> Neighbours(Building b)
    {
        if (_neighbours.TryGetValue(b, out var near)) return near;
        int Far(Building o) => Math.Abs(o.At.X - b.At.X) + Math.Abs(o.At.Y - b.At.Y);
        return _neighbours[b] = [.. _places[b].Districts.SelectMany(d => d.Buildings).Where(o => Far(o) is >= 5 and <= 14).OrderBy(o => Dice.Seed(4, o.Class)).Take(6)];
    }

    // Why there's so much traffic at a building, for its sign, or null where there isn't.
    public string? Why(Building b)
    {
        var why = new List<string>();
        bool Is(string name) => b == Find(name);
        if (Is("Win32_Process") && _busy.Count > 0)
        {
            var (name, (cpu, io)) = _busy.MaxBy(p => p.Value.cpu + p.Value.io / 30e6);
            if (cpu >= .1 || io >= 1e6) why.Add($"{name} {string.Join(", ", new[] { cpu >= .01 ? Cores(cpu) : null, io >= 1e5 ? Bytes(io) : null }.OfType<string>())}");
        }
        if (Is("Win32_Service") && (_services >= .1 || _servicesIo >= 1e6)) why.Add($"services {Cores(_services)}, {Bytes(_servicesIo)}");
        if (Is("Win32_Processor") && _programs + _services >= .1) why.Add(Cores(_programs + _services));
        if ((Is("Win32_LogicalDisk") || Is("Win32_DiskDrive")) && _programsIo + _servicesIo >= 1e6) why.Add($"programs read and write {Bytes(_programsIo + _servicesIo)}");
        if (Is("Win32_NetworkAdapter") && _net >= 1e5) why.Add($"{Bytes(_net)} over the network");
        if (Is("Msft_Providers") && _providers >= .1) why.Add($"WMI's providers {Cores(_providers)}");
        if (_asked.Count(a => a.b == b) is var times and > 0) why.Add($"in WMI's log {(times == 1 ? "once" : $"{times} times")} in the last minute");
        return why.Count == 0 ? null : "Busy: " + string.Join(". ", why);
    }
    static string Cores(double cpu) => cpu < 1.95 ? FormattableString.Invariant($"{cpu * 100:F0}% of a core") : FormattableString.Invariant($"{cpu:F1} cores");
    static string Bytes(double b) => b >= 1e7 ? FormattableString.Invariant($"{b / 1e6:F0} MB/s") : FormattableString.Invariant($"{b / 1e6:F1} MB/s");
}
