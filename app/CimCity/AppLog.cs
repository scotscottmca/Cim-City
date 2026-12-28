using System;
using System.IO;

// app.log in %LOCALAPPDATA%\CimCity (statement 54): what the last launch did. It never stops the app.
sealed class AppLog
{
    readonly string _file;

    // carryOn: the app has restarted itself, so this is still the same launch.
    public AppLog(string dir, bool carryOn = false)
    {
        _file = Path.Combine(dir, "app.log");
        Try(() => { Directory.CreateDirectory(dir); if (!carryOn) File.WriteAllText(_file, ""); });
    }

    public void Write(string line) => Try(() => File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}"));

    static void Try(Action write)
    {
        try { write(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
