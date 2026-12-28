using System;

enum Choice { Automatic, ThreeD, TwoD }

static class Drawing
{
    public static bool IsSoftware(string adapter) => false;
    public static bool ThreeD(Choice choice, string adapter) => false;
    public static string[]? Restart(bool threeD, string method, string adapter, bool restarted) => null;
}
