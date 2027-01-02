// The traffic (#88), with a made-up process that does a lot.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    static readonly Reader Working = new(
        (ns, _) => ns == "root" ? ["cimv2"] : [],
        (ns, _) => ns == "root" ? ["One"] : ["Win32_Process", "Win32_Processor", "Win32_LogicalDisk", "Win32_Service", "Win32_NetworkAdapter", .. Enumerable.Range(0, 300).Select(n => "Thing" + n)],
        (_, _, _) => { }, (_, name, _, _) => name.StartsWith("Win32") ? 8 : (int)(Dice.Seed(9, name) % 200));

    // Uses this many processor cores, and reads and writes this much a second.
    static void Work(double cpu, double io)
    {
        var time = Stopwatch.StartNew();
        Main.Processes = () => [new Proc(10, "chrome.exe", DateTime.UnixEpoch, time.Elapsed.TotalSeconds * cpu, (long)(time.Elapsed.TotalSeconds * io))];
    }

    async Task<(Main main, CityView city, Building home)> OpenAtWork()
    {
        var (main, city) = await OpenCityOf(Working);
        var home = Homes(main).Single(b => b.Class == "Win32_Process");
        city.Look(new Vector2(home.At.X, home.At.Y), 24);
        return (main, city, home);
    }

    // Statements 21 and 22: its roads fill, the sign says why, and cars wait at red lights.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ABusyProcessFillsItsRoads(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Work(.35, 12e6);
        var (main, city, home) = await OpenAtWork();
        int Near() => main.Traffic!.Pieces.Count(p => Math.Abs(p.X - home.At.X) < 12 && Math.Abs(p.Y - home.At.Y) < 12);
        for (var i = 0; i < 400 && Near() < 15; i++) await _runner!.AwaitMillis(100);
        AssertThat(Near()).IsGreaterEqual(15);
        city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(home.At.X, home.At.Y), .05f) });
        AssertThat(_runner!.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text").Text).Contains("\nBusy: chrome.exe 3").Contains("% of a core, 12 MB/s");
        await _runner.AwaitMillis(300);
        await Whole($"traffic-{choice}");
        // The crossroads with lights that's nearest, for a while.
        var lights = main.City!.Roads.Where(c => Traffic.HasLights(main.City, c)).OrderBy(c => Math.Abs(c.X - home.At.X) + Math.Abs(c.Y - home.At.Y)).ToList();
        var at = lights[0];
        city.Look(new Vector2(at.X, at.Y), 9);
        bool Waits() => main.Traffic!.Cars.Any(c => !c.AtKerb && c.Waited > .5 && main.Traffic.Where(c) is var (x, y) && Math.Abs(x - at.X) < 1.5 && Math.Abs(y - at.Y) < 1.5);
        for (var i = 0; i < 400 && !Waits(); i++) await _runner.AwaitMillis(100);
        await _runner.AwaitMillis(300);
        await Whole($"traffic-lights-{choice}");
    }

    // The window, with what's drawn over the city.
    async Task Whole(string name)
    {
        await _runner!.Scene().ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var dir = System.IO.Path.Combine(Here(), "out");
        System.IO.Directory.CreateDirectory(dir);
        _runner.Scene().GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"{name}-{Method}.png"));
    }

    [TestCase]
    public async Task WithNothingGoingOnThereIsNoTraffic()
    {
        var (main, city, _) = await OpenAtWork();
        await _runner!.AwaitMillis(5000);
        AssertThat(main.Traffic!.Cars.Count).IsEqual(0);
        AssertThat(city.Moving).IsEqual(0);
    }

    // Statement 51: on a PC without a graphics card the processor draws the map, so a car that moves mustn't cost the whole city again.
    [TestCase]
    public async Task In2DACarThatMovesDoesNotDrawTheCityAgain()
    {
        Main.Settings.Save(Choice.TwoD);
        Work(2, 60e6);
        var (main, city, home) = await OpenAtWork();
        for (var i = 0; i < 400 && main.Traffic!.Cars.Count < 10; i++) await _runner!.AwaitMillis(100);
        await _runner!.AwaitMillis(1500);
        var (drawn, moved, before) = (city.Draws, city.Moves, main.Traffic!.Pieces.ToList());
        await _runner.AwaitMillis(5000);
        AssertThat(city.Moves).IsGreater(moved);   // how often is up to Pace
        AssertThat(main.Traffic.Pieces.SequenceEqual(before)).IsFalse();
        AssertThat(city.Draws).IsEqual(drawn);
        // They're where the map says, also after it has moved.
        foreach (var wide in new[] { 20f, 11f })
        {
            city.Look(new Vector2(home.At.X + 1.5f, home.At.Y - .7f), wide);
            var tile = new Vector2(home.Front.X, home.Front.Y);
            AssertThat((city.Sprites!.Transform * (tile * 96)).DistanceTo(city.On(tile))).IsLess(.5f);
        }
        // Inside a building they're out of the way.
        city.GoIn(home, true, city.SizeOf(home));
        AssertThat(city.Sprites!.Visible).IsFalse();
        city.GoOut();
        await _runner.AwaitMillis(500);
        AssertThat(city.Sprites.Visible).IsTrue();
    }

    // Statement 62: in 2D what moves is in a layer over the picture of the city, and the night has to reach that too. Only the pixels that it draws count.
    [TestCase]
    public async Task In2DTheNightFallsOverWhatMovesToo()
    {
        Main.Settings.Save(Choice.TwoD);
        Work(.35, 12e6);
        var (main, city, home) = await OpenAtWork();
        List<Piece> Near(float x, float y) => [.. main.Traffic!.Pieces.Where(p => Math.Abs(p.X - x) < 5 && Math.Abs(p.Y - y) < 4)];
        for (var i = 0; i < 400 && Near(home.At.X, home.At.Y).Count < 6; i++) await _runner!.AwaitMillis(100);
        var most = main.Traffic!.Pieces.MaxBy(p => Near(p.X, p.Y).Count);   // where the most cars are, wherever the layout puts the building
        city.Look(new Vector2(most.X, most.Y), 14);
        var layer = city.Sprites!.GetChild<Node2D>(0);   // without the lamps, which shine at night
        async Task<List<float>> Seen(bool cars)
        {
            layer.Visible = cars;
            await _runner!.AwaitMillis(100);
            await _runner.Scene().ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var img = _runner.Scene().GetViewport().GetTexture().GetImage();
            var at = (Vector2I)city.GlobalPosition;
            return [.. from y in Enumerable.Range(0, (int)city.Size.Y) from x in Enumerable.Range(0, (int)city.Size.X) select img.GetPixel(at.X + x, at.Y + y).Luminance];
        }
        async Task<float> Cars()
        {
            var own = (await Seen(false)).Zip(await Seen(true)).Where(p => p.Second > p.First + .1f).Select(p => p.Second).ToList();
            Console.WriteLine($"{own.Count} pixels of cars, {own.DefaultIfEmpty().Average():0.00} bright");
            AssertThat(own.Count).IsGreater(50);
            return own.Average();
        }
        var day = await Cars();
        Main.Clock = () => new DateTime(2027, 1, 1, 23, 0, 0);
        for (var i = 0; i < 100 && (city.Day > 0 || city.Fading); i++) await _runner!.AwaitMillis(100);
        await Whole("traffic-night-TwoD");
        AssertThat(await Cars()).IsLess(day * .75f);
    }

    // What statement 51 comes to for what moves. The numbers are in the output: they're the test program's, not the app's.
    [TestCase]
    public async Task TheWindowIsOnlyDrawnWhenSomethingMoves()
    {
        Main.Settings.Save(Choice.TwoD);
        Work(2, 60e6);
        var (main, city, home) = await OpenAtWork();
        city.Look(new Vector2(home.At.X, home.At.Y), 50);
        for (var i = 0; i < 400 && main.Traffic!.Cars.Count < 20; i++) await _runner!.AwaitMillis(100);
        var frames = new List<double>();   // how often the window was drawn, in each of these
        async Task<double> Share(Action? each)
        {
            var drawn = Engine.GetFramesDrawn();
            using var own = Process.GetCurrentProcess();
            var (used, time) = (own.TotalProcessorTime, Stopwatch.StartNew());
            while (time.ElapsedMilliseconds < 5000) { each?.Invoke(); await _runner!.AwaitMillis(100); }
            own.Refresh();
            frames.Add((Engine.GetFramesDrawn() - drawn) / time.Elapsed.TotalSeconds);
            return (own.TotalProcessorTime - used).TotalMilliseconds / time.ElapsedMilliseconds * 100;
        }
        var moves = city.Moves;
        var cars = await Share(null);
        moves = city.Moves - moves;
        main.SetProcess(false);   // no cars, and then only the city itself
        var nothing = await Share(null);
        var draws = city.Draws;
        var whole = await Share(() => city.Look(city.Middle, city.Wide));
        draws = city.Draws - draws;
        Console.WriteLine($"processor, in % of one core: {nothing:F1} with nothing moving, {cars:F1} with {main.Traffic!.Cars.Count} cars drawn {moves / 5.0:F1} times a second, {whole:F1} with the city drawn {draws / 5.0:F1} times a second. The window: {frames[1]:F1}, {frames[0]:F1} and {frames[2]:F1} times a second");
        AssertThat(moves).IsGreater(0);
        AssertThat(frames[1]).IsLess(1.0);
        AssertThat(frames[0]).IsLess(31.0);
    }
}
