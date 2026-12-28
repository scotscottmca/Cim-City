using System;
using System.Collections.Generic;
using System.Threading;
using Godot;

public partial class Main : Control
{
    // Replaced by the tests to see what a failed read looks like.
    internal static Func<string, CancellationToken, IReadOnlyList<string>> Read = Wmi.ClassNames;
}
