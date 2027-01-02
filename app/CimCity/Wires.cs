using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

// One TCP connection that's open, and whose it is.
readonly record struct Tcp(int Pid, IPEndPoint Near, IPEndPoint Far);

// What goes on between processes at one moment: the connections, how many pipes there are, the bytes a second over the network, and the processes of services.
// Null is what couldn't be read.
sealed record Wires(IReadOnlyList<Tcp>? Tcp, int? Pipes, double? Network, IReadOnlySet<int>? Services);

// Somebody asked WMI for something: what Windows logged about it, and the process that asked. The namespace is empty when it's in the text.
readonly record struct Query(int Client, string Namespace, string Text);

// Reads those, all of it as a standard user may. It opens no pipe and changes nothing.
static class Wiring
{
    static readonly TimeSpan Every = TimeSpan.FromSeconds(4);

    // Replaced by the tests. Each gives one source.
    public sealed record Sources(Func<IReadOnlyList<Tcp>> Tcp, Func<int> Pipes, Func<long> Network, Func<IReadOnlySet<int>> Services, Func<Action<Query>, IDisposable> Queries);
    public static readonly Sources Windows = new(ReadTcp, () => Directory.EnumerateFileSystemEntries(@"\\.\pipe\").Count(), ReadNetwork, ReadServices, q => new WmiLog(q));

    // Calls found every few seconds, and asked for each query, on threads of their own. A source that can't be read is left alone from then on, with a line in the log.
    public static async Task Run(Sources from, Func<bool> paused, Action<Wires> found, Action<Query> asked, Action<string> log, CancellationToken stop)
    {
        var failed = new HashSet<string>();
        T? Try<T>(string what, Func<T> read) where T : class
        {
            if (failed.Contains(what)) return null;
            try { return read(); }
            catch (Exception e) { failed.Add(what); log($"traffic goes on without {what}: {e.Message}"); return null; }
        }
        IDisposable? queries = null;
        (long bytes, long at)? last = null;
        try
        {
            while (true)
            {
                if (paused())
                {
                    queries?.Dispose();
                    (queries, last) = (null, null);
                    await Task.Delay(300, stop);
                    continue;
                }
                queries ??= Try("WMI's log", () => from.Queries(asked));
                var (tcp, pipes, bytes, services) = (Try("the connections", from.Tcp), Try("the pipes", () => (object)from.Pipes()), Try("the network", () => (object)from.Network()), Try("the services", from.Services));
                double? rate = null;
                if (bytes is long now)
                {
                    var at = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (last is { } l) rate = Math.Max(now - l.bytes, 0) / System.Diagnostics.Stopwatch.GetElapsedTime(l.at, at).TotalSeconds;
                    last = (now, at);
                }
                found(new Wires(tcp, pipes as int?, rate, services));
                await Task.Delay(Every, stop);
            }
        }
        finally { queries?.Dispose(); }
    }

    [DllImport("iphlpapi.dll")] static extern int GetExtendedTcpTable(IntPtr into, ref int size, bool sorted, int family, int what, int reserved);

    static unsafe List<Tcp> ReadTcp()
    {
        var all = new List<Tcp>();
        foreach (var (family, row) in new[] { (2, 24), (23, 56) })   // MIB_TCPROW_OWNER_PID and MIB_TCP6ROW_OWNER_PID
        {
            var size = 1 << 16;
            for (var tries = 0; ; tries++)
            {
                var at = Marshal.AllocHGlobal(size);
                try
                {
                    var error = GetExtendedTcpTable(at, ref size, false, family, 4, 0);   // the connections, without what only listens
                    if (error == 122 && tries < 5) { size += 1 << 14; continue; }         // it doesn't fit, and can have grown again by the next time
                    if (error != 0) throw new Win32Exception(error);
                    static int Port(byte* p) => p[0] << 8 | p[1];
                    for (var n = 0; n < *(int*)at; n++)
                    {
                        var r = (byte*)at + 4 + n * row;
                        if (family == 2) { if (*(int*)r == 5) all.Add(new(*(int*)(r + 20), new(*(uint*)(r + 4), Port(r + 8)), new(*(uint*)(r + 12), Port(r + 16)))); }
                        else if (*(int*)(r + 48) == 5) all.Add(new(*(int*)(r + 52), new(new IPAddress(new ReadOnlySpan<byte>(r, 16)), Port(r + 20)), new(new IPAddress(new ReadOnlySpan<byte>(r + 24, 16)), Port(r + 44))));
                    }
                    break;
                }
                finally { Marshal.FreeHGlobal(at); }
            }
        }
        return all;
    }

    // Every byte that the adapters have sent and received. Which adapters there are is looked up once a minute.
    static NetworkInterface[] _adapters = [];
    static long _looked;
    static long ReadNetwork()
    {
        if (_adapters.Length == 0 || System.Diagnostics.Stopwatch.GetElapsedTime(_looked).TotalSeconds > 60)
            (_adapters, _looked) = ([.. NetworkInterface.GetAllNetworkInterfaces().Where(a => a.NetworkInterfaceType != NetworkInterfaceType.Loopback && a.OperationalStatus == OperationalStatus.Up)], System.Diagnostics.Stopwatch.GetTimestamp());
        var sum = 0L;
        foreach (var a in _adapters)
            try { var s = a.GetIPStatistics(); sum += s.BytesReceived + s.BytesSent; }
            catch (NetworkInformationException) { }   // it has gone since
        return sum;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManagerW(string? machine, string? database, int access);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr h);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool EnumServicesStatusExW(IntPtr manager, int level, int type, int state, IntPtr into, int size, out int needed, out int count, ref int resume, string? group);

    static unsafe IReadOnlySet<int> ReadServices()
    {
        var manager = OpenSCManagerW(null, null, 4);   // only to list them
        if (manager == 0) throw new Win32Exception();
        const int size = 1 << 18;                      // the most it takes
        var at = Marshal.AllocHGlobal(size);
        try
        {
            var (all, resume, more) = (new HashSet<int>(), 0, true);
            while (more)
            {
                more = !EnumServicesStatusExW(manager, 0, 0x30, 1, at, size, out _, out var count, ref resume, null);
                if (more && Marshal.GetLastWin32Error() is var error and not 234) throw new Win32Exception(error);
                for (var n = 0; n < count; n++) all.Add(*(int*)((byte*)at + n * 56 + 44));   // ENUM_SERVICE_STATUS_PROCESS
            }
            all.Remove(0);
            return all;
        }
        finally { Marshal.FreeHGlobal(at); CloseServiceHandle(manager); }
    }

    // Windows' own log of WMI, which a user who is signed in may read. It has what failed and who waits for events, but not the queries that went well.
    sealed class WmiLog : IDisposable
    {
        delegate int Callback(int what, IntPtr context, IntPtr e);
        [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr EvtSubscribe(IntPtr session, IntPtr signal, string channel, string query, IntPtr bookmark, IntPtr context, Callback callback, int flags);
        [DllImport("wevtapi.dll", SetLastError = true)] static extern bool EvtRender(IntPtr context, IntPtr e, int flags, int size, IntPtr into, out int used, out int count);
        [DllImport("wevtapi.dll")] static extern bool EvtClose(IntPtr h);

        readonly Action<Query> _asked;
        readonly Callback _callback;   // kept for as long as Windows can call it
        readonly IntPtr _handle;
        long _second;
        int _many;

        public WmiLog(Action<Query> asked)
        {
            (_asked, _callback) = (asked, Take);
            _handle = EvtSubscribe(0, 0, "Microsoft-Windows-WMI-Activity/Operational", "*[System[(EventID=5858 or EventID=5860)]]", 0, 0, _callback, 1);   // from now on
            if (_handle == 0) throw new Win32Exception();
        }

        public void Dispose() => EvtClose(_handle);

        int Take(int what, IntPtr context, IntPtr e)
        {
            if (what != 1) return 0;
            // A program that fails over and over shouldn't cost us anything.
            var second = Environment.TickCount64 / 1000;
            if (second != _second) (_second, _many) = (second, 0);
            if (++_many > 20) return 0;
            try { if (Xml(e) is { } xml && Read(xml) is { } q) _asked(q); }
            catch (Exception) { }   // it can't go back to Windows from here
            return 0;
        }

        static string? Xml(IntPtr e)
        {
            EvtRender(0, e, 1, 0, 0, out var size, out _);
            if (size is 0 or > 1 << 20) return null;
            var at = Marshal.AllocHGlobal(size);
            try { return EvtRender(0, e, 1, size, at, out _, out _) ? Marshal.PtrToStringUni(at) : null; }
            finally { Marshal.FreeHGlobal(at); }
        }
    }

    // One event of that log.
    public static Query? Read(string xml)
    {
        var said = XElement.Parse(xml).Elements().FirstOrDefault(e => e.Name.LocalName == "UserData")?.Elements().FirstOrDefault();
        string Of(string name) => said?.Elements().FirstOrDefault(e => e.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value ?? "";
        if (said == null || !int.TryParse(Of("ClientProcessId") is { Length: > 0 } id ? id : Of("Processid"), out var client)) return null;
        return Of("Operation") is { Length: > 0 } operation ? new Query(client, "", operation) : Of("Query") is { Length: > 0 } query ? new Query(client, Of("NamespaceName"), query) : null;
    }
}
