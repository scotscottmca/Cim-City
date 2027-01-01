using System;

// In the settings: what the user chose. The order is the order of the list in Settings.
enum Choice { Automatic, ThreeD, TwoD }

// The way to a class that was searched for (statement 31): the taxi tour, or there at once.
enum Travel { Tour, Direct }

// 3D or 2D (statements 45 to 47): from the adapter the app actually got, not from the machine or the session.
static class Drawing
{
    // Windows' and other systems' software renderers, by the name Godot gives in any renderer. The type it gives doesn't help:
    // it calls Windows' own an integrated GPU.
    static readonly string[] Software = ["Basic Render", "llvmpipe", "SwiftShader"];

    // No name means there is no adapter.
    public static bool IsSoftware(string adapter) =>
        string.IsNullOrWhiteSpace(adapter) || Array.Exists(Software, s => adapter.Contains(s, StringComparison.OrdinalIgnoreCase));

    public static bool ThreeD(Choice choice, string adapter) => choice == Choice.Automatic ? !IsSoftware(adapter) : choice == Choice.ThreeD;

    // The engine arguments to start again with, or null to carry on. The app always starts in the 3D renderer (Forward+), and only
    // a start can change that. The other one draws 3D too. On a software adapter it's more than twice as fast, and Forward+
    // crashes there on Windows on Arm, in the code that Windows' d3d10warp.dll makes for it.
    public static string[]? Restart(bool threeD, string method, string adapter, bool restarted) =>
        threeD && !IsSoftware(adapter) || restarted || method == "gl_compatibility" ? null
            : ["--rendering-method", "gl_compatibility", "--rendering-driver", IsSoftware(adapter) ? "opengl3_angle" : "opengl3"];
}
