using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// How the app reads WMI. The tests replace it, to hold a read or make it fail.
sealed record Reader(
    Func<string, CancellationToken, IReadOnlyList<string>> Namespaces,   // the names of the namespaces directly inside one
    Func<string, CancellationToken, IReadOnlyList<string>> Classes,      // a namespace's class names
    Action<string, string, CancellationToken> Class,                     // reads one class, and throws when it can't
    Func<string, string, int, CancellationToken, int?> Count)            // a class's instances, up to a number, or null when it's never counted
{
    // A class's own instances with all their properties, up to a number.
    public Func<string, string, int, CancellationToken, IReadOnlyList<Resident>> Residents { get; init; } = (_, _, _, _) => [];
    // The classes at the other end of a class's associations.
    public Func<string, string, CancellationToken, IReadOnlyList<string>> Links { get; init; } = (_, _, _) => [];
    // The properties an instance of a class has, and what kind of value each of them holds. It reads no instance.
    public Func<string, string, CancellationToken, IReadOnlyList<(string Name, string Kind)>> Shape { get; init; } = (_, _, _) => [];
    // For the railway, the trams and the metro: the providers registered in a namespace, what each of its classes inherits from and who answers for it, and the providers that run now.
    public Func<string, CancellationToken, IReadOnlyList<Provider>> Providers { get; init; } = (_, _) => [];
    public Func<string, CancellationToken, IReadOnlyList<Fact>> Facts { get; init; } = (_, _) => [];
    public Func<CancellationToken, IReadOnlyList<Host>> Hosts { get; init; } = _ => [];
    // Calls back each time a class of a namespace is made, changed or deleted, until it's disposed.
    public Func<string, Action, IDisposable> Watch { get; init; } = (_, _) => throw new NotSupportedException();
}

// One namespace. Either read can fail alone: Problem is the class list's, InsideProblem that of the namespaces inside it.
sealed record Town(string Path, IReadOnlyList<string> Classes, Unreadable? Problem, Unreadable? InsideProblem)
{
    // The WMI providers registered in it, and why there are none to see. The railway's extra lines are laid by them, so they're read before the city is laid out.
    public IReadOnlyList<Provider> Providers { get; init; } = [];
    public Unreadable? ProvidersProblem { get; init; }
}

// The whole device: root and every namespace under it.
static class Region
{
    // WMI takes 5 seconds to refuse a namespace, and a standard user is refused in 15 or so: one at a time that's minutes.
    const int AtOnce = 8;

    // Reads every namespace, sorted by path. What can't be read stays in the list with its reason (statement 17). found gets
    // each town as soon as it's read, one at a time. limit is for each read.
    public static async Task<IReadOnlyList<Town>> Read(Reader reader, Action<Town> found, TimeSpan limit, CancellationToken stop)
    {
        using var turn = new SemaphoreSlim(AtOnce);
        var towns = new List<Town>();

        async Task Visit(string path)
        {
            IReadOnlyList<string>? inside;
            await turn.WaitAsync(stop);
            try
            {
                var a = Get(t => reader.Namespaces(path, t), limit, stop);
                var b = Get(t => reader.Classes(path, t), limit, stop);
                await Task.WhenAll(a, b);
                (inside, var insideProblem) = a.Result;
                var (classes, problem) = b.Result;
                // WMI lists some classes twice the first time a namespace is read, CIM_Indication for one.
                var town = new Town(path, (classes ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), problem, insideProblem);
                // Not where WMI has just refused this user: it would take 5 seconds to do so again.
                if (problem == null && await Get(t => reader.Providers(path, t), limit, stop) is var (providers, unread)) town = town with { Providers = providers ?? [], ProvidersProblem = unread };
                lock (towns) { towns.Add(town); found(town); }
            }
            finally { turn.Release(); }
            await Task.WhenAll((inside ?? []).Select(name => Visit($@"{path}\{name}")));
        }

        await Visit("root");
        return towns.OrderBy(t => t.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Runs one read, and returns why it failed, or null.
    public static async Task<Unreadable?> Try(Action<CancellationToken> read, TimeSpan limit, CancellationToken stop) =>
        (await Get(t => { read(t); return true; }, limit, stop)).problem;

    // Each read has its own thread, because it blocks. One that ignores the limit is left behind, so that nothing waits for it.
    public static async Task<(T? value, Unreadable? problem)> Get<T>(Func<CancellationToken, T> read, TimeSpan limit, CancellationToken stop)
    {
        var late = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var task = Task.Factory.StartNew(() => read(late.Token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        // Its source goes, and its error is looked at, when the read ends, however late.
        _ = task.ContinueWith(t => { _ = t.Exception; late.Dispose(); }, TaskScheduler.Default);
        try { return (await task.WaitAsync(limit, stop), null); }
        catch (Exception e)
        {
            stop.ThrowIfCancellationRequested();
            if (e is TimeoutException && !task.IsCompleted)
            {
                try { late.Cancel(); } catch (ObjectDisposedException) { }
                e = new TimeoutException($"No answer within {limit.TotalSeconds:N0} seconds.");
            }
            return (default, Unreadable.From(e));
        }
    }
}
