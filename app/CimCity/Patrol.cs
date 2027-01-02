using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// Looks for trouble, on a thread of its own. The event logs tell it what's new. The rest it asks for, Windows itself every few seconds and WMI every few
// minutes, which is well under a tenth of the processor time that statement 51 gives to reading it. A look that fails is no trouble: it gives one line in the log (statement 17).
sealed class Patrol(Looks looks, Action<string> log)
{
    public double Pace { get; init; } = 1;   // the tests go faster
    public volatile bool Paused;             // the app is in the background. What the event logs got meanwhile comes afterwards
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(20), Later = TimeSpan.FromMinutes(10);

    int _rounds;

    sealed class Watch(string what, double every, Func<Watch, Task> look)
    {
        public readonly string What = what;
        public readonly TimeSpan Every = TimeSpan.FromSeconds(every);
        public readonly Func<Watch, Task> Look = look;
        public DateTime Next;
        public bool Never;            // Windows denied it, and would every time
        public string? Failed;        // why, the last time
    }

    // Calls found with what there is to change in what's known, on the thread it's on.
    public Task Run(Action<Action<Troubles>> found, CancellationToken stop)
    {
        var (hung, services, heat, repeats) = (new HungWatch(), new ServiceWatch(), new HeatWatch(), new Repeats());
        var feeds = new Dictionary<string, Feed>();
        var unsaid = false;
        DateTime Now() => looks.Clock();
        void Report(string what, IReadOnlyList<Trouble> all) => found(t => t.Report(what, all));

        // One read, with a limit, and what to do with what it gave.
        async Task<bool> Get<T>(Watch w, Func<CancellationToken, T> read, Action<T> use)
        {
            var (value, problem) = await Region.Get(read, Limit, stop);
            if (problem == null)
            {
                if (w.Failed != null) { w.Failed = null; log($"emergencies: {w.What} can be read again"); found(t => t.Unseen.Remove(w.What)); }
                use(value!);
                return true;
            }
            if (w.Failed != problem.Sign) log($"emergencies: {w.What} couldn't be read, so nothing is said about it: {problem.Sign} ({problem.Reason.Trim()})");
            (w.Failed, w.Never, w.Next) = (problem.Sign, problem.Mark == Mark.Fence, Now() + Later * Pace);
            var why = problem.Sign;
            found(t => t.Unseen[w.What] = why);
            return false;
        }
        Task Rows(Watch w, string ns, string query, Action<IReadOnlyList<IReadOnlyDictionary<string, object?>>> use) => Get(w, t => looks.Ask(ns, query, t), use);
        Task Each(Watch w, string ns, string query, Func<IReadOnlyDictionary<string, object?>, DateTime, Trouble?> rule) =>
            Rows(w, ns, query, rows => Report(w.What, [.. rows.Select(r => rule(r, Now())).OfType<Trouble>()]));
        // ACPI's zones and the counters' are the same ones, so heat seen by either is enough.
        Watch Zones(string what, string ns, string query, HeatWatch twice, Func<IReadOnlyDictionary<string, object?>, DateTime, Trouble?> rule) =>
            new(what, 120, w => Rows(w, ns, query, rows => Report(w.What, twice.Look(rows.Select(r => rule(r, Now()))))));
        Watch Log(string name) => new($"the {name} event log", 2, async w =>
        {
            IReadOnlyList<LogEvent> news = [];
            var read = await Get(w, _ => (feeds.TryGetValue(name, out var feed) ? feed : feeds[name] = looks.Events(name)).Next(), all => news = all);
            if (!read && feeds.Remove(name, out var broken)) broken.Close();
            foreach (var e in news.Where(e => Now() - e.At <= Rules.Recent))   // after hours in the background
            {
                repeats.Add(e);
                if (Rules.Of(e) is { } t) found(all => all.Happened(t));
            }
            if (!read) return;
            var again = repeats.Now(Now()).Where(t => t.Service == (name == "System")).ToList();
            Report(w.What, again);
        });

        const string storage = @"root\Microsoft\Windows\Storage", wmi = @"root\wmi", cimv2 = @"root\cimv2";
        Watch[] quick =
        [
            Log("System"), Log("Application"),
            new("windows that don't respond", 4, w => Get(w, _ => looks.Hung(), all => Report(w.What, hung.Look(all, Now())))),
            new("services", 10, w => Get(w, _ => { var all = looks.Services(); return (all, starts: all.Where(s => s.State == 1).ToDictionary(s => s.Name, s => looks.Start(s.Name))); },
                r =>
                {
                    if (!unsaid && (unsaid = r.starts.Values.Contains(null))) log($"emergencies: {r.starts.Values.Count(s => s == null)} services don't say how they start, so nothing is said about those that aren't running");
                    Report(w.What, services.Look(r.all, n => r.starts.GetValueOrDefault(n), Now(), looks.Up()));
                })),
        ];
        Watch[] slow =
        [
            new("devices", 300, w => Each(w, cimv2, "SELECT Name, DeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0", Rules.Device)),
            new("the health of disks", 600, w => Each(w, storage, "SELECT FriendlyName, HealthStatus, OperationalStatus FROM MSFT_PhysicalDisk", Rules.Disk)),
            new("the disks' own check (SMART)", 600, w => Each(w, wmi, "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus", Rules.Smart)),
            Zones("temperatures (ACPI)", wmi, "SELECT InstanceName, CurrentTemperature, CriticalTripPoint FROM MSAcpi_ThermalZoneTemperature", heat, Rules.Heat),
            Zones("temperatures", cimv2, "SELECT Name, HighPrecisionTemperature, ThrottleReasons, PercentPassiveLimit FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation", new(), Rules.Zone),
            new("the battery", 300, async w =>
            {
                IReadOnlyList<IReadOnlyDictionary<string, object?>> there = [];
                if (!await Get(w, t => looks.Ask(cimv2, "SELECT Name, Status, BatteryStatus FROM Win32_Battery", t), rows => there = rows)) return;
                Trouble? worn = null;
                // These two aren't on every PC that has a battery, and are missing on one without.
                if (there.Count == 1)
                {
                    var (designed, _) = await Region.Get(t => looks.Ask(wmi, "SELECT DesignedCapacity FROM BatteryStaticData", t), Limit, stop);
                    var (full, _) = await Region.Get(t => looks.Ask(wmi, "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", t), Limit, stop);
                    if (designed != null && full != null) worn = Rules.Worn(Rules.Capacity(designed, "DesignedCapacity"), Rules.Capacity(full, "FullChargedCapacity"), Now());
                }
                Report(w.What, [.. there.Select(r => Rules.Battery(r, Now())).Append(worn).OfType<Trouble>()]);
            }),
        ];
        return Task.WhenAll(Round(quick), Round(slow)).ContinueWith(t => { foreach (var f in feeds.Values) f.Close(); return t; }, TaskScheduler.Default).Unwrap();

        async Task Round(Watch[] watches)
        {
            for (var told = false; ;)
            {
                while (Paused) await Task.Delay(200, stop);
                foreach (var w in watches)
                {
                    if (w.Never || Paused || w.Next > Now()) continue;
                    w.Next = Now() + w.Every * Pace;
                    await w.Look(w);
                }
                if (!told && watches.All(w => w.Next != default)) { told = true; if (Interlocked.Increment(ref _rounds) == 2) found(t => t.Looked = true); }
                await Task.Delay(TimeSpan.FromSeconds(1) * Pace, stop);
            }
        }
    }
}
