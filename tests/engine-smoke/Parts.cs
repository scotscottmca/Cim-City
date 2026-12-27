// Logic with no Godot in it, so it can be tested without starting the engine.
using Microsoft.Management.Infrastructure;
using System;
using System.Collections.Generic;
using System.Linq;

public static class Parts
{
    public static bool IsSoftware(string adapter) =>
        adapter.Contains("Basic Render", StringComparison.OrdinalIgnoreCase) || adapter.Contains("WARP", StringComparison.Ordinal)
        || adapter.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) || adapter.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase);

    public static List<string> Namespaces()
    {
        using var s = CimSession.Create(null);
        return s.QueryInstances("root", "WQL", "SELECT Name FROM __NAMESPACE").Select(i => (string)i.CimInstanceProperties["Name"].Value).ToList();
    }
}
