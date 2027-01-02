using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

// One process: processor time in seconds and bytes read and written, both since it started.
readonly record struct Proc(int Id, string Name, DateTime Started, double Cpu, long Io);

// Everything that runs at one moment. Since is how long ago the one before was made, or null when there's none to compare with: the first one, and the first
// after the app was in the background.
sealed record Snapshot(IReadOnlyList<Proc> All, TimeSpan? Since);

// What runs on this device, every 2 seconds: one read for all that follows from it (traffic, emergencies, building sites). It has the same processes as
// Win32_Process, asked of Windows itself, which takes a few milliseconds where WMI's provider takes a hundred.
sealed class Pulse(Func<IReadOnlyList<Proc>> read)
{
    public static readonly Func<IReadOnlyList<Proc>> Windows = ReadProcesses;
    public TimeSpan Every { get; init; } = TimeSpan.FromSeconds(2);
    public volatile bool Paused;

    // Calls found with each snapshot, on a thread of its own. One that fails is left out, and the next has none to compare with.
    public async Task Run(Action<Snapshot> found, CancellationToken stop)
    {
        DateTime? last = null;
        while (true)
        {
            while (Paused) { last = null; await Task.Delay(200, stop); }
            try
            {
                var all = read();
                var now = DateTime.UtcNow;
                found(new Snapshot(all, now - last));
                last = now;
            }
            catch (Exception e) when (e is not OperationCanceledException) { last = null; }
            await Task.Delay(Every, stop);
        }
    }

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, IntPtr into, int size, out int needed);

    // SYSTEM_PROCESS_INFORMATION, which Windows gives to a standard user for every process.
    static unsafe IReadOnlyList<Proc> ReadProcesses()
    {
        for (var size = 1 << 20; ; size *= 2)
        {
            var at = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQuerySystemInformation(5, at, size, out _);
                if (status == unchecked((int)0xC0000004) && size < 1 << 28) continue;   // it doesn't fit
                if (status != 0) throw new InvalidOperationException($"Windows didn't list its processes: 0x{status:X8}");
                var all = new List<Proc>();
                for (var p = (byte*)at; ; p += *(uint*)p)
                {
                    var (id, name) = ((int)*(long*)(p + 80), *(IntPtr*)(p + 64));
                    if (id != 0) all.Add(new Proc(id, name == 0 ? "" : Marshal.PtrToStringUni(name, *(ushort*)(p + 56) / 2), DateTime.FromFileTimeUtc(*(long*)(p + 32)), (*(long*)(p + 40) + *(long*)(p + 48)) / 1e7, *(long*)(p + 232) + *(long*)(p + 240)));
                    if (*(uint*)p == 0) return all;
                }
            }
            finally { Marshal.FreeHGlobal(at); }
        }
    }
}
