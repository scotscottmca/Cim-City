using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// How many instances a class has. Null when the app never counts it. More says that counting stopped there, so there can be more. Since is when counting it began, on the Stopwatch's clock: two
// counts that say the same are equal, whenever they were made.
readonly record struct Tally(int? Count, Unreadable? Problem)
{
    public long Since { get; init; }
    public bool More { get; init; }
    public bool Equals(Tally other) => Count == other.Count && Problem == other.Problem;
    public override int GetHashCode() => HashCode.Combine(Count, Problem);
}

// Counts the classes one at a time, the ones nearest the middle of the view first, and slowly enough to stay inside the share of
// the processor that statement 51 gives to reading WMI.
sealed class Census(Reader reader, IReadOnlyList<(string ns, Building building)> all)
{
    internal static TimeSpan Limit = TimeSpan.FromSeconds(5);   // the tests change it
    internal const double Share = .02;

    // Slow to read, or with side effects: today's app leaves out the same ones (Skip in desktop/CimCity.Desktop/Program.cs).
    static readonly Regex Skipped = new(@"^(Win32_Product|CIM_DataFile|CIM_Directory|Win32_Directory|CIM_LogicalFile|Win32_ShortcutFile|Win32_CodecFile|"
        + @"Win32_NTLogEvent|Win32_ReliabilityRecords|Win32_Perf.*|SMS_StatusMessage|SMS_StatMsg.*|SMS_StatInsStr|SMS_StatAttr|__.*)$", RegexOptions.IgnoreCase);
    public static bool Skips(string name) => Skipped.IsMatch(name);

    // How long a class is left alone before it's counted again, and how near the middle of the view it has to be to go first.
    public TimeSpan Fresh { get; init; } = TimeSpan.FromSeconds(30);
    const int Near = 12;
    // The same for the class whose building the user is in.
    public TimeSpan Often { get; init; } = TimeSpan.FromSeconds(10);

    // How long to rest after a read that took this long, on this many processors.
    public static TimeSpan Rest(TimeSpan took, int processors) =>
        TimeSpan.FromMilliseconds(Math.Clamp(took.TotalMilliseconds * Math.Max(1 / (Share * processors) - 1, 0), 5, 10000));

    // Set by the window: where the user looks, and whether it's minimised or in the background, when nobody sees a building change.
    public (float x, float y) Middle { get => _middle; set { lock (_lock) _middle = value; } }
    public volatile bool Paused;
    public void Forget(Building b) => _gone[b] = true;   // its class was deleted
    readonly System.Collections.Concurrent.ConcurrentDictionary<Building, bool> _gone = [];
    public volatile Building? Watched;   // the user is in its building, so it goes before all others
    readonly object _lock = new();
    (float x, float y) _middle;

    // What could be counted, which is all that's counted again: Windows logs every read that fails. One that failed for another reason than that
    // Windows denies it is here too, and it's tried again only while the user is at its building.
    readonly List<(string ns, Building building, long last, bool counted)> _again = [];

    // What else has to be read of the device goes here, so that it's paid for out of the same share of the processor: one after every few counts.
    public readonly System.Collections.Concurrent.ConcurrentQueue<Func<CancellationToken, Task>> Errands = [];
    const int Between = 10;
    async Task Errand(CancellationToken stop)
    {
        if (!Errands.TryDequeue(out var errand)) return;
        var time = Stopwatch.StartNew();
        await errand(stop);
        await Task.Delay(Rest(time.Elapsed, Environment.ProcessorCount), stop);
    }

    // A class that came while the app was running: it's the next to be counted. From any thread.
    // Also for one that was deleted and is back.
    public void Add(string ns, Building building) { _gone.TryRemove(building, out _); _new.Enqueue((ns, building)); }
    readonly System.Collections.Concurrent.ConcurrentQueue<(string ns, Building building)> _new = [];

    async Task Newcomers(Action<Building, Tally> found, CancellationToken stop)
    {
        while (_new.TryDequeue(out var c))
        {
            _again.RemoveAll(a => a.building == c.building);
            if (Skips(c.building.Class)) found(c.building, default); else await First(c.ns, c.building, found, stop);
        }
    }

    // Calls found for every class, on the thread it's started from.
    public async Task Run(Action<Building, Tally> found, CancellationToken stop)
    {
        var left = new List<(string ns, Building building)>();
        foreach (var c in all) if (Skips(c.building.Class)) found(c.building, default); else left.Add(c);
        for (var n = 0; left.Count > 0 || !Errands.IsEmpty; n++)
        {
            while (Paused) await Task.Delay(500, stop);
            if (n % Between == 0 || left.Count == 0) { await Errand(stop); if (left.Count == 0) continue; }
            await Newcomers(found, stop);
            if (Due() is var due and >= 0) { await Recount(due, found, stop); continue; }
            var (ns, building) = Take(left);
            if (_gone.ContainsKey(building)) continue;
            await First(ns, building, found, stop);
        }
    }

    async Task First(string ns, Building building, Action<Building, Tally> found, CancellationToken stop)
    {
        var tally = await Count(ns, building, found, stop);
        if (tally.Count != null || tally.Problem is { Mark: not Mark.Fence }) _again.Add((ns, building, Stopwatch.GetTimestamp(), tally.Count != null));
    }

    // After that, goes on counting until it's stopped. Every other time it's the turn of a class that the user is looking at.
    public async Task Again(Action<Building, Tally> found, CancellationToken stop)
    {
        for (var near = true; ; near = !near)
        {
            while (Paused) await Task.Delay(500, stop);
            await Newcomers(found, stop);
            var n = Due() is var due and >= 0 ? due : near && Oldest(true) is var seen and >= 0 ? seen : Oldest(false);
            if (n < 0) { await Task.Delay(100, stop); continue; }
            await Recount(n, found, stop);
        }
    }

    async Task Recount(int n, Action<Building, Tally> found, CancellationToken stop)
    {
        var (ns, building, _, counted) = _again[n];
        counted |= (await Count(ns, building, found, stop)).Count != null;
        _again[n] = (ns, building, Stopwatch.GetTimestamp(), counted);
    }

    // The class that's watched, when it was counted long enough ago, or -1.
    int Due() => Watched is { } w && _again.FindIndex(a => a.building == w) is var n and >= 0 && Stopwatch.GetElapsedTime(_again[n].last) >= Often ? n : -1;

    // The one that was counted longest ago, or -1 when that's too recent for all of them.
    int Oldest(bool near)
    {
        var (x, y) = Middle;
        var (oldest, best) = (Stopwatch.GetTimestamp() - (long)(Fresh.TotalSeconds * Stopwatch.Frequency), -1);
        for (var n = 0; n < _again.Count; n++)
        {
            var at = _again[n].building.At;
            if (!_gone.ContainsKey(_again[n].building) && _again[n].counted && _again[n].last <= oldest && (!near || Math.Abs(at.X - x) <= Near && Math.Abs(at.Y - y) <= Near)) (oldest, best) = (_again[n].last, n);
        }
        return best;
    }

    // Counts one class, and rests. It stops at the number that gives the biggest building. The class that's watched is counted as far as the building has
    // room, because its number is compared. When that takes too long, the first count stands.
    async Task<Tally> Count(string ns, Building building, Action<Building, Tally> found, CancellationToken stop)
    {
        var (since, time) = (Stopwatch.GetTimestamp(), Stopwatch.StartNew());
        var (count, problem) = await Region.Get(t => reader.Count(ns, building.Class, Art.Top, t), Limit, stop);
        var most = Art.Top;
        if (count >= Art.Top && Watched == building && (await Region.Get(t => reader.Count(ns, building.Class, Art.Most, t), Limit, stop)).value is { } all) (count, most) = (all, Art.Most);
        stop.ThrowIfCancellationRequested();
        var rest = Rest(time.Elapsed, Environment.ProcessorCount);
        var tally = new Tally(count, problem) { Since = since, More = count >= most };
        found(building, tally);
        await Task.Delay(rest, stop);
        return tally;
    }

    (string ns, Building building) Take(List<(string ns, Building building)> left)
    {
        var (x, y) = Middle;
        int best = 0;
        var near = double.MaxValue;
        for (var n = 0; n < left.Count; n++)
        {
            double dx = left[n].building.At.X - x, dy = left[n].building.At.Y - y, d = dx * dx + dy * dy;
            if (d < near) (near, best) = (d, n);
        }
        var c = left[best];
        left[best] = left[^1];
        left.RemoveAt(left.Count - 1);
        return c;
    }
}
