using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Management.Infrastructure;
using Microsoft.Management.Infrastructure.Options;

// Reads WMI on this device, in this process. It only ever reads.
static class Wmi
{
    public static readonly Reader Reader = new(NamespaceNames, ClassNames, ReadClass, CountInstances);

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
            if (IsInstaller(c)) throw new NotReadException("Reading this class makes Windows Installer check every installed program, and it may repair some.");
        options.KeysOnly = true;
        options.Flags = CimOperationFlags.PolymorphismShallow;
        using var first = session.EnumerateInstances(ns, name, options).FirstOrDefault();
        stop.ThrowIfCancellationRequested();
    }

    // Counts a class's own instances, up to most. Null for one that isn't read, as in today's app: an abstract class, which has
    // none, an association, which can take minutes, or a class of Windows Installer's. Shallow, as above.
    public static int? CountInstances(string ns, string name, int most, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        using (var c = session.GetClass(ns, name, options))
            if (IsInstaller(c) || c.CimClassQualifiers["Abstract"] != null || c.CimClassQualifiers["Association"] != null) return null;
        options.KeysOnly = true;
        options.Flags = CimOperationFlags.PolymorphismShallow;
        var n = 0;
        foreach (var i in session.EnumerateInstances(ns, name, options))
            using (i) if (++n >= most) break;
        stop.ThrowIfCancellationRequested();
        return n;
    }

    // Windows Installer's provider checks every installed product when any of its classes is read, and may repair them.
    static bool IsInstaller(CimClass c) => string.Equals(c.CimClassQualifiers["provider"]?.Value as string, "MSIProv", StringComparison.OrdinalIgnoreCase);
}
