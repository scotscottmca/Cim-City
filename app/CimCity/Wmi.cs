using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Management.Infrastructure;
using Microsoft.Management.Infrastructure.Options;

// Reads WMI on this device, in this process. It only ever reads.
static class Wmi
{
    // The names of a namespace's classes, sorted, without WMI's own system classes (those start with two underscores).
    public static IReadOnlyList<string> ClassNames(string ns, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { ClassNamesOnly = true, CancellationToken = stop };
        var names = new List<string>();
        foreach (var c in session.EnumerateClasses(ns, null, options))
            using (c)
                if (!c.CimSystemProperties.ClassName.StartsWith("__", StringComparison.Ordinal)) names.Add(c.CimSystemProperties.ClassName);
        stop.ThrowIfCancellationRequested();
        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    public static readonly Reader Reader = new(NamespaceNames, ClassNames, ReadClass);
    public static IReadOnlyList<string> NamespaceNames(string ns, CancellationToken stop) => Array.Empty<string>();
    public static void ReadClass(string ns, string name, CancellationToken stop) { }
}
