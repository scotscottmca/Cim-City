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

    public TimeSpan Fresh { get; init; } = TimeSpan.FromSeconds(30);
    public Task Again(Action<Building, Tally> found, CancellationToken stop) => Task.CompletedTask;

    // How long to rest after a read that took this long, on this many processors.
    public static TimeSpan Rest(TimeSpan took, int processors) =>
        TimeSpan.FromMilliseconds(Math.Clamp(took.TotalMilliseconds * Math.Max(1 / (Share * processors) - 1, 0), 5, 10000));

    // Set by the window: where the user looks, and whether it's minimised, when nobody sees a building change.
    public (float x, float y) Middle { get => _middle; set { lock (_lock) _middle = value; } }
    public volatile bool Paused;
    readonly object _lock = new();
    (float x, float y) _middle;

    // Calls found for every class, on the thread it's started from.
    public async Task Run(Action<Building, Tally> found, CancellationToken stop)
    {
        var left = new List<(string ns, Building building)>();
        foreach (var c in all) if (Skips(c.building.Class)) found(c.building, default); else left.Add(c);
        while (left.Count > 0)
        {
            while (Paused) await Task.Delay(500, stop);
            var (ns, building) = Take(left);
            var time = Stopwatch.StartNew();
            var (count, problem) = await Region.Get(t => reader.Count(ns, building.Class, Art.Top, t), Limit, stop);
            stop.ThrowIfCancellationRequested();
            var rest = Rest(time.Elapsed, Environment.ProcessorCount);
            found(building, new Tally(count, problem));
            await Task.Delay(rest, stop);
        }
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
