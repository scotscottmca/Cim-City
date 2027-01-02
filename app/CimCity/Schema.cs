using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Management.Infrastructure;
using Microsoft.Management.Infrastructure.Options;
using Microsoft.Win32;

// What a class says about itself: the class it inherits from, and the WMI provider that answers for it. Null where it has none.
sealed record Fact(string Class, string? Parent, string? Provider);

// A WMI provider that's registered in a namespace. Id is its CLSID, File the DLL that has its code, and Host how WMI runs it. All of these can be missing.
sealed record Provider(string Name, string? Id = null, string? File = null, string? Host = null)
{
    // The same provider in two namespaces. Names aren't unique, and one that isn't a COM class has nothing else.
    public string Key => (Id ?? Name).ToUpperInvariant();
}

// A WmiPrvSE.exe that runs now, or WMI's own service, and a provider in it.
sealed record Host(int Process, string Namespace, string Provider, string? Group);

// Reads the schema on this device: how classes and providers hang together, and no instance of any of them.
static class Schema
{
    // Every class of a namespace in one read: 0.3 s for root\cimv2, and a few hundredths for most others.
    public static IReadOnlyList<Fact> Facts(string ns, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        var all = new List<Fact>();
        foreach (var c in session.EnumerateClasses(ns, null, options))
            using (c)
                if (!c.CimSystemProperties.ClassName.StartsWith("__", StringComparison.Ordinal))
                    all.Add(new Fact(c.CimSystemProperties.ClassName, string.IsNullOrEmpty(c.CimSuperClassName) ? null : c.CimSuperClassName, c.CimClassQualifiers["provider"]?.Value as string));
        stop.ThrowIfCancellationRequested();
        return all;
    }

    // The providers that are registered in a namespace, sorted by name. A few milliseconds.
    public static IReadOnlyList<Provider> Providers(string ns, CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        var all = new List<Provider>();
        foreach (var i in session.EnumerateInstances(ns, "__Win32Provider", options))
            using (i)
            {
                string? Of(string name) => i.CimInstanceProperties[name]?.Value is string { Length: > 0 } text ? text : null;
                all.Add(new Provider(Of("Name") ?? "", Of("CLSID"), FileOf(Of("CLSID")), Of("HostingModel")));
            }
        stop.ThrowIfCancellationRequested();
        return [.. all.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }

    // The DLL that Windows has for a COM class.
    static string? FileOf(string? id)
    {
        if (id == null || !OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Registry.ClassesRoot.OpenSubKey($@"CLSID\{id}\InprocServer32");
            return key?.GetValue(null) is string { Length: > 0 } path ? Path.GetFileName(path.Trim('"')) : null;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException or ArgumentException) { return null; }
    }

    // What runs now. WMI only tells those who may ask.
    public static IReadOnlyList<Host> Hosts(CancellationToken stop)
    {
        using var session = CimSession.Create(null);
        using var options = new CimOperationOptions { CancellationToken = stop };
        var all = new List<Host>();
        foreach (var i in session.EnumerateInstances(@"root\cimv2", "Msft_Providers", options))
            using (i)
                if (i.CimInstanceProperties["HostProcessIdentifier"]?.Value is uint id && i.CimInstanceProperties["Provider"]?.Value is string name && i.CimInstanceProperties["Namespace"]?.Value is string ns)
                    all.Add(new Host((int)id, ns, name, i.CimInstanceProperties["HostingGroup"]?.Value as string));
        stop.ThrowIfCancellationRequested();
        return all;
    }
}
