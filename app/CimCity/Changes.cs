using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// Which processes have started, from one snapshot of what runs to the next. CIM City's own don't count. No Godot here.
sealed class Starts(int me, string own)
{
    HashSet<(int, DateTime)> _ran = [];

    // Their names. None when there's nothing to compare with: at the start, and after the app was in the background.
    public IReadOnlyList<string> In(Snapshot s)
    {
        var before = _ran;
        _ran = [.. s.All.Select(p => (p.Id, p.Started))];   // Windows uses a number again
        return s.Since == null ? [] : [.. s.All.Where(p => !before.Contains((p.Id, p.Started)) && p.Id != me && !p.Name.Equals(own, StringComparison.OrdinalIgnoreCase)).Select(p => p.Name)];
    }
}

// Which classes come and go while the app is running (statements 18 and 23). WMI says when a namespace's classes change, and then its list is read again.
// Every other list is read again in turn, slowly, for where WMI can't say it or didn't. No Godot here.
sealed class Changes(Reader reader, IReadOnlyList<Town> towns)
{
    // Raised by Take, so on the thread that calls it: a namespace's path and the class's name. silent is for what came while the app was still reading
    // the device: it's in the city, but it isn't news.
    public event Action<string, string, bool>? Added;
    public event Action<string, string>? Deleted;
    readonly ConcurrentQueue<(string ns, string name, bool made, bool silent)> _news = [];

    // Reading the lists of all 88 namespaces that a standard user may read takes 1.5 s of one processor, so this is about 0.1% of an ordinary PC.
    public TimeSpan Every { get; init; } = TimeSpan.FromSeconds(3);
    // How long the same list is left alone, and how long a class has to be gone: setup programs delete classes and make them again.
    public TimeSpan Settled { get; init; } = TimeSpan.FromSeconds(5);
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    public volatile bool Paused;

    sealed class List(Town town)
    {
        public readonly string Path = town.Path;
        public HashSet<string> Known = new(town.Classes, StringComparer.OrdinalIgnoreCase);
        public volatile bool Told;   // WMI says that it changed
        public bool Again;           // it has been read again since the app started
        public long Read;
    }
    // What couldn't be read at the start has no buildings, so nothing can come or go there.
    readonly List<List> _lists = [.. towns.Where(t => t.Problem == null).Select(t => new List(t))];

    public void Take()
    {
        while (_news.TryDequeue(out var n)) if (n.made) Added?.Invoke(n.ns, n.name, n.silent); else Deleted?.Invoke(n.ns, n.name);
    }

    // Goes on until it's stopped, on the thread it's started from.
    public async Task Run(CancellationToken stop)
    {
        var watches = new List<IDisposable>();
        try
        {
            foreach (var l in _lists) try { watches.Add(reader.Watch(l.Path, () => l.Told = true)); } catch (Exception) { }   // then its turn comes
            if (_lists.Count == 0) return;
            for (var turn = 0; ;)
            {
                List? told = null;
                for (var waited = TimeSpan.Zero; waited < Every && told == null; waited += Step)
                {
                    await Task.Delay(Step, stop);
                    while (Paused) await Task.Delay(200, stop);
                    told = _lists.Find(l => l.Told && (l.Read == 0 || Stopwatch.GetElapsedTime(l.Read) >= Settled));
                }
                await Look(told ?? _lists[turn++ % _lists.Count], stop);
            }
        }
        finally { foreach (var w in watches) try { w.Dispose(); } catch (Exception) { } }
    }
    TimeSpan Step => Every < TimeSpan.FromMilliseconds(250) ? Every : TimeSpan.FromMilliseconds(250);

    async Task Look(List l, CancellationToken stop)
    {
        var silent = !l.Again && !l.Told;
        l.Told = false;
        if (await Names(l, stop) is not { } now) return;
        l.Again = true;
        foreach (var name in now.Except(l.Known, StringComparer.OrdinalIgnoreCase)) _news.Enqueue((l.Path, name, true, silent));
        var gone = l.Known.Except(now, StringComparer.OrdinalIgnoreCase).ToList();
        l.Known = now;
        if (gone.Count == 0) return;
        await Task.Delay(Settled, stop);
        var later = await Names(l, stop);
        foreach (var name in gone) if (later?.Contains(name) == false) _news.Enqueue((l.Path, name, false, false)); else l.Known.Add(name);
    }

    // Null when it can't be read, or when it's suddenly empty: that doesn't say that its classes are gone.
    async Task<HashSet<string>?> Names(List l, CancellationToken stop)
    {
        var (names, _) = await Region.Get(t => reader.Classes(l.Path, t), Limit, stop);
        l.Read = Stopwatch.GetTimestamp();
        return names == null || names.Count == 0 && l.Known.Count > 0 ? null : new(names, StringComparer.OrdinalIgnoreCase);
    }

    // How many instances a class has more than the last time, where both are whole counts and the app wasn't in the background in between: since is when it came back.
    public static int Grown(Tally before, Tally now, long since) =>
        before is { Count: { } a, More: false } && now.Count is { } b && before.Since >= since ? Math.Max(b - a, 0) : 0;
}
