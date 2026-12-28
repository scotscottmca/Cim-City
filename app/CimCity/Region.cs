using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

// How the app reads WMI. The tests replace it, to hold a read or make it fail.
sealed record Reader(
    Func<string, CancellationToken, IReadOnlyList<string>> Namespaces,   // the names of the namespaces directly inside one
    Func<string, CancellationToken, IReadOnlyList<string>> Classes,      // a namespace's class names
    Action<string, string, CancellationToken> Class);                    // reads one class, and throws when it can't

// One namespace. Either read can fail alone: Problem is the class list's, InsideProblem that of the namespaces inside it.
sealed record Town(string Path, IReadOnlyList<string> Classes, Unreadable? Problem, Unreadable? InsideProblem);

static class Region
{
    public static Task<IReadOnlyList<Town>> Read(Reader reader, Action<Town> found, TimeSpan limit, CancellationToken stop) =>
        Task.FromResult<IReadOnlyList<Town>>(Array.Empty<Town>());

    public static Task<Unreadable?> Try(Action<CancellationToken> read, TimeSpan limit, CancellationToken stop) =>
        Task.FromResult<Unreadable?>(null);
}
