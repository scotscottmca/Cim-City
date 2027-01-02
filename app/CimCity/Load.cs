using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

// What Windows counts for the whole device: the processor's time so far, idle and altogether, in any unit, and its memory now, in bytes.
readonly record struct Counters(double Idle, double Total, long Memory, long Free);

// How busy the device is: its processor since the reading before, in percent, and its memory, in bytes.
sealed record Load(double Cpu, long Memory, long Free)
{
    public double Used => Memory > 0 ? 100.0 * (Memory - Free) / Memory : 0;
}

// The one reader of processor and memory (#143), every 2 seconds on a thread of its own.
// The issue names Win32_PerfFormattedData_PerfOS_Processor and Win32_OperatingSystem. Those two are WMI's view of the same counters that these two calls of
// Windows give to a standard user. The calls take microseconds. WMI would start its provider for performance counters, and the census already takes what
// statement 51 leaves for reading WMI.
sealed class Meter(Func<Counters> read)
{
    public static readonly Func<Counters> Windows = ReadWindows;
    public static readonly TimeSpan Pace = TimeSpan.FromSeconds(2);   // statement 53
    public TimeSpan Every { get; init; } = Pace;
    public volatile bool Paused;

    // Calls found with each reading, or with why there's none. The first one is only there to compare the next with, and so is the first after the background
    // or after one that failed.
    public async Task Run(Action<Load?, string?> found, CancellationToken stop)
    {
        Counters? last = null;
        while (true)
        {
            while (Paused) { last = null; await Task.Delay(200, stop); }
            try
            {
                var now = read();
                if (last is { } before && now.Total > before.Total) found(new Load(Math.Clamp(100 * (1 - (now.Idle - before.Idle) / (now.Total - before.Total)), 0, 100), now.Memory, now.Free), null);
                last = now;
            }
            catch (Exception e) when (e is not OperationCanceledException) { last = null; found(null, e.Message); }
            await Task.Delay(Every, stop);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    struct MemoryStatus { public uint Length, Share; public long Memory, Free, PageFile, PageFileFree, Virtual, VirtualFree, Extended; }

    static Counters ReadWindows()
    {
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GetSystemTimes(out var idle, out var kernel, out var user) || !GlobalMemoryStatusEx(ref memory)) throw new Win32Exception();
        return new(idle, kernel + user, memory.Memory, memory.Free);   // the time in the kernel has the idle time in it
    }
}
