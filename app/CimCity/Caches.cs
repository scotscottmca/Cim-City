using System;
using System.IO;

// Godot keeps renderer caches in user://, which is %APPDATA%\CimCity and may hold settings only (statement 54). The project
// settings turn its own off, but not ANGLE's (#109), so the app removes these folders when it starts and when it closes.
static class Caches
{
    public static void Remove(string dir)
    {
        foreach (var name in new[] { "shader_cache", "vulkan" })
        {
            try { Directory.Delete(Path.Combine(dir, name), true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // not there, or another copy of the app has it open
        }
    }
}
