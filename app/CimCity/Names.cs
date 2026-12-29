using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// The name a class goes by in the city (statement 6), such as "Signed Drivers Depot" for Win32_PnPSignedDriver. It's worked out
// from the raw name alone, which is always shown with it.
static class Names
{
    // What a building is called in each of Subjects' districts.
    static readonly Dictionary<string, string> Places = new()
    {
        ["Performance"] = "Meters", ["Events"] = "Newsroom", ["Printing"] = "Print Shop", ["Security"] = "Guardhouse", ["Storage"] = "Warehouse",
        ["Networking"] = "Exchange", ["Services"] = "Depot", ["Processes"] = "Factory", ["Software"] = "Store", ["Hardware"] = "Workshop", ["System"] = "Office"
    };

    static readonly Regex Schema = new("^(Win32|CIM|MSFT|MS|WMI)_(?=.)", RegexOptions.IgnoreCase),
        Counters = new("^(?:Win32_)?Perf(Raw|Formatted)Data_(?:[^_]+_)?(.+)$", RegexOptions.IgnoreCase),
        // Names whose own capitals don't start a word come first.
        Word = new(@"PnP|IPv[46]|MSiSCSI|iSCSI|WiFi|HyperV|UInt\d+|[A-Z]+(?![a-z])|[A-Z]?[a-z]+|\d+|[^\W_]+");

    static readonly Dictionary<string, string> Spelled = new()
    {
        ["Std"] = "Standard", ["Reg"] = "Registry", ["Prov"] = "Provider", ["Sys"] = "System", ["Svc"] = "Service", ["Mgmt"] = "Management", ["Mgr"] = "Manager",
        ["Config"] = "Configuration", ["Cfg"] = "Configuration", ["Info"] = "Information", ["Addr"] = "Address", ["Inst"] = "Instance", ["Perf"] = "Performance",
        ["Env"] = "Environment", ["Dev"] = "Device", ["Auth"] = "Authentication", ["Net"] = "Network", ["PnP"] = "", ["PNP"] = "", ["MSiSCSI"] = "iSCSI", ["HyperV"] = "Hyper-V", ["Msvm"] = "Hyper-V",
        ["Grp"] = "Group", ["Pwd"] = "Password", ["Params"] = "Parameters",
        ["To"] = "to", ["Of"] = "of", ["In"] = "in", ["On"] = "on", ["For"] = "for", ["By"] = "by", ["And"] = "and", ["From"] = "from", ["With"] = "with"
    };

    static readonly HashSet<string> OnlyOne = ["Information", "Memory", "Software", "Hardware", "Management", "Security", "Data", "Media", "Status", "Authentication",
        "Encryption", "Access", "Usage", "Health", "Traffic", "Storage", "Bandwidth", "Power"];

    public static string Friendly(string name)
    {
        var place = Places.GetValueOrDefault(Subjects.Of(name), "Hall");
        var raw = false;
        if (Counters.Match(name) is { Success: true } c)
        {
            (raw, name) = (c.Groups[1].Value.Equals("Raw", StringComparison.OrdinalIgnoreCase), c.Groups[2].Value);
            place = "Meters";
        }
        var words = Word.Matches(Schema.Replace(name, "")).Select(m => Spelled.GetValueOrDefault(m.Value, m.Value)).Where(w => w != "").ToList();
        if (words.Count == 0) words = [name.Replace('_', ' ').Trim()];
        if (place != "Meters") words[^1] = Many(words[^1]);
        if (words[0] != "iSCSI") words[0] = char.ToUpperInvariant(words[0][0]) + words[0][1..];
        return $"{(raw ? "Raw " : "")}{string.Join(" ", words)} {place}".Trim();
    }

    // Not for initials, numbers, or what's plural already.
    static string Many(string word)
    {
        if (word.Length < 3 || !char.IsLower(word[^1]) || OnlyOne.Contains(word)) return word;
        if (Regex.IsMatch(word, "(ss|us|x|sh|ch)$")) return word + "es";
        if (word[^1] == 's') return word;
        return Regex.IsMatch(word, "[^aeiou]y$") ? word[..^1] + "ies" : word + "s";
    }
}
