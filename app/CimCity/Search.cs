using System;
using System.Collections.Generic;
using System.Linq;

sealed record Found(Building Building, string Friendly, Settlement Place, District District);

// Finds classes by their friendly name or their WMI name, in every namespace (statement 29). No Godot here.
sealed class Search(CityMap map)
{
    readonly List<Found> _all = [.. from s in map.Settlements from d in s.Districts from b in d.Buildings select new Found(b, Names.Friendly(b.Class), s, d)];

    // A class that came while the app was running.
    public void Add(Building b, Settlement place, District district) => _all.Add(new Found(b, Names.Friendly(b.Class), place, district));

    // Every word has to be in one of the class's names. The nearest name comes first, then Windows' own classes before the ones
    // they're made from, and the same class in the biggest namespace before the others.
    public IReadOnlyList<Found> For(string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        var whole = string.Join(' ', words);
        return [.. _all.Where(f => !map.Removed.Contains(f.Building) && words.All(w => Has(f.Building.Class, w) || Has(f.Friendly, w)))
            .OrderBy(f => Far(f, whole)).ThenBy(f => Starts(f.Building.Class, "Win32_") ? 0 : 1).ThenBy(f => f.Building.Class.Length)
            .ThenByDescending(f => f.Place.Town.Classes.Count).ThenBy(f => f.Building.Class, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Place.Town.Path, StringComparer.OrdinalIgnoreCase)];
    }

    // How far a class's names are from what was typed: the same, a start of one, somewhere in one, or its words here and there.
    static int Far(Found f, string whole)
    {
        string[] names = [f.Building.Class, f.Building.Class[(f.Building.Class.IndexOf('_') + 1)..], f.Friendly];
        return names.Any(n => n.Equals(whole, StringComparison.OrdinalIgnoreCase)) ? 0 : names.Any(n => Starts(n, whole)) ? 1 : names.Any(n => Has(n, whole)) ? 2 : 3;
    }

    static bool Has(string name, string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);
    static bool Starts(string name, string part) => name.StartsWith(part, StringComparison.OrdinalIgnoreCase);
}
