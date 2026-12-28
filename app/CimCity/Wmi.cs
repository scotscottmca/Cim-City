using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Management.Infrastructure;
using Microsoft.Management.Infrastructure.Options;

// Reads WMI on this device, in this process. It only ever reads.
static class Wmi
{
    public static readonly Reader Reader = new(NamespaceNames, ClassNames, ReadClass);

    // The names of the namespaces directly inside one. WMI lists a namespace here even when this user can't open it.
    public static IReadOnlyList<string> NamespaceNames(string ns, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        var names = new List<string>();
        foreach (var i in session.EnumerateInstances(ns, "__NAMESPACE", options))
            using (i) names.Add((string)i.CimInstanceProperties["Name"].Value);
        stop.ThrowIfCancellationRequested();
        return names;
    }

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

    // Reads a class's first instance, and throws when it can't. Shallow, so that a parent never reads its subclasses:
    // CIM_Product would reach Win32_Product.
    public static void ReadClass(string ns, string name, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        using (var c = session.GetClass(ns, name, options))
            // Windows Installer's provider checks every installed product when any of its classes is read, and may repair them.
            if (string.Equals(c.CimClassQualifiers["provider"]?.Value as string, "MSIProv", StringComparison.OrdinalIgnoreCase))
                throw new NotReadException("Reading this class makes Windows Installer check every installed program, and it may repair some.");
        options.KeysOnly = true;
        options.Flags = CimOperationFlags.PolymorphismShallow;
        using var first = session.EnumerateInstances(ns, name, options).FirstOrDefault();
        stop.ThrowIfCancellationRequested();
    }
}
