// The app skeleton (#80): one window that lists the classes of root\cimv2, read from this device.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Env = System.Environment;

public partial class Main : Control
{
    const string Namespace = @"root\cimv2";

    // Replaced by the tests, to hold a read or make it fail.
    internal static Func<string, CancellationToken, IReadOnlyList<string>> Read = Wmi.ClassNames;

    readonly CancellationTokenSource _stop = new();
    readonly AppLog _log = new(Path.Combine(Env.GetFolderPath(Env.SpecialFolder.LocalApplicationData), "CimCity"));

    public override async void _Ready()
    {
        Caches.Remove(OS.GetUserDataDir());   // a run that crashed left them
        GetWindow().ContentScaleFactor = DisplayServer.ScreenGetDpi() / 96f;
        var version = typeof(Main).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _log.Write($"CIM City {version}, {RenderingServer.GetCurrentRenderingDriverName()} on {RenderingServer.GetVideoAdapterName()}");

        var heading = GetNode<Label>("%Heading");
        var list = GetNode<ItemList>("%Classes");
        heading.Text = $"Reading {Namespace}...";
        var read = Read;
        try
        {
            var names = await Task.Run(() => read(Namespace, _stop.Token));
            if (_stop.IsCancellationRequested) return;   // the window has closed
            foreach (var name in names) list.AddItem(name);
            heading.Text = $"{names.Count:N0} {(names.Count == 1 ? "class" : "classes")} in {Namespace}";
            _log.Write($"{Namespace}: {names.Count} classes listed");
        }
        catch (Exception e)
        {
            if (_stop.IsCancellationRequested) return;
            heading.Text = $"Couldn't read {Namespace}: {e.Message}";
            _log.Write($"{Namespace}: read failed: {e}");
        }
    }

    public override void _ExitTree()
    {
        _stop.Cancel();
        Caches.Remove(OS.GetUserDataDir());
    }
}
