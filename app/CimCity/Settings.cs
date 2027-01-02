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
        (Choice, Travel, Hours, Weather) = Load();
    }

    public Choice Choice { get; private set; }
    public Travel Travel { get; private set; }
    public Hours Hours { get; private set; }
    public bool Weather { get; private set; }   // whether it shows over the city

    // A file that is missing or damaged never stops the app, and no setting depends on another.
    (Choice, Travel, Hours, bool) Load()
    {
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(_file));
            string? Of(string name) => json.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            return (Of("view") switch { "3d" => Choice.ThreeD, "2d" => Choice.TwoD, _ => Choice.Automatic }, Of("search") == "direct" ? Travel.Direct : Travel.Tour,
                Of("time") switch { "day" => Hours.Day, "night" => Hours.Night, _ => Hours.Clock }, Of("weather") != "off");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return (Choice.Automatic, Travel.Tour, Hours.Clock, true);
        }
    }

    // Throws IOException or UnauthorizedAccessException when it can't. Written beside the file and moved over it, so a crash
    // never leaves half a file.
    public void Save(Choice choice) => Save(choice, Travel, Hours, Weather);
    public void Save(Travel travel) => Save(Choice, travel, Hours, Weather);
    public void Save(Hours hours) => Save(Choice, Travel, hours, Weather);
    public void Save(bool weather) => Save(Choice, Travel, Hours, weather);

    void Save(Choice choice, Travel travel, Hours hours, bool weather)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var part = _file + ".new";
        File.WriteAllText(part, $"{{\"view\": \"{choice switch { Choice.ThreeD => "3d", Choice.TwoD => "2d", _ => "auto" }}\", \"search\": \"{(travel == Travel.Direct ? "direct" : "tour")}\", \"time\": \"{hours switch { Hours.Day => "day", Hours.Night => "night", _ => "clock" }}\", \"weather\": \"{(weather ? "on" : "off")}\"}}");
        File.Move(part, _file, true);
        (Choice, Travel, Hours, Weather) = (choice, travel, hours, weather);
    }
}
