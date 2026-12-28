using System;
using System.IO;

// app.log in %LOCALAPPDATA%\CimCity (statement 54): what the last launch did. It never stops the app.
sealed class AppLog
{
    readonly string _file;

    public AppLog(string dir)
    {
        _file = Path.Combine(dir, "app.log");
        Try(() => { Directory.CreateDirectory(dir); File.WriteAllText(_file, ""); });
    }

    public void Write(string line) => Try(() => File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}"));

    static void Try(Action write)
    {
        try { write(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
