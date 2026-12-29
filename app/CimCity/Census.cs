using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// How many instances a class has, up to Art.Top. Null when the app never counts it.
readonly record struct Tally(int? Count, Unreadable? Problem);

// Counts the classes one at a time, the ones nearest the middle of the view first, and slowly enough to stay inside the share of
// the processor that statement 51 gives to reading WMI.
sealed class Census(Reader reader, IReadOnlyList<(string ns, Building building)> all)
{
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    const double Share = .02;

    // Slow to read, or with side effects: today's app leaves out the same ones (Skip in desktop/CimCity.Desktop/Program.cs).
    static readonly Regex Skipped = new(@"^(Win32_Product|CIM_DataFile|CIM_Directory|Win32_Directory|CIM_LogicalFile|Win32_ShortcutFile|Win32_CodecFile|"
        + @"Win32_NTLogEvent|Win32_ReliabilityRecords|Win32_Perf.*|SMS_StatusMessage|SMS_StatMsg.*|SMS_StatInsStr|SMS_StatAttr|__.*)$", RegexOptions.IgnoreCase);
    public static bool Skips(string name) => Skipped.IsMatch(name);

    // How long a class is left alone before it's counted again, and how near the middle of the view it has to be to go first.
    public TimeSpan Fresh { get; init; } = TimeSpan.FromSeconds(30);
    const int Near = 12;

    // How long to rest after a read that took this long, on this many processors.
    public static TimeSpan Rest(TimeSpan took, int processors) =>
        TimeSpan.FromMilliseconds(Math.Clamp(took.TotalMilliseconds * Math.Max(1 / (Share * processors) - 1, 0), 5, 10000));

    // Set by the window: where the user looks, and whether it's minimised, when nobody sees a building change.
    public (float x, float y) Middle { get => _middle; set { lock (_lock) _middle = value; } }
    public volatile bool Paused;
    readonly object _lock = new();
    (float x, float y) _middle;

    // What's worth counting again: not what's closed to this user, or never counted.
    readonly List<(string ns, Building building, long last)> _again = [];

    // Calls found for every class, on the thread it's started from.
    public async Task Run(Action<Building, Tally> found, CancellationToken stop)
    {
        var left = new List<(string ns, Building building)>();
        foreach (var c in all) if (Skips(c.building.Class)) found(c.building, default); else left.Add(c);
        while (left.Count > 0)
        {
            while (Paused) await Task.Delay(500, stop);
            var (ns, building) = Take(left);
            if (await Count(ns, building, found, stop)) _again.Add((ns, building, Stopwatch.GetTimestamp()));
        }
    }

    // After that, goes on counting until it's stopped. Every other time it's the turn of a class that the user is looking at.
    public async Task Again(Action<Building, Tally> found, CancellationToken stop)
    {
        for (var near = true; ; near = !near)
        {
            while (Paused) await Task.Delay(500, stop);
            var n = near && Oldest(true) is var seen and >= 0 ? seen : Oldest(false);
            if (n < 0) { await Task.Delay(100, stop); continue; }
            var (ns, building, _) = _again[n];
            await Count(ns, building, found, stop);
            _again[n] = (ns, building, Stopwatch.GetTimestamp());
        }
    }

    // The one that was counted longest ago, or -1 when that's too recent for all of them.
    int Oldest(bool near)
    {
        var (x, y) = Middle;
        var (oldest, best) = (Stopwatch.GetTimestamp() - (long)(Fresh.TotalSeconds * Stopwatch.Frequency), -1);
        for (var n = 0; n < _again.Count; n++)
        {
            var at = _again[n].building.At;
            if (_again[n].last <= oldest && (!near || Math.Abs(at.X - x) <= Near && Math.Abs(at.Y - y) <= Near)) (oldest, best) = (_again[n].last, n);
        }
        return best;
    }

    // Counts one class, and rests. Whether it's worth counting again.
    async Task<bool> Count(string ns, Building building, Action<Building, Tally> found, CancellationToken stop)
    {
        var time = Stopwatch.StartNew();
        var (count, problem) = await Region.Get(t => reader.Count(ns, building.Class, Art.Top, t), Limit, stop);
        stop.ThrowIfCancellationRequested();
        var rest = Rest(time.Elapsed, Environment.ProcessorCount);
        found(building, new Tally(count, problem));
        await Task.Delay(rest, stop);
        return count != null || problem?.Mark == Mark.Roadworks;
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
