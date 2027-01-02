using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Management.Infrastructure;
using Microsoft.Management.Infrastructure.Options;

// Reads WMI on this device, in this process. It only ever reads.
static class Wmi
{
    public static readonly Reader Reader = new(NamespaceNames, ClassNames, ReadClass, CountInstances) { Residents = ReadInstances, Links = LinkedClasses, Shape = ReadShape, Providers = Schema.Providers, Facts = Schema.Facts, Hosts = Schema.Hosts, Watch = WatchClasses };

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
        using (var c = session.GetClass(ns, name, options)) Refuse(c);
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

    // A class's own instances with all their properties, up to most. Shallow, as above.
    public static IReadOnlyList<Resident> ReadInstances(string ns, string name, int most, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        using (var c = session.GetClass(ns, name, options)) Refuse(c);
        options.Flags = CimOperationFlags.PolymorphismShallow;
        var all = new List<Resident>();
        foreach (var i in session.EnumerateInstances(ns, name, options))
            using (i)
            {
                all.Add(new Resident([.. i.CimInstanceProperties.Select(p => (p.Name, Kept(p.Value)))], [.. i.CimInstanceProperties.Where(p => p.Flags.HasFlag(CimFlags.Key)).Select(p => p.Name)]));
                if (all.Count >= most) break;
            }
        stop.ThrowIfCancellationRequested();
        return all;
    }

    // What a query finds, each instance as the values of its properties.
    public static IReadOnlyList<IReadOnlyDictionary<string, object?>> Ask(string ns, string query, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        var all = new List<IReadOnlyDictionary<string, object?>>();
        foreach (var i in session.QueryInstances(ns, "WQL", query, options))
            using (i) all.Add(i.CimInstanceProperties.ToDictionary(p => p.Name, p => Kept(p.Value), StringComparer.OrdinalIgnoreCase));
        stop.ThrowIfCancellationRequested();
        return all;
    }

    // A class's properties, in its own order. This reads the class and none of its instances.
    public static IReadOnlyList<(string Name, string Kind)> ReadShape(string ns, string name, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        using var c = session.GetClass(ns, name, options);
        stop.ThrowIfCancellationRequested();
        return [.. c.CimClassProperties.Select(p => (p.Name, Kind(p.CimType)))];
    }

    // WMI itself says when its list of classes changes, so this polls nothing and costs nothing until then. A standard user may ask for it wherever they may
    // list the classes. One that's refused says so later, and is then left out without a word: the lists are read again now and then as well (Changes).
    public static IDisposable WatchClasses(string ns, Action changed)
    {
        var session = CimSession.Create(null);
        try { return new Both(session.SubscribeAsync(ns, "WQL", "SELECT * FROM __ClassOperationEvent").Subscribe(new Watcher(changed)), session); }
        catch { session.Dispose(); throw; }
    }
    sealed class Both(IDisposable first, IDisposable second) : IDisposable { public void Dispose() { first.Dispose(); second.Dispose(); } }
    sealed class Watcher(Action changed) : IObserver<CimSubscriptionResult>
    {
        public void OnNext(CimSubscriptionResult r) { r?.Dispose(); changed(); }
        public void OnError(Exception e) { }
        public void OnCompleted() { }
    }

    static string Kind(CimType type) => type.ToString() is var t && t.EndsWith("Array", StringComparison.Ordinal) ? "List of " + One(t[..^5], true) : One(t, false);
    static string One(string type, bool many) => type switch
    {
        "String" or "Char16" => many ? "text" : "Text",
        "Boolean" => many ? "yes or no" : "Yes or no",
        "DateTime" => many ? "dates and times" : "Date and time",
        "Reference" or "Instance" => many ? "other instances" : "Another instance",
        "Unknown" => many ? "values" : "Not known",
        _ => many ? "numbers" : "Number"
    };

    // The classes at the other end of a class's associations, sorted: its own, or when it has none, those of the nearest parent
    // that does. A distant parent would link every disk to FireWire. Only classes that can have instances. It reads no instance, but every class of the namespace, which takes a second or so: once for each namespace.
    public static IReadOnlyList<string> LinkedClasses(string ns, string name, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        var family = new List<string>();
        for (var next = name; !string.IsNullOrEmpty(next) && !family.Contains(next);)
        {
            family.Add(next);
            using var c = session.GetClass(ns, next, options);
            next = c.CimSuperClassName;
        }
        if (!Associations.TryGetValue(ns, out var known))
        {
            var (ends, abstracts) = (new List<string[]>(), new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            foreach (var c in session.EnumerateClasses(ns, null, options))
                using (c)
                {
                    if (c.CimClassQualifiers["Abstract"] != null) abstracts.Add(c.CimSystemProperties.ClassName);
                    else if (c.CimClassQualifiers["Association"] != null) ends.Add([.. c.CimClassProperties.Where(p => p.CimType == CimType.Reference).Select(p => p.ReferenceClassName).OfType<string>()]);
                }
            stop.ThrowIfCancellationRequested();
            known = Associations[ns] = [.. ends.Select(e => (e, e.Where(n => !abstracts.Contains(n)).ToArray()))];
        }
        bool Is(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
        return family.Select(f => known.Where(a => a.ends.Any(e => Is(e, f))).SelectMany(a => a.real).Where(n => !family.Any(o => Is(n, o))).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList())
            .FirstOrDefault(l => l.Count > 0) ?? [];
    }
    // Each association's classes, and those of them that can have instances
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string[] ends, string[] real)[]> Associations = new(StringComparer.OrdinalIgnoreCase);

    // An instance inside another one goes when that one does, so its text is kept instead.
    static object? Kept(object? value) => value switch { CimInstance i => i.ToString(), CimInstance[] all => all.Select(i => i.ToString()).ToArray(), _ => value };

    static void Refuse(CimClass c)
    {
        if (IsInstaller(c)) throw new NotReadException("Reading this class makes Windows Installer check every installed program, and it may repair some.");
    }

    // Windows Installer's provider checks every installed product when any of its classes is read, and may repair them.
    static bool IsInstaller(CimClass c) => string.Equals(c.CimClassQualifiers["provider"]?.Value as string, "MSIProv", StringComparison.OrdinalIgnoreCase);
}
