// Throwaway engine smoke test for issue #79 (docs/intent/engine-choice.md, "The smoke test"). Not the rewrite.
//
// It logs which renderer, driver and adapter Godot came up on, picks the 3D or the 2D scene from the adapter alone
// (software adapter = 2D), reads WMI through Microsoft.Management.Infrastructure, and measures its own CPU and memory
// in view and then minimised. Everything goes to %LOCALAPPDATA%\CimCity\smoke\smoke-<time>-<pid>.log.
//
// User arguments come after "--":  CimCitySmoke.exe -- --view 60 --min 60 [--force-2d | --force-3d] [--kits <dir>]
//   --fps N      frame cap (default 30)     --still     nothing moves, to measure the idle floor
//   --cache      draw the buildings once into a texture; per frame only that and the cars (2D)
//   --half       render the 2D scene at half resolution and scale it up
//   --no-pause   keep Godot's default when minimised instead of stopping the render loop (statement 52)
//   --keep-templates / --keep-loader   don't free the loaded GLB nodes / don't dispose the GLTF loader objects: the
//                first build did neither and died at exit with heap corruption (0xC0000374)
//   --test <dir> [--os-click]   trial of a test mode for issue #100: run the steps in RunTest, write <dir>/result.json
//                and a screenshot, and exit 0 or 1. drive.ps1 starts it and checks what only an outside process can see.
using Godot;
using Microsoft.Management.Infrastructure;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

public partial class Main : Node
{
    StreamWriter _log;
    string _logDir;
    readonly List<string> _args = new();
    double _viewSecs = 60, _minSecs = 60, _t;
    bool _minimised, _quitting, _shot;
    string _scene = "?", _method = "?", _driver = "?", _adapter = "?", _art = "?";
    // CPU sampling
    readonly Process _me = Process.GetCurrentProcess();
    TimeSpan _lastCpu;
    double _lastSample, _sampleAcc;
    readonly List<double> _cpuView = new(), _cpuMin = new(), _fpsView = new();
    double _wsPeak, _privPeak;
    // WMI
    string _wmiQuery = "not run";
    int _wmiEvents;
    string _wmiSub = "not started";
    IDisposable _subscription;
    CimSession _session;
    // Moving things
    readonly List<(Node2D n, float speed, float minX, float maxX)> _cars2d = new();
    readonly List<(Node3D n, float speed, float minX, float maxX)> _cars3d = new();

    public override void _Ready()
    {
        _args.AddRange(OS.GetCmdlineArgs());
        _args.AddRange(OS.GetCmdlineUserArgs());
        _viewSecs = Num("--view", 60);
        _minSecs = Num("--min", 60);
        Engine.MaxFps = (int)Num("--fps", 30);

        _logDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "CimCity", "smoke");
        Directory.CreateDirectory(_logDir);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        _log = new StreamWriter(Path.Combine(_logDir, $"smoke-{stamp}-{System.Environment.ProcessId}.log")) { AutoFlush = true };

        var v = Engine.GetVersionInfo();
        _method = RenderingServer.GetCurrentRenderingMethod();
        _driver = RenderingServer.GetCurrentRenderingDriverName();
        _adapter = RenderingServer.GetVideoAdapterName();
        Log($"godot={v["string"]} dotnet={System.Environment.Version} os={System.Environment.OSVersion} cores={System.Environment.ProcessorCount}");
        Log($"exe={OS.GetExecutablePath()}");
        Log($"args={string.Join(' ', _args)}");
        Log($"user={System.Environment.UserName} session={Process.GetCurrentProcess().SessionId} rdp={System.Environment.GetEnvironmentVariable("SESSIONNAME")}");
        Log($"method={_method} driver={_driver} adapter=\"{_adapter}\" vendor=\"{RenderingServer.GetVideoAdapterVendor()}\" api={RenderingServer.GetVideoAdapterApiVersion()} type={RenderingServer.GetVideoAdapterType()}");
        Log($"user_data_dir={OS.GetUserDataDir()}");

        bool force2d = Has("--force-2d"), force3d = Has("--force-3d"), relaunched = Has("--relaunched");
        bool software = IsSoftware(_adapter);
        bool want2d = force2d || (!force3d && software);
        Log($"software_adapter={software} force2d={force2d} force3d={force3d} relaunched={relaunched} want2d={want2d}");

        // The rendering method is fixed at launch, so switching it means starting again with the engine flags.
        if (!relaunched && want2d && _method != "gl_compatibility") { Relaunch("gl_compatibility"); return; }
        if (!relaunched && force3d && _method == "gl_compatibility") { Relaunch("forward_plus"); return; }

        if (want2d) Build2D(); else Build3D();
        if (Has("--still")) { _cars2d.Clear(); _cars3d.Clear(); }
        _scene = want2d ? "2D" : "3D";
        Log($"scene={_scene} art={_art} max_fps={Engine.MaxFps} still={Has("--still")} pause_when_minimised={!Has("--no-pause")}");

        _lastCpu = _me.TotalProcessorTime;
        if (Has("--test")) { _viewSecs = 1e9; RunTest(Arg("--test"), software); return; }
        Task.Run(Wmi);
        Task.Run(() =>
        {
            try { Log("driver_info=" + string.Join(" ", OS.GetVideoAdapterDriverInfo())); }
            catch (Exception e) { Log("driver_info failed: " + e.Message); }
        });
    }

    static bool IsSoftware(string adapter) =>
        adapter.Contains("Basic Render", StringComparison.OrdinalIgnoreCase) || adapter.Contains("WARP", StringComparison.Ordinal)
        || adapter.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) || adapter.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase);

    void Relaunch(string method)
    {
        var engine = new List<string> { "--rendering-method", method };
        if (method == "gl_compatibility") { engine.Add("--rendering-driver"); engine.Add(Has("--force-2d") && !IsSoftware(_adapter) ? "opengl3" : "opengl3_angle"); }
        var user = OS.GetCmdlineUserArgs().ToList();
        user.Add("--relaunched");
        var all = engine.Concat(new[] { "--" }).Concat(user).ToArray();
        int pid = OS.CreateProcess(OS.GetExecutablePath(), all);
        Log($"relaunch method={method} pid={pid} args={string.Join(' ', all)}");
        _quitting = true;
        GetTree().Quit();
    }

    // ---------- scenes: Kenney art only (baked sheets from web/brand/art, or the kits' GLBs) ----------

    string ExeDir => Path.GetDirectoryName(OS.GetExecutablePath());

    (ImageTexture tex, List<Rect2> frames) Sheet(string name)
    {
        var dir = Path.Combine(ExeDir, "art");
        var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "art.json")));
        var img = Image.LoadFromFile(Path.Combine(dir, name + ".png"));
        var frames = new List<Rect2>();
        foreach (var f in json.RootElement.GetProperty(name).EnumerateObject())
        {
            var a = f.Value.EnumerateArray().Select(e => e.GetSingle()).ToArray();
            frames.Add(new Rect2(a[0], a[1], a[2], a[3]));
        }
        return (ImageTexture.CreateFromImage(img), frames);
    }

    void Build2D()
    {
        var root = new Node2D();
        AddChild(root);
        var (btex, bframes) = Sheet("city-core-day");
        var (vtex, vframes) = Sheet("veh-day");
        _art = $"sheets city-core-day ({bframes.Count} frames), veh-day ({vframes.Count} frames)";
        var rng = new Random(79);
        bool cache = Has("--cache"), half = Has("--half");
        if (half)
        {
            GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.Viewport;
            GetWindow().ContentScaleSize = new Vector2I(640, 360);
        }
        // 20 x 10 buildings, 50 cars on the streets between the rows. With --cache the buildings are drawn once into a
        // SubViewport and shown as one texture, so a frame is one big quad plus the cars.
        Node2D layer = root;
        var offset = new Vector2(80, 100);
        if (cache)
        {
            var vp = new SubViewport { Size = new Vector2I(2100, 1250), TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
            root.AddChild(vp);
            layer = new Node2D { Position = offset };
            vp.AddChild(layer);
            root.AddChild(new Sprite2D { Texture = vp.GetTexture(), Centered = false, Position = -offset });
        }
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
            {
                var b = new Sprite2D { Texture = new AtlasTexture { Atlas = btex, Region = bframes[rng.Next(bframes.Count)] }, Position = new Vector2(x * 96, y * 110) };
                layer.AddChild(b);
                _buildings.Add(($"building {x},{y}", () => b.GetGlobalTransformWithCanvas().Origin));
            }
        for (int i = 0; i < 50; i++)
        {
            var s = new Sprite2D { Texture = new AtlasTexture { Atlas = vtex, Region = vframes[rng.Next(vframes.Count)] }, Position = new Vector2(rng.Next(0, 1900), (i % 10) * 110 + 55) };
            root.AddChild(s);
            _cars2d.Add((s, 40 + rng.Next(80), -60, 1960));
        }
        float z = half ? 0.31f : 0.62f;
        root.AddChild(new Camera2D { Position = new Vector2(912, 495), Zoom = new Vector2(z, z) });
        _art += $" cache={cache} half={half}";
    }

    void Build3D()
    {
        var root = new Node3D();
        AddChild(root);
        var cam = new Camera3D { Position = new Vector3(20, 28, 42) };
        root.AddChild(cam);
        cam.LookAt(new Vector3(20, 0, 10));
        root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0), ShadowEnabled = true });
        var rng = new Random(79);

        string kits = Arg("--kits") ?? Path.Combine(ExeDir, "kits");
        var glbs = Directory.Exists(kits) ? Directory.GetFiles(kits, "*.glb", SearchOption.AllDirectories) : Array.Empty<string>();
        if (glbs.Length > 0)
        {
            var buildings = glbs.Where(p => Path.GetFileName(p).StartsWith("building", StringComparison.OrdinalIgnoreCase)).Take(30).ToList();
            var cars = glbs.Where(p => new[] { "sedan", "suv", "van", "taxi", "truck", "police", "ambulance" }.Any(k => Path.GetFileName(p).StartsWith(k, StringComparison.OrdinalIgnoreCase))).Take(10).ToList();
            if (buildings.Count == 0) buildings = glbs.Take(30).ToList();
            var sw = Stopwatch.StartNew();
            var bnodes = buildings.Select(LoadGlb).Where(n => n != null).ToList();
            var cnodes = cars.Select(LoadGlb).Where(n => n != null).ToList();
            _art = $"GLB from {kits}: {bnodes.Count} building models, {cnodes.Count} car models, loaded at runtime in {sw.ElapsedMilliseconds} ms";
            for (int y = 0; y < 10; y++)
                for (int x = 0; x < 20; x++)
                {
                    var n = (Node3D)bnodes[rng.Next(bnodes.Count)].Duplicate();
                    n.Position = new Vector3(x * 2.2f, 0, y * 2.6f);
                    root.AddChild(n);
                    _buildings.Add(($"building {x},{y}", () => cam.UnprojectPosition(n.GlobalPosition)));
                }
            for (int i = 0; i < 50 && cnodes.Count > 0; i++)
            {
                var n = (Node3D)cnodes[rng.Next(cnodes.Count)].Duplicate();
                n.Position = new Vector3(rng.Next(0, 44), 0, (i % 10) * 2.6f + 1.3f);
                n.Scale = new Vector3(0.35f, 0.35f, 0.35f);
                n.RotationDegrees = new Vector3(0, 90, 0);
                root.AddChild(n);
                _cars3d.Add((n, 1 + (float)rng.NextDouble() * 2, -2, 46));
            }
            // The templates were only copied, never put in the tree, so nothing else frees them.
            if (!Has("--keep-templates")) foreach (var n in bnodes.Concat(cnodes)) n.Free();
            return;
        }

        // No kits beside the exe: the same baked Kenney sheets as the 2D scene, as billboards in 3D space.
        var (btex, bframes) = Sheet("city-core-day");
        var (vtex, vframes) = Sheet("veh-day");
        _art = $"no GLBs in {kits}; baked sheets as Sprite3D billboards";
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
            {
                var b = new Sprite3D { Texture = new AtlasTexture { Atlas = btex, Region = bframes[rng.Next(bframes.Count)] }, PixelSize = 0.02f, Billboard = BaseMaterial3D.BillboardModeEnum.FixedY, Position = new Vector3(x * 2.2f, 1, y * 2.6f) };
                root.AddChild(b);
                _buildings.Add(($"building {x},{y}", () => cam.UnprojectPosition(b.GlobalPosition)));
            }
        for (int i = 0; i < 50; i++)
        {
            var s = new Sprite3D { Texture = new AtlasTexture { Atlas = vtex, Region = vframes[rng.Next(vframes.Count)] }, PixelSize = 0.015f, Billboard = BaseMaterial3D.BillboardModeEnum.FixedY, Position = new Vector3(rng.Next(0, 44), 0.4f, (i % 10) * 2.6f + 1.3f) };
            root.AddChild(s);
            _cars3d.Add((s, 1 + (float)rng.NextDouble() * 2, -2, 46));
        }
    }

    Node3D LoadGlb(string path)
    {
        var doc = new GltfDocument();
        var st = new GltfState();
        var err = doc.AppendFromFile(path, st);
        if (err != Error.Ok) Log($"glb failed {path}: {err}");
        var node = err == Error.Ok ? doc.GenerateScene(st) as Node3D : null;
        if (!Has("--keep-loader")) { st.Dispose(); doc.Dispose(); }   // else the finaliser may do it after the engine is gone
        return node;
    }

    // ---------- WMI through Microsoft.Management.Infrastructure ----------

    sealed class Watch : IObserver<CimSubscriptionResult>
    {
        readonly Main _m;
        public Watch(Main m) => _m = m;
        public void OnNext(CimSubscriptionResult r)
        {
            System.Threading.Interlocked.Increment(ref _m._wmiEvents);
            var ti = r.Instance?.CimInstanceProperties["TargetInstance"]?.Value as CimInstance;
            _m.Log($"wmi event: process created {ti?.CimInstanceProperties["Name"]?.Value} pid {ti?.CimInstanceProperties["ProcessId"]?.Value}");
        }
        public void OnError(Exception e) { _m._wmiSub = "error: " + e.Message; _m.Log("wmi subscription error: " + e); }
        public void OnCompleted() => _m.Log("wmi subscription completed");
    }

    void Wmi()
    {
        try
        {
            var sw = Stopwatch.StartNew();
            _session = CimSession.Create(null);
            int n = _session.QueryInstances(@"root\cimv2", "WQL", "SELECT ProcessId FROM Win32_Process").Count();
            _wmiQuery = $"ok {n} processes in {sw.ElapsedMilliseconds} ms";
            Log("wmi query " + _wmiQuery);
            _subscription = _session.SubscribeAsync(@"root\cimv2", "WQL", "SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_Process'").Subscribe(new Watch(this));
            _wmiSub = "subscribed";
            Log("wmi subscription started");
            // Something for the subscription to see: a hidden ping that lives about 4 seconds.
            System.Threading.Thread.Sleep(5000);
            using var p = Process.Start(new ProcessStartInfo("ping.exe", "-n 5 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
            p?.WaitForExit(10000);
            Log("wmi test process (ping.exe) started and ended");
        }
        catch (Exception e) { _wmiQuery = "failed: " + e.GetType().Name + ": " + e.Message; Log("wmi failed: " + e); }
    }

    // ---------- frame loop: move cars, sample CPU, minimise, quit ----------

    public override void _Process(double delta)
    {
        if (_quitting) return;
        _t += delta;
        foreach (var (n, speed, minX, maxX) in _cars2d)
        {
            var p = n.Position; p.X += speed * (float)delta; if (p.X > maxX) p.X = minX; n.Position = p;
        }
        foreach (var (n, speed, minX, maxX) in _cars3d)
        {
            var p = n.Position; p.X += speed * (float)delta; if (p.X > maxX) p.X = minX; n.Position = p;
        }

        if (!_shot && _t > 10)
        {
            _shot = true;
            try
            {
                var img = GetViewport().GetTexture().GetImage();
                var file = Path.Combine(_logDir, $"shot-{System.Environment.ProcessId}.png");
                img.SavePng(file);
                Log($"screenshot {file} {img.GetWidth()}x{img.GetHeight()} centre_pixel={img.GetPixel(img.GetWidth() / 2, img.GetHeight() / 2)}");
            }
            catch (Exception e) { Log("screenshot failed: " + e.Message); }
        }

        _sampleAcc += delta;
        if (_t - _lastSample >= 1.0) Sample();

        if (!_minimised && _t >= _viewSecs)
        {
            _minimised = true;
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Minimized);
            if (!Has("--no-pause"))
            {
                // What the real app would do for statement 52: stop drawing, and wake the loop four times a second at most.
                RenderingServer.RenderLoopEnabled = false;
                OS.LowProcessorUsageModeSleepUsec = 250000;
            }
            Log($"minimised at t={_t:F1}s mode={DisplayServer.WindowGetMode()}");
        }
        if (_t >= _viewSecs + _minSecs) Finish();
    }

    // While minimised Godot may stop calling _Process at the full rate, so a sample covers whatever time really passed.
    void Sample()
    {
        _me.Refresh();
        var cpu = _me.TotalProcessorTime;
        double wall = _t - _lastSample;
        double pct = (cpu - _lastCpu).TotalSeconds / wall / System.Environment.ProcessorCount * 100;
        _lastCpu = cpu; _lastSample = _t;
        double ws = _me.WorkingSet64 / 1048576.0, priv = _me.PrivateMemorySize64 / 1048576.0;
        _wsPeak = Math.Max(_wsPeak, ws); _privPeak = Math.Max(_privPeak, priv);
        double fps = Engine.GetFramesPerSecond();
        if (_minimised) _cpuMin.Add(pct);
        else if (_t > 10) { _cpuView.Add(pct); _fpsView.Add(fps); }   // the first 10 s are start-up
        if ((int)_t % 5 == 0)
            Log($"t={_t:F0}s {(_minimised ? "minimised" : "in view")} cpu={pct:F1}% fps={fps:F0} ws={ws:F0}MB private={priv:F0}MB wmi_events={_wmiEvents}");
    }

    void Finish()
    {
        _quitting = true;
        string Avg(List<double> l) => l.Count == 0 ? "n/a" : l.Average().ToString("F1");
        string Max(List<double> l) => l.Count == 0 ? "n/a" : l.Max().ToString("F1");
        double four = System.Environment.ProcessorCount / 4.0;   // statement 51 is measured on a 4-core machine
        Log($"SUMMARY scene={_scene} method={_method} driver={_driver} adapter=\"{_adapter}\" art=\"{_art}\"");
        Log($"SUMMARY cpu_in_view_avg={Avg(_cpuView)}% max={Max(_cpuView)}% (as 4-core share: {(_cpuView.Count == 0 ? 0 : _cpuView.Average() * four):F1}%) fps_avg={Avg(_fpsView)}");
        Log($"SUMMARY cpu_minimised_avg={Avg(_cpuMin)}% max={Max(_cpuMin)}% (as 4-core share: {(_cpuMin.Count == 0 ? 0 : _cpuMin.Average() * four):F1}%)");
        Log($"SUMMARY user_data_dir={OS.GetUserDataDir()} exists={Directory.Exists(OS.GetUserDataDir())} roaming_godot={Directory.Exists(Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "Godot"))} local_godot={Directory.Exists(Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Godot"))}");
        Log($"SUMMARY ws_peak={_wsPeak:F0}MB private_peak={_privPeak:F0}MB cores={System.Environment.ProcessorCount}");
        Log($"SUMMARY wmi_query=\"{_wmiQuery}\" wmi_subscription=\"{_wmiSub}\" wmi_events={_wmiEvents}");
        try { _subscription?.Dispose(); _session?.Dispose(); } catch { }
        GetTree().Quit();
    }

    // ---------- trial test mode (issue #100) ----------

    readonly List<(string name, Func<Vector2> at)> _buildings = new();
    string _selected;
    int _clicks;

    // The app's own click handler: the building nearest the pointer, if one is within 40 px.
    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } m || _buildings.Count == 0) return;
        _clicks++;
        var (name, at) = _buildings.MinBy(b => b.at().DistanceTo(m.Position));
        _selected = at().DistanceTo(m.Position) <= 40 ? name : null;
        Log($"click {m.Position} selects {_selected ?? "nothing"}");
    }

    async void RunTest(string dir, bool software)
    {
        var checks = new List<object>();
        bool all = true;
        void Check(string name, bool ok, string detail) { all &= ok; checks.Add(new { name, ok, detail }); Log($"{(ok ? "PASS" : "FAIL")} {name} ({detail})"); }
        async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        try
        {
            Directory.CreateDirectory(dir);
            await Wait(2);
            var target = _buildings.MinBy(b => b.at().DistanceTo(GetViewport().GetVisibleRect().GetCenter()));
            var p = target.at();
            // For the driver: this process may be a relaunch of the one it started.
            File.WriteAllText(Path.Combine(dir, "started.tmp"), JsonSerializer.Serialize(new { pid = System.Environment.ProcessId, x = (int)p.X, y = (int)p.Y, target = target.name }));
            File.Move(Path.Combine(dir, "started.tmp"), Path.Combine(dir, "started.json"), true);

            Check("scene fits the adapter", Has("--force-2d") || Has("--force-3d") || _scene == (software ? "2D" : "3D"), $"{_scene}, {_method}, {_driver}, {_adapter}");
            var size = DisplayServer.WindowGetSize();
            Check("window is open", DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Minimized && size.X > 0, $"{size.X}x{size.Y}");

            var names = await Task.Run(() => { using var s = CimSession.Create(null); return s.QueryInstances("root", "WQL", "SELECT Name FROM __NAMESPACE").Select(i => (string)i.CimInstanceProperties["Name"].Value).ToList(); });
            Check(@"root\cimv2 is listed", names.Contains("cimv2", StringComparer.OrdinalIgnoreCase), $"{names.Count} namespaces under root");

            var img = GetViewport().GetTexture().GetImage();
            img.SavePng(Path.Combine(dir, "screen.png"));
            var colours = new HashSet<Color>();
            for (int y = 0; y < img.GetHeight(); y += 8) for (int x = 0; x < img.GetWidth(); x += 8) colours.Add(img.GetPixel(x, y));
            Check("the city is drawn, not a blank window", colours.Count > 20, $"{colours.Count} colours sampled");

            // Input fed to the engine: same path as a real click from Godot's input queue on, without the OS part.
            async Task Click(Vector2 at) { foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }); await Wait(0.3); }
            await Click(p);
            Check("a fed click selects the building under it", _selected == target.name, $"{_selected ?? "nothing"}, wanted {target.name}");
            int before = _clicks;
            await Click(new Vector2(3, 3));
            Check("control: a click on empty ground arrives and selects nothing", _clicks == before + 1 && _selected == null, $"{_clicks - before} click, {_selected ?? "nothing"} selected");

            if (Has("--os-click"))
            {
                before = _clicks;
                File.WriteAllText(Path.Combine(dir, "ready-for-click"), "");
                for (int i = 0; i < 60 && _clicks == before; i++) await Wait(0.25);
                Check("a real mouse click selects the building", _clicks > before && _selected == target.name, $"{_clicks - before} click, {_selected ?? "nothing"} selected");
            }
        }
        catch (Exception e) { Check("the run finished", false, e.ToString()); }
        File.WriteAllText(Path.Combine(dir, "result.json"), JsonSerializer.Serialize(new { ok = all, scene = _scene, method = _method, driver = _driver, adapter = _adapter, checks }, new JsonSerializerOptions { WriteIndented = true }));
        _quitting = true;
        GetTree().Quit(all ? 0 : 1);
    }

    // ---------- helpers ----------

    readonly object _lock = new();
    internal void Log(string s)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} {s}";
        lock (_lock) _log?.WriteLine(line);
        GD.Print(line);
    }

    bool Has(string a) => _args.Contains(a);
    string Arg(string a) { int i = _args.IndexOf(a); return i >= 0 && i + 1 < _args.Count ? _args[i + 1] : null; }
    double Num(string a, double d) => double.TryParse(Arg(a), System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
}
