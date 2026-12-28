using System;
using System.IO;
using System.Text.Json;

// settings.json in %APPDATA%\CimCity (statement 54), which can follow the user to another PC. Nothing from WMI goes in it.
sealed class Settings
{
    readonly string _file;

    public Settings(string dir)
    {
        _file = Path.Combine(dir, "settings.json");
        Choice = Load();
    }

    public Choice Choice { get; private set; }

    // A file that is missing or damaged never stops the app.
    Choice Load()
    {
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(_file));
            return json.RootElement.GetProperty("view").GetString() switch { "3d" => Choice.ThreeD, "2d" => Choice.TwoD, _ => Choice.Automatic };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or System.Collections.Generic.KeyNotFoundException)
        {
            return Choice.Automatic;
        }
    }

    // Throws IOException or UnauthorizedAccessException when it can't. Written beside the file and moved over it, so a crash
    // never leaves half a file.
    public void Save(Choice choice)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var part = _file + ".new";
        File.WriteAllText(part, $"{{\"view\": \"{choice switch { Choice.ThreeD => "3d", Choice.TwoD => "2d", _ => "auto" }}\"}}");
        File.Move(part, _file, true);
        Choice = choice;
    }
}
