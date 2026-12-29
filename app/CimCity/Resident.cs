using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// One instance of a class, as it was when it was read: its properties in the class's own order, and which of them name it.
sealed record Resident(IReadOnlyList<(string Name, object? Value)> Properties, IReadOnlyList<string> Keys)
{
    public object? this[string property] => Properties.FirstOrDefault(p => p.Name.Equals(property, StringComparison.OrdinalIgnoreCase)).Value;

    const int Longest = 2000;   // of a list, in characters: some hold a whole certificate

    // A value as WMI has it, not translated.
    public static string Text(object? value)
    {
        switch (value)
        {
            case null: return "";
            case string s: return s;
            case DateTime d: return d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            case IEnumerable list:
                var text = "";
                foreach (var one in list)
                {
                    if (text.Length > Longest) return text + ", and more";
                    text += (text == "" ? "" : ", ") + Text(one);
                }
                return text;
            default: return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }
    }
}
