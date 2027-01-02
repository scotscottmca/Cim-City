// The app's own Main.tscn, run by GdUnit4Net's scene runner in the Godot editor program, with a window.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

[TestSuite]
[RequireGodotRuntime]
public partial class SceneTest
{
    ISceneRunner? _runner;

    static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    string _dir = "";
    readonly List<string> _restarts = new();
    static string Method => RenderingServer.GetCurrentRenderingMethod();

    // The suite runs once in each renderer. In the 3D one the choice is 3D, and the app is told that it has already restarted, or
    // it would do that on a runner with no GPU.
    [BeforeTest]
    public void UseItsOwnSettings()
    {
        _dir = Directory.CreateTempSubdirectory("cimcity-test-").FullName;
        Main.Settings = new Settings(_dir);
        Main.HasRestarted = Method != "gl_compatibility";
        if (Main.HasRestarted) Main.Settings.Save(Choice.ThreeD);
        _restarts.Clear();
        _fine = 150;
        (Main.Fresh, Main.Lists) = (TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(3));
        Main.Often = TimeSpan.FromSeconds(10);
        Census.Limit = TimeSpan.FromSeconds(5);
        Main.Hurry = 1;
        Main.Processes = () => [];
        Main.Clock = () => new DateTime(2027, 1, 1, 12, 0, 0);
        (Main.Counters, Main.Glance, _cpu, _used) = (MadeUp, Meter.Pace, 5, 40);
        CityView.Hold = 0;
        Main.StandsStill = _ => false;   // Windows Server shows no animations by default
        Main.Wires = new(() => [], () => 0, () => 0, () => new HashSet<int>(), _ => new MemoryStream());
        (Main.Looks, Main.Pace) = (new Looks(), 1);   // nothing is wrong
        Main.Away = _ => false;   // a runner's test window may never have the focus
        Main.Restart = (_, args) => { _restarts.Add(string.Join(" ", args)); return true; };
    }

    [AfterTest]
    public void PutTheReaderBack()
    {
        Main.Reader = Wmi.Reader;
        Main.MachineId = Main.ReadMachineId;
        Main.Away = Main.InBackground;
        Main.Clock = Main.WindowsClock;
        Main.Counters = Meter.Windows;
        Main.Processes = Pulse.Windows;
        Main.Wires = Wiring.Windows;
        Main.StandsStill = city => city.Still;
        Main.Looks = Looks.Windows;
        Engine.MaxFps = 30;
        Directory.Delete(_dir, true);
    }

    // A made-up device, for what this one may not have: a denied namespace, a failed one and a denied class.
    static readonly Reader Fake = new(
        (ns, _) => ns == "root" ? ["good", "locked", "broken"] : [],
        (ns, _) => ns switch
        {
            @"root\locked" => throw new UnauthorizedAccessException("no entry"),
            @"root\broken" => throw new InvalidOperationException("the planned reason"),
            _ => ["Denied", "Failed", "Fine"]
        },
        (_, name, _) =>
        {
            if (name == "Denied") throw new UnauthorizedAccessException("not for you");
            if (name == "Failed") throw new InvalidOperationException("the provider said no");
        },
        (_, name, _, _) => name switch { "Fine" => _fine, "Denied" => throw new UnauthorizedAccessException("not for you"), _ => throw new InvalidOperationException("the provider said no") });
    static int _fine;   // how many instances of it there are

    // Loads the scene and waits until the heading says something other than that it's reading.
    async Task<(string heading, List<TreeItem> towns)> Open(int seconds = 90)
    {
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        var heading = _runner.Scene().GetNode<Label>("%Heading");
        for (int i = 0; i < seconds * 10 && (heading.Text == "" || heading.Text.StartsWith("Reading")); i++) await _runner.AwaitMillis(100);
        return (heading.Text, List.GetRoot().GetChildren().ToList());
    }

    // A class's row has the friendly name first and the raw one underneath.
    static string Raw(TreeItem row) => row.GetText(0).Split('\n')[^1];

    Tree List => _runner!.Scene().GetNode<Tree>("%Region");

    [TestCase]
    public async Task TheWindowListsEveryNamespaceAndItsClasses()
    {
        var (heading, towns) = await Open();
        var want = await Region.Read(Wmi.Reader, _ => { }, TimeSpan.FromSeconds(60), CancellationToken.None);
        AssertThat(want.Count).IsGreater(20);
        AssertThat(string.Join("\n", towns.Select(t => $"{t.GetText(0)} {t.GetChildCount()}")))
            .IsEqual(string.Join("\n", want.Select(t => $"{t.Path} {t.Classes.Count}")));
        AssertThat(heading.StartsWith($"{want.Sum(t => t.Classes.Count):N0} classes in {want.Count:N0} namespaces")).IsTrue();
        var cimv2 = towns.Single(t => t.GetText(0).Equals(@"root\cimv2", StringComparison.OrdinalIgnoreCase));
        AssertThat(cimv2.GetChildren().Any(c => c.GetText(0) == "Processes Factory\nWin32_Process")).IsTrue();
    }

    // The log gets the plan's fingerprint, and never the machine ID.
    [TestCase]
    public async Task TheCityIsLaidOutForThisDevice()
    {
        const string id = "0f8fad5b-d9cb-469f-a165-70867728950e";
        Main.Reader = Fake;
        Main.MachineId = () => id;
        await Open(10);
        var main = (Main)_runner!.Scene();
        for (var i = 0; i < 100 && main.City == null; i++) await _runner.AwaitMillis(100);
        AssertThat(string.Join(" ", main.City!.Settlements.Select(s => s.Town.Path))).IsEqual("root root\\broken root\\good root\\locked");
        AssertThat(main.City.Fingerprint()).IsEqual(CityMap.Lay(main.City.Settlements.Select(s => s.Town).ToList(), Dice.Device(id)).Fingerprint());
        var log = File.ReadAllText(Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "CimCity", "app.log"));
        AssertThat(log.Contains(main.City.Fingerprint())).IsTrue();
        AssertThat(log.Contains(id, StringComparison.OrdinalIgnoreCase)).IsFalse();
    }

    // Opens the made-up device and waits until its city is drawn and counted.
    Task<(Main main, CityView city)> OpenCity() => OpenCityOf(Fake);

    async Task<(Main main, CityView city)> OpenCityOf(Reader reader)
    {
        Main.Reader = reader;
        Main.MachineId = () => "0f8fad5b-d9cb-469f-a165-70867728950e";
        await Open(10);
        var (main, city) = ((Main)_runner!.Scene(), _runner.Scene().GetNode<CityView>("%City"));
        for (var i = 0; i < 200 && (city.Pieces == 0 || Homes(main).Any(b => main.Residents(b) == "Not counted yet")); i++) await _runner.AwaitMillis(100);
        await _runner.AwaitMillis(1500);   // buildings change size once a second
        return (main, city);
    }

    static IEnumerable<Building> Homes(Main main) => main.City!.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings);

    static Image Shot(CityView city, string name)
    {
        var img = city.Texture.GetImage();
        Directory.CreateDirectory(Path.Combine(Here(), "out"));
        img.SavePng(Path.Combine(Here(), "out", $"{name}-{Method}.png"));
        return img;
    }

    static int Colours(Image img)
    {
        var colours = new HashSet<Color>();
        for (int y = 0; y < img.GetHeight(); y += 2) for (int x = 0; x < img.GetWidth(); x += 2) colours.Add(img.GetPixel(x, y));
        return colours.Count;
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ItsBuildingsHaveTheSizeOfTheirClassAndSayWhatTheyAre(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city) = await OpenCity();
        foreach (var b in Homes(main)) AssertThat(city.SizeOf(b)).IsEqual(b.Class == "Fine" ? Art.Size(150) : 0);
        var fine = Homes(main).First(b => b.Class == "Fine");
        city.Look(new Vector2(fine.At.X, fine.At.Y), 12);
        await _runner!.AwaitMillis(300);
        // The pointer at half the building's height, as a user would point at it.
        var at = city.On(new Vector2(fine.At.X, fine.At.Y), Art.Models[Art.Building("Fine", Art.Size(150))].Height / 2);
        AssertThat(city.At(at) == fine).IsTrue();
        city._GuiInput(new InputEventMouseMotion { Position = at });
        var sign = _runner.Scene().GetNode<Control>("%Sign");
        AssertThat(sign.Visible).IsTrue();
        AssertThat(sign.GetNode<Label>("Text").Text).StartsWith($"{Names.Friendly("Fine")}\nFine\nroot").EndsWith("150 instances\nClick to go inside");
        Shot(city, $"building-{choice}");
    }

    // Statement 13: a crew comes, the building changes while they work, and they leave.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ACrewComesWhenItsClassGrows(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.Fresh = TimeSpan.FromMilliseconds(200);
        var (main, city) = await OpenCity();
        var fine = Homes(main).First(b => b.Class == "Fine");
        city.Look(new Vector2(fine.At.X, fine.At.Y), 10);
        AssertThat(city.Moving).IsEqual(0);   // the first count isn't a change
        _fine = 3000;
        for (var i = 0; i < 400 && city.Moving < 5; i++) await _runner!.AwaitMillis(100);
        AssertThat(city.Moving).IsGreaterEqual(5);   // a truck, and what it puts out
        AssertThat(city.SizeOf(fine)).IsEqual(Art.Size(150));
        await _runner!.AwaitMillis(300);
        Shot(city, $"crew-{choice}");
        for (var i = 0; i < 400 && city.Moving > 0; i++) await _runner.AwaitMillis(100);
        AssertThat(city.Moving).IsEqual(0);
        AssertThat(city.SizeOf(fine)).IsEqual(Art.Size(3000));
        Shot(city, $"after-crew-{choice}");
    }

    // Statement 52: minimised or in the background, nothing is drawn, nothing is read and nothing moves. Back again, it all goes on.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task InTheBackgroundNothingIsDrawnOrRead(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        (Main.Fresh, Census.Limit) = (TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(5));
        var counts = 0;
        var (main, city) = await OpenCityOf(Fake with { Count = (ns, name, most, stop) => { Interlocked.Increment(ref counts); return Fake.Count(ns, name, most, stop); } });
        var fine = Homes(main).First(b => b.Class == "Fine");
        city.Look(new Vector2(fine.At.X, fine.At.Y), 10);
        _fine = 3000;
        for (var i = 0; i < 400 && city.Moving == 0; i++) await _runner!.AwaitMillis(100);
        AssertThat(city.Moving).IsGreater(0);   // a crew is on its way, so there's something to draw
        Main.Away = _ => true;
        await _runner!.AwaitMillis(1500);       // what had begun is finished
        var (drawn, moved, read, frames) = (city.Draws, city.Moves, counts, Engine.GetFramesDrawn());
        await _runner.AwaitMillis(3000);
        AssertThat(city.Draws).IsEqual(drawn);
        AssertThat(city.Moves).IsEqual(moved);
        AssertThat(Engine.GetFramesDrawn() - frames).IsLessEqual(1);   // the window isn't either
        AssertThat(counts).IsEqual(read);
        AssertThat(Engine.MaxFps).IsLessEqual(5);
        Main.Away = _ => false;
        await _runner.AwaitMillis(2000);
        AssertThat(city.Moves).IsGreater(moved);   // in 2D the city itself isn't drawn again for that
        if (choice == "ThreeD") AssertThat(city.Draws).IsGreater(drawn);
        AssertThat(counts).IsGreater(read);
        AssertThat(Engine.MaxFps).IsEqual(30);
    }

    // Statement 17: a fence or roadworks on the map, and the reason under the pointer.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task WhatCannotBeReadIsClosedOffOnTheMap(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city) = await OpenCity();
        var text = _runner!.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text");
        string Sign(Cell c)
        {
            city.Look(new Vector2(c.X, c.Y), 10);
            city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(c.X, c.Y), .05f) });
            return text.IsVisibleInTree() ? text.Text : "";
        }
        AssertThat(Sign(Homes(main).First(b => b.Class == "Denied").At)).EndsWith("Fenced off: you don't have permission\nnot for you\nClick to see its properties");
        await _runner.AwaitMillis(300);
        Shot(city, $"fence-{choice}");
        AssertThat(Sign(Homes(main).First(b => b.Class == "Failed").At)).EndsWith("Roadworks. Couldn't read: an error\nthe provider said no\nClick to see its properties");
        await _runner.AwaitMillis(300);
        Shot(city, $"roadworks-{choice}");
        foreach (var (path, says) in new[] { (@"root\locked", "Fenced off: you don't have permission\nno entry"), (@"root\broken", "Roadworks. Couldn't read: an error\nthe planned reason") })
        {
            var place = main.City!.Settlements.First(s => s.Town.Path == path);
            AssertThat(Sign(place.Districts[0].Parks[0])).IsEqual($"{path}\n{says}");
            await _runner.AwaitMillis(300);
            Shot(city, $"{path[5..]}-{choice}");
        }
        AssertThat(Homes(main).Count(b => city.MarkOf(b) == Mark.Fence)).IsEqual(2);
        AssertThat(Homes(main).Count(b => city.MarkOf(b) == Mark.Roadworks)).IsEqual(2);
    }

    // Every kind of ground shows its own colour, where the plan says it is.
    [TestCase]
    public async Task TheCityIsDrawnWhereThePlanSays()
    {
        var (main, city) = await OpenCity();
        var plan = main.City!;
        var road = plan.Roads.First(c => Cell.Ways.All(w => !Homes(main).Any(b => b.At == c + w)) && Scenery.Road(plan, c).Model == Art.Of("road-straight"));
        city.Look(new Vector2(road.X, road.Y), 14);
        await _runner!.AwaitMillis(300);
        var img = Shot(city, "plan");
        AssertThat(Colours(img)).IsGreater(20);
        Color Pixel(Vector2 tile) { var p = city.On(tile) / city.Size * img.GetSize(); return img.GetPixel((int)p.X, (int)p.Y); }
        var tarmac = Pixel(new Vector2(road.X + .2f, road.Y + .2f));
        AssertThat(Math.Abs(tarmac.G - tarmac.B) < .12f && tarmac.G < .65f).IsTrue();
        var open = Enumerable.Range(-6, 13).SelectMany(x => Enumerable.Range(-3, 7).Select(y => road + new Cell(x, y)))
            .First(c => !plan.Roads.Contains(c) && Cell.Ways.All(w => !Homes(main).Any(b => b.At == c + w)) && !plan.Settlements.SelectMany(s => s.Districts).Any(d => d.Parks.Contains(c) || d.Buildings.Any(b => b.At == c)));
        var grass = Pixel(new Vector2(open.X, open.Y));
        AssertThat(grass.G > grass.R && grass.G > grass.B + .1f).IsTrue();
    }

    // Two road tiles side by side are one road: no line where they meet, wherever that falls between the picture's pixels.
    [TestCase]
    public async Task TheTilesOfARoadJoinWithoutALine()
    {
        var (main, city) = await OpenCity();
        var plan = main.City!;
        bool Straight(Cell c) => plan.Roads.Contains(c) && Scenery.Road(plan, c) is { Turn: 0 or 2 } p && p.Model == Art.Of("road-straight");
        var road = plan.Roads.First(c => Straight(c) && Straight(c + new Cell(1, 0)));
        var worst = 0f;
        foreach (var (wide, shift) in new[] { 9f, 12f, 14f, 23f, 31f }.SelectMany(w => Enumerable.Range(0, 6).Select(s => (w, s * w / 2460))))
        {
            city.Look(new Vector2(road.X + .5f + shift, road.Y), wide);
            await _runner!.AwaitMillis(120);
            var img = city.Texture.GetImage();
            Color At(float x) { var p = city.On(new Vector2(road.X + x, road.Y + .15f)) / city.Size * img.GetSize(); return img.GetPixel((int)p.X, (int)p.Y); }
            var middle = At(0);
            for (var x = -.2f; x <= 1.2f; x += .01f) worst = Math.Max(worst, Math.Abs(At(x).G - middle.G));
        }
        AssertThat(worst).IsLess(.04f);
    }

    // The grass is the same green in 3D as in 2D and in either renderer, give or take: not washed out by the light.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheGrassIsAsGreenAsItsPaint(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city) = await OpenCity();
        city.Look(new Vector2(-1000, -1000), 10);
        await _runner!.AwaitMillis(300);
        var (seen, paint) = (city.Texture.GetImage().GetPixel(3, 3), new Color(Art.Models[Art.Of("grass")].Paint?["grass"] ?? Biggest("grass")));
        AssertThat(Math.Max(Math.Max(Math.Abs(seen.R - paint.R), Math.Abs(seen.G - paint.G)), Math.Abs(seen.B - paint.B))).IsLess(.06f);
    }

    // The biggest colour of a model that wears a picture, from its record.
    static string Biggest(string model) => System.Text.Json.JsonDocument.Parse(Art.File("models.json")).RootElement.EnumerateArray()
        .First(m => m.GetProperty("name").GetString() == model).GetProperty("colours")[0].GetProperty("hex").GetString()!;

    // The first time that a kind of thing moves, all of it is drawn.
    [TestCase]
    public async Task WhatMovesIsDrawnFromItsFirstFrame()
    {
        Main.Settings.Save(Choice.ThreeD);
        var (_, city) = await OpenCity();
        city.Look(city.Middle, 20);
        city.Move([new Piece(Art.Of("truck"), 0, city.Middle.X, city.Middle.Y), new Piece(Art.Of("cone"), 0, city.Middle.X, city.Middle.Y), new Piece(Art.Of("cone"), 0, city.Middle.X + 1, city.Middle.Y)], 1);
        AssertThat(city.Drawn).IsEqual(3);
    }

    // Leaves are pictures on flat squares: what isn't leaf has to be see-through, from both sides. Kenney's trees, in a build without the licensed models, have none.
    [TestCase]
    public async Task LeavesAreCutOut()
    {
        Main.Settings.Save(Choice.ThreeD);
        var (_, city) = await OpenCity();
        foreach (var n in Enumerable.Range(0, Art.Models.Count))
        {
            var paint = (BaseMaterial3D)city.MeshOf(n).SurfaceGetMaterial(0);
            AssertThat(paint.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor).IsEqual(Art.Models[n].Cut);
            if (!Art.Models[n].Cut) continue;
            AssertThat(paint.CullMode == BaseMaterial3D.CullModeEnum.Disabled).IsTrue();
            AssertThat(paint.TextureFilter == BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps).IsTrue();   // or leaves glitter from far away
        }
    }

    // A model can bring its own simpler versions. They're levels of the one mesh: none of them is drawn along with the model.
    [TestCase]
    public async Task ModelsAreDrawnSimplerFromFarAway()
    {
        Main.Settings.Save(Choice.ThreeD);
        var (_, city) = await OpenCity();
        foreach (var n in Enumerable.Range(0, Art.Models.Count).Where(n => Art.Models[n].Far is { Length: > 0 }))
        {
            var mesh = city.MeshOf(n);
            AssertThat(mesh.GetSurfaceCount()).IsEqual(1);
            var levels = RenderingServer.MeshGetSurface(mesh.GetRid(), 0)["lods"].AsGodotArray<Godot.Collections.Dictionary>();
            AssertThat(levels.Count).IsEqual(Art.Models[n].Far!.Length);
        }
    }

    [TestCase]
    public async Task TheUserCanMoveAroundInIt()
    {
        var (main, city) = await OpenCity();
        city.Look(city.Middle, 20);
        var (middle, wide) = (city.Middle, city.Wide);
        var at = city.Size / 2 + new Vector2(60, 40);
        var under = city.Ground(at);
        city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = at });
        AssertThat(city.Wide).IsLess(wide);
        AssertThat(city.Ground(at).DistanceTo(under)).IsLess(.05f);   // the pointer's place stays under it
        city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at });
        city._GuiInput(new InputEventMouseMotion { Position = at + new Vector2(30, 20) });
        AssertThat(city.Ground(at + new Vector2(30, 20)).DistanceTo(under)).IsLess(.05f);
        city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at });
        middle = city.Middle;
        city._GuiInput(new InputEventMouseMotion { Position = at });
        AssertThat(city.Middle.DistanceTo(middle)).IsLess(.001f);
        city._GuiInput(new InputEventKey { Keycode = Key.Right, Pressed = true });
        AssertThat(city.Middle.X).IsGreater(middle.X);
        // Choosing a class in the list goes to its building.
        var row = List.GetRoot().GetChildren().First(t => t.GetText(0) == @"root\good").GetChildren().First(c => Raw(c) == "Fine");
        row.Select(0);
        await _runner!.AwaitMillis(200);
        var home = main.City!.Settlements.First(s => s.Town.Path == @"root\good").Districts.SelectMany(d => d.Buildings).First(b => b.Class == "Fine").At;
        AssertThat(city.Middle.DistanceTo(new Vector2(home.X, home.Y))).IsLess(.01f);
    }

    // This device's own city, from close by and from far away, and how long a moving view takes to draw.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ThisDevicesCityIsDrawnInTime(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        await Open();
        var city = _runner!.Scene().GetNode<CityView>("%City");
        for (var i = 0; i < 200 && city.Pieces == 0; i++) await _runner.AwaitMillis(100);
        AssertThat(city.Pieces).IsGreater(1000);
        foreach (var wide in new[] { 16f, 50f, 150f, 10000f })
        {
            city.Look(city.Middle, wide);
            await _runner.AwaitMillis(400);
            var time = System.Diagnostics.Stopwatch.StartNew();
            var frames = Method == "forward_plus" ? 3 : choice == "ThreeD" ? 8 : 20;   // the app never uses Forward+ without a graphics card: it's that slow
            for (var n = 0; n < frames; n++)
            {
                city.Look(city.Middle + new Vector2(n % 2 == 0 ? .5f : -.5f, 0), city.Wide);
                await _runner.AwaitIdleFrame();
            }
            Console.WriteLine($"moving view, {choice}, {city.Wide:F0} tiles wide, {Method} on {RenderingServer.GetVideoAdapterName()}: {time.Elapsed.TotalMilliseconds / frames:F0} ms a frame");
            await _runner.AwaitMillis(400);
            AssertThat(Colours(Shot(city, $"device-{choice}-{(wide > 1000 ? "all" : wide)}"))).IsGreater(50);
        }
    }

    // Statement 6: the friendly name with the raw one underneath, in the list and on the sign, with room for both.
    [TestCase]
    public async Task EveryPlaceThatNamesAClassShowsBothNames()
    {
        var (main, city) = await OpenCity();
        var good = List.GetRoot().GetChildren().First(t => t.GetText(0) == @"root\good");
        good.Collapsed = false;
        var row = good.GetChildren().First(c => Raw(c) == "Fine");
        row.Select(0);
        await _runner!.AwaitMillis(300);
        AssertThat(row.GetText(0)).IsEqual("Fines Hall\nFine");
        AssertThat(List.GetItemAreaRect(row).Size.Y).IsGreater(List.GetItemAreaRect(good).Size.Y * 1.5f);
        var fine = Homes(main).First(b => b.Class == "Fine" && city.Middle.DistanceTo(new Vector2(b.At.X, b.At.Y)) < .1f);
        city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(fine.At.X, fine.At.Y), .3f) });
        await _runner.AwaitMillis(300);
        AssertThat(_runner.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text").Text).IsEqual("Fines Hall\nFine\nroot\\good, Civic Centre\n150 instances\nClick to go inside");
        _runner.Scene().GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Here(), "out", $"names-{Method}.png"));
    }

    // ---------- search and "go direct" (#86) ----------

    Finder Finder => _runner!.Scene().GetNode<Finder>("%Finder");
    LineEdit Box => _runner!.Scene().GetNode<LineEdit>("%Search");
    string SignText => _runner!.Scene().GetNode<Control>("%Sign") is { Visible: true } sign ? sign.GetNode<Label>("Text").Text : "";

    // A key as the window gets it, so that whatever has the focus answers.
    async Task Press(Key key, bool ctrl = false, char typed = '\0')
    {
        foreach (var down in new[] { true, false })
        {
            _runner!.Scene().GetViewport().PushInput(new InputEventKey { Keycode = key, CtrlPressed = ctrl, Unicode = typed, Pressed = down });
            await _runner.AwaitIdleFrame();
        }
    }

    async Task Type(string text) { foreach (var c in text) await Press(Key.None, false, c); }

    static string Says(Control row) => string.Join("|", row.FindChildren("*", "Label", true, false).Select(l => ((Label)l).Text));
    static Button Direct(Control row) => (Button)row.FindChild("Direct", true, false);
    static Button TourOf(Control row) => (Button)row.FindChild("Tour", true, false);

    // Statements 29 and 30: by either name, in every namespace, with both ways there on every result.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ASearchFindsAClassInEveryNamespace(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        await OpenCity();
        AssertThat(Finder.IsVisibleInTree()).IsFalse();
        await Press(Key.F, true);
        await Type("fines hall");
        AssertThat(List.IsVisibleInTree()).IsFalse();
        AssertThat(string.Join("\n", Finder.Rows.Select(Says))).IsEqual("Fines Hall|Fine|root, Civic Centre\nFines Hall|Fine|root\\good, Civic Centre");
        AssertThat(Finder.GetNode<Label>("%Found").Text).IsEqual("2 classes");
        foreach (var row in Finder.Rows) AssertThat(Direct(row).IsVisibleInTree() && TourOf(row).IsVisibleInTree()).IsTrue();
        await _runner!.AwaitMillis(300);
        ShotOfAll($"search-{choice}");
        var side = Finder.GetGlobalRect().Grow(1);
        foreach (var row in Finder.Rows) AssertThat(side.Encloses(row.GetGlobalRect()) && row.GetGlobalRect().Encloses(Direct(row).GetGlobalRect())).IsTrue();
        await Type("x");
        AssertThat(Finder.Rows.Count).IsEqual(0);
        AssertThat(Finder.GetNode<Label>("%Found").Text).IsEqual("No class has that in its name");
        // Escape puts the list back.
        await Press(Key.Escape);
        AssertThat(Finder.IsVisibleInTree() || Box.Text != "").IsFalse();
        AssertThat(List.IsVisibleInTree()).IsTrue();
    }

    // Statement 34: there's no flight, not even where there would be one.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task GoingDirectSkipsTheFlight(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city, home, at) = await OpenAtTheDisks(WithDisks(4));
        // Control: with a graphics card, a click does fly.
        city.Flies = choice == "ThreeD";
        Click(city, at);
        var far = city.Distance;
        await WaitInside(4);
        AssertThat(city.Distance < far * .9f).IsEqual(city.Flies);
        Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();

        city.Look(city.Middle + new Vector2(8, 5), 30);
        await Press(Key.F, true);
        await Type("logicaldisk");
        Direct(Finder.Rows.Single()).EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(city.Indoors).IsTrue();   // in the same frame
        far = city.Distance;
        AssertThat(city.Middle.DistanceTo(new Vector2(home.At.X, home.At.Y))).IsLess(.01f);
        for (var i = 0; i < 100 && Indoors.Rows.Count < 4; i++) await _runner!.AwaitIdleFrame();
        AssertThat(city.Open).IsTrue();
        AssertThat(Math.Abs(city.Distance / far - 1)).IsLess(.05f);
        AssertThat(Finder.IsVisibleInTree() || List.IsVisibleInTree()).IsFalse();
        await _runner!.AwaitMillis(300);
        ShotOfAll($"direct-{choice}");
    }

    // The done-when list's "with the keyboard alone": Enter takes the first result, and the arrow keys reach the others.
    [TestCase]
    public async Task SearchWorksWithTheKeyboardAlone()
    {
        Main.Settings.Save(Travel.Direct);
        var (main, city, _, _) = await OpenAtTheDisks(WithDisks(4));
        await Press(Key.F, true);
        AssertThat(Box.HasFocus() && Box.IsEditing()).IsTrue();
        await Type("disk");
        await Press(Key.Enter);
        await WaitInside(4);
        // From inside one building straight to another.
        await Press(Key.F, true);
        await Type("fine");
        AssertThat(Indoors.IsVisibleInTree()).IsFalse();
        await Press(Key.Escape);
        AssertThat(Indoors.IsVisibleInTree() && city.Indoors).IsTrue();   // nothing was chosen, so the user is still there
        await Press(Key.F, true);
        await Type("i");   // in both names
        AssertThat(Finder.Rows.Count).IsEqual(2);
        await Press(Key.Down);
        AssertThat(Direct(Finder.Rows[0]).HasFocus()).IsTrue();
        await Press(Key.Down);
        AssertThat(TourOf(Finder.Rows[0]).HasFocus()).IsTrue();
        await Press(Key.Down);
        AssertThat(Direct(Finder.Rows[1]).HasFocus()).IsTrue();
        await Press(Key.Up);
        await Press(Key.Up);
        await Press(Key.Up);
        AssertThat(Box.HasFocus()).IsTrue();
        await Press(Key.Down);
        await Press(Key.Down);
        await Press(Key.Down);
        await Press(Key.Enter);
        var fine = Homes(main).First(b => b.Class == "Fine").At;
        AssertThat(city.Middle.DistanceTo(new Vector2(fine.X, fine.Y))).IsLess(.01f);
        AssertThat(city.Indoors && !Finder.IsVisibleInTree()).IsTrue();
    }

    // Nobody can be shown, so its building stays shut, and the panel says why.
    [TestCase]
    public async Task GoingDirectToAClosedClassStopsAtItsPanel()
    {
        var (main, city) = await OpenCity();
        foreach (var (name, says) in new[] { ("Denied", "Fenced off: you don't have permission\nnot for you"), ("Failed", "Roadworks. Couldn't read: an error\nthe provider said no") })
        {
            await Press(Key.F, true);
            await Type(name);
            Direct(Finder.Rows[1]).EmitSignal(BaseButton.SignalName.Pressed);
            var b = Homes(main).First(b => b.Class == name && city.Middle.DistanceTo(new Vector2(b.At.X, b.At.Y)) < .01f);
            AssertThat(main.City!.Settlements.First(s => s.Town.Path == @"root\good").Districts.SelectMany(d => d.Buildings).Contains(b)).IsTrue();
            await StaysShut(name, says);
            AssertThat(Indoors.GetNode<Label>("%Where").Text).IsEqual($"{name} in root\\good");
        }
    }

    // The panel of a class whose building doesn't open, and why it doesn't.
    async Task StaysShut(string name, string why)
    {
        for (var i = 0; i < 200 && (!City.Indoors || Indoors.GetNode<Label>("%Says").Visible); i++) await _runner!.AwaitMillis(50);
        AssertThat(City.Indoors && !City.Furnished && Indoors.IsVisibleInTree()).IsTrue();
        AssertThat(List.IsVisibleInTree()).IsFalse();
        AssertThat(Indoors.GetNode<Label>("%Class").Text).IsEqual(Names.Friendly(name));
        AssertThat(Indoors.GetNode<Label>("%Key").Text).IsEqual($"In the building: it stays shut. {why}");
        AssertThat(Indoors.Rows.Count + Indoors.Signs.Count).IsEqual(0);
        AssertThat(Indoors.GetNode<Control>("%Ask").IsVisibleInTree() || NewsIsUp).IsFalse();
    }
    bool NewsIsUp => Indoors.GetNode<Control>("%News").IsVisibleInTree();

    // Counting every class takes minutes. The one the user goes to is counted next, and then they're inside, unless they've moved on.
    [TestCase(false)]
    [TestCase(true)]
    public async Task AClassThatIsNotCountedYetOpensOnceItIs(bool moved)
    {
        using var go = new ManualResetEventSlim();
        Main.Settings.Save(Travel.Direct);
        Census.Limit = TimeSpan.FromSeconds(30);
        Main.Reader = WithDisks(4) with { Count = (_, _, _, _) => { go.Wait(20000); return 4; } };
        Main.MachineId = () => "0f8fad5b-d9cb-469f-a165-70867728950e";
        await Open(10);
        for (var i = 0; i < 100 && !Box.Editable; i++) await _runner!.AwaitMillis(100);
        await Press(Key.F, true);
        await Type("disk");
        await Press(Key.Enter);
        AssertThat(City.Indoors).IsFalse();
        AssertThat(SignText).EndsWith("Not counted yet");
        if (moved) City.Look(City.Middle + new Vector2(3, 0), City.Wide);
        go.Set();
        if (!moved) { await WaitInside(4); return; }
        for (var i = 0; i < 100 && Homes((Main)_runner!.Scene()).Any(b => ((Main)_runner.Scene()).Residents(b) == "Not counted yet"); i++) await _runner.AwaitMillis(100);
        await _runner!.AwaitMillis(300);
        AssertThat(City.Indoors).IsFalse();
    }

    // Some classes are in every namespace. They're shown a page at a time, and all of them can be reached.
    [TestCase]
    public async Task ManyResultsComeAPageAtATime()
    {
        Main.Reader = Fake with { Namespaces = (_, _) => [], Classes = (_, _) => [.. Enumerable.Range(100, Finder.Page * 2 + 5).Select(n => $"Thing_{n}")] };
        await OpenCityOf(Main.Reader);
        await Press(Key.F, true);
        await Type("thing");
        AssertThat(Finder.GetNode<Label>("%Found").Text).IsEqual($"{Finder.Page * 2 + 5} classes");
        var more = Finder.GetNode<Button>("%MoreFound");
        foreach (var n in new[] { Finder.Page, Finder.Page * 2, Finder.Page * 2 + 5 })
        {
            AssertThat(Finder.Rows.Count).IsEqual(n);
            AssertThat(more.Visible).IsEqual(n < Finder.Page * 2 + 5);
            if (more.Visible) more.EmitSignal(BaseButton.SignalName.Pressed);
        }
        AssertThat(Finder.Rows.Select(r => Says(r)).Distinct().Count()).IsEqual(Finder.Page * 2 + 5);
    }

    // ---------- the taxi tour (#86) ----------

    Control Trip => _runner!.Scene().GetNode<Control>("%Trip");
    string TripSays => string.Join("|", Trip.FindChildren("*", "Label", true, false).Select(l => ((Label)l).Text));

    // The made-up device with the disks in one namespace of its own.
    static Reader Apart(int counted) => WithDisks(counted) with
    {
        Namespaces = (ns, _) => ns == "root" ? ["apart", "other"] : [],
        Classes = (ns, _) => ns == @"root\apart" ? ["Win32_LogicalDisk", "Win32_Volume", "Win32_DiskDrive", "Win32_DiskPartition", "Fine"] : ["Fine", "Thing"]
    };

    async Task Search(string text) { await Press(Key.F, true); await Type(text); }

    async Task Until(Func<bool> so, int seconds = 40) { for (var i = 0; i < seconds * 60 && !so(); i++) await _runner!.AwaitIdleFrame(); AssertThat(so()).IsTrue(); }

    // The first time, Enter takes the tour (statement 31). It stops four times, each with its sign, and then the user is inside.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheTourStopsFourTimesAndGoesIn(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city, home, _) = await OpenAtTheDisks(Apart(4));
        AssertThat(Trip.IsVisibleInTree()).IsFalse();
        await Search("logicaldisk");
        await Press(Key.Enter);
        AssertThat(main.Tour != null && Trip.IsVisibleInTree() && !Finder.IsVisibleInTree()).IsTrue();
        AssertThat(TripSays).IsEqual("Taxi to Logical Disks Warehouse|root|›|root\\apart|›|Storage|›|Logical Disks Warehouse");
        var stops = main.Tour!.Stops;
        AssertThat(stops.Count).IsEqual(4);
        string[] signs = ["root\nThe top of WMI: 3 namespaces, 9 classes", "root\\apart\n5 classes in 2 districts", "Storage\n4 classes", "Logical Disks Warehouse\nWin32_LogicalDisk"];
        var time = System.Diagnostics.Stopwatch.StartNew();
        for (var n = 0; n < 4; n++)
        {
            await Until(() => main.Tour == null || main.Riding >= stops[n].From + .2);
            AssertThat(main.Tour != null).IsTrue();
            await _runner!.AwaitIdleFrame();
            AssertThat(city.Sight.Visible).IsTrue();
            AssertThat(city.Sight.Text).IsEqual(signs[n]);
            AssertThat(new Rect2(Vector2.Zero, city.Size).Encloses(city.Sight.GetRect())).IsTrue();
            AssertThat(city.Middle.DistanceTo(new Vector2(stops[n].At.X, stops[n].At.Y))).IsLess(1.5f);
            AssertThat(city.Moving).IsGreater(0);
            ShotOfAll($"tour-{n + 1}-{stops[n].Kind}-{choice}");
        }
        await Until(() => main.Tour == null);
        AssertThat(time.Elapsed.TotalSeconds).IsLess(Tour.Longest + 5);
        await WaitInside(4);
        AssertThat(Trip.IsVisibleInTree() || city.Sight.Visible).IsFalse();
        AssertThat(city.Middle.DistanceTo(new Vector2(home.At.X, home.At.Y))).IsLess(.01f);
        AssertThat(city.Moving).IsEqual(0);
    }

    // A rank, close by, and the taxi that has left it.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ATaxiLeavesTheRankAndIsBackAfterwards(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city, _, _) = await OpenAtTheDisks(Apart(4));
        city.Still = false;   // it drives, also where Windows shows no animations
        var rank = main.City!.Sights.Ranks.MinBy(r => city.Middle.DistanceTo(new Vector2(r.Plot.X, r.Plot.Y)))!;
        city.Look(new Vector2(rank.Plot.X, rank.Plot.Y), 8);
        await _runner!.AwaitMillis(500);
        using var before = Shot(city, $"rank-{choice}");
        var spot = Scenery.Rank(rank).Last();
        Vector2 on = city.On(new Vector2(spot.X, spot.Y), .05f) * before.GetWidth() / city.Size.X;
        bool Yellow(Image img) => Enumerable.Range(0, 81).Any(n => img.GetPixel(Math.Clamp((int)on.X + n % 9 - 4, 0, img.GetWidth() - 1), Math.Clamp((int)on.Y + n / 9 - 4, 0, img.GetHeight() - 1)) is var c && c.R > .6f && c.G > .35f && c.B < c.G * .6f);
        AssertThat(Yellow(before)).IsTrue();
        await Search("logicaldisk");
        TourOf(Finder.Rows.Single()).EmitSignal(BaseButton.SignalName.Pressed);
        await Until(() => main.Riding > Tour.Pick + .6);   // it's off the rank, and the view isn't fast yet: one slow frame later the rank can be out of sight
        Main.Hurry = 0;   // it stops the clock
        await _runner.AwaitMillis(300);
        using (var gone = Shot(city, $"rank-gone-{choice}"))
        {
            on = city.On(new Vector2(spot.X, spot.Y), .05f) * gone.GetWidth() / city.Size.X;
            Console.WriteLine($"{main.Riding - Tour.Pick:0.00} s after it left: {on} of {gone.GetSize()}, yellow {Yellow(gone)}");
            AssertThat(on.X > 5 && on.Y > 5 && on.X < gone.GetWidth() - 5 && on.Y < gone.GetHeight() - 5 && !Yellow(gone)).IsTrue();
        }
        await Press(Key.Escape);
        AssertThat(main.Tour == null).IsTrue();
        city.Look(new Vector2(rank.Plot.X, rank.Plot.Y), 8);
        await _runner.AwaitMillis(500);
        on = city.On(new Vector2(spot.X, spot.Y), .05f) * before.GetWidth() / city.Size.X;
        using var after = Shot(city, $"rank-after-{choice}");
        AssertThat(Yellow(after)).IsTrue();
    }

    // The done-when list's "at any time": Escape, the button, moving the map, a click on a building, another search or a row in the list.
    [TestCase("escape")]
    [TestCase("button")]
    [TestCase("arrow")]
    [TestCase("wheel")]
    [TestCase("search")]
    [TestCase("list")]
    [TestCase("direct")]
    public async Task TheUserCanEndATour(string how)
    {
        var (main, city, home, _) = await OpenAtTheDisks(Apart(4));
        await Search("logicaldisk");
        await Press(Key.Enter);
        await Until(() => main.Riding > 2);
        switch (how)
        {
            case "escape": await Press(Key.Escape); break;
            case "button": Trip.GetNode<Button>("%EndTour").EmitSignal(BaseButton.SignalName.Pressed); break;
            case "arrow": await Press(Key.Left); break;
            case "wheel": city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = city.Size / 2 }); break;
            case "search": await Search("fine"); break;
            case "list": List.GetRoot().GetChild(1).GetChild(0).Select(0); break;
            case "direct": await Search("logicaldisk"); Direct(Finder.Rows.Single()).EmitSignal(BaseButton.SignalName.Pressed); break;
        }
        await _runner!.AwaitIdleFrame();
        AssertThat(main.Tour == null).IsTrue();
        AssertThat(Trip.IsVisibleInTree() || city.Sight.Visible).IsFalse();
        if (how == "direct") { await WaitInside(4); return; }
        // The view stays where the user is, and nobody goes in.
        var (middle, wide) = (city.Middle, city.Wide);
        await _runner.AwaitMillis(700);
        AssertThat(city.Middle == middle && city.Wide == wide && !city.Indoors && city.Moving == 0).IsTrue();
    }

    // Statement 31: what the user chose last is what Enter does next, after a restart too.
    [TestCase]
    public async Task TheLastWayThereIsTheNextOne()
    {
        var (main, city, _, _) = await OpenAtTheDisks(Apart(4));
        await Search("logicaldisk");
        await Press(Key.Down);
        AssertThat(TourOf(Finder.Rows[0]).HasFocus()).IsTrue();   // the arrow keys come to it first
        await Press(Key.Up);
        AssertThat(Direct(Finder.Rows[0]).HasFocus()).IsTrue();
        await Press(Key.Enter);
        await WaitInside(4);
        AssertThat(new Settings(_dir).Travel == Travel.Direct).IsTrue();
        Main.Settings = new Settings(_dir);   // as after a restart
        await Search("fine");
        await Press(Key.Down);
        AssertThat(Direct(Finder.Rows[0]).HasFocus()).IsTrue();
        await Press(Key.Down);
        AssertThat(TourOf(Finder.Rows[0]).HasFocus()).IsTrue();
        await Press(Key.Enter);
        AssertThat(main.Tour != null && new Settings(_dir).Travel == Travel.Tour).IsTrue();
        AssertThat(city.Indoors).IsFalse();
        await Press(Key.Escape);
        // A folder that can't be written to doesn't stop anyone from going.
        var taken = Path.Combine(_dir, "taken");
        File.WriteAllText(taken, "");
        Main.Settings = new Settings(taken);
        await Search("logicaldisk");
        Direct(Finder.Rows.Single()).EmitSignal(BaseButton.SignalName.Pressed);
        await WaitInside(4);
    }

    // A class that can't be read: the taxi stops in front of it, its building stays shut, and the panel says why.
    [TestCase]
    public async Task ATourToAClosedClassEndsAtItsPanel()
    {
        Main.Hurry = 5;
        var (main, city) = await OpenCity();
        foreach (var (name, says) in new[] { ("Denied", "Fenced off: you don't have permission\nnot for you"), ("Failed", "Roadworks. Couldn't read: an error\nthe provider said no") })
        {
            await Search(name);
            TourOf(Finder.Rows[1]).EmitSignal(BaseButton.SignalName.Pressed);
            AssertThat(SignText).IsEqual("");
            await Until(() => main.Tour == null);
            await StaysShut(name, says);
            AssertThat(Trip.IsVisibleInTree()).IsFalse();
        }
    }

    // The class the taxi goes to is counted next, and when that takes longer than the ride it opens afterwards.
    [TestCase]
    public async Task ATourToAClassThatIsNotCountedYetWaitsOutside()
    {
        using var go = new ManualResetEventSlim();
        Main.Hurry = 5;
        Census.Limit = TimeSpan.FromSeconds(60);
        Main.Reader = Apart(4) with { Count = (_, _, _, _) => { go.Wait(50000); return 4; } };
        Main.MachineId = () => "0f8fad5b-d9cb-469f-a165-70867728950e";
        await Open(10);
        for (var i = 0; i < 100 && !Box.Editable; i++) await _runner!.AwaitMillis(100);
        await Search("logicaldisk");
        await Press(Key.Enter);
        await Until(() => ((Main)_runner!.Scene()).Tour == null);
        AssertThat(City.Indoors).IsFalse();
        AssertThat(SignText).EndsWith("Not counted yet");
        go.Set();
        await WaitInside(4);
    }

    // ---------- inside a house (#85) ----------

    static Resident Disk(string id, string volume, ulong size, ulong free, uint type = 3) => new([("DeviceID", id), ("Name", id), ("VolumeName", volume), ("Size", size), ("FreeSpace", free), ("DriveType", type)], ["DeviceID"]);
    static readonly Resident[] Disks = [Disk("C:", "", 999, 821), Disk("D:", "Storage", 1000, 803), Disk("F:", "Storage2", 2000, 705), Disk("P:", "Plex", 17300, 5200, 4)];

    // The made-up device again, with this many disks in one class.
    static Reader WithDisks(int counted, Func<IReadOnlyList<Resident>>? read = null) => Fake with
    {
        Namespaces = (_, _) => [],
        Classes = (_, _) => ["Win32_LogicalDisk", "Fine"],
        Count = (_, name, _, _) => name == "Fine" ? _fine : counted,
        Residents = (_, _, most, _) => [.. (read?.Invoke() ?? Disks).Take(most)]
    };

    // Opens it, and puts the pointer on the disks' building.
    async Task<(Main main, CityView city, Building home, Vector2 at)> OpenAtTheDisks(Reader reader, string name = "Win32_LogicalDisk")
    {
        Main.Reader = reader;
        Main.MachineId = () => "0f8fad5b-d9cb-469f-a165-70867728950e";
        await Open(10);
        var (main, city) = ((Main)_runner!.Scene(), _runner.Scene().GetNode<CityView>("%City"));
        for (var i = 0; i < 200 && (city.Pieces == 0 || Homes(main).Any(b => main.Residents(b) == "Not counted yet")); i++) await _runner.AwaitMillis(100);
        var home = Homes(main).First(b => b.Class == name);
        city.Look(new Vector2(home.At.X, home.At.Y), 12);
        await _runner.AwaitMillis(1500);
        return (main, city, home, city.On(new Vector2(home.At.X, home.At.Y), .1f));
    }

    static void Click(CityView city, Vector2 at, Vector2 moved = default)
    {
        city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at });
        if (moved != default) city._GuiInput(new InputEventMouseMotion { Position = at + moved });
        city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at + moved });
    }

    Inside Indoors => _runner!.Scene().GetNode<Inside>("%Inside");
    CityView City => _runner!.Scene().GetNode<CityView>("%City");

    // Waits until the roof is off and everyone is at home.
    async Task<Inside> WaitInside(int residents)
    {
        var inside = Indoors;
        for (var i = 0; i < 300 && (inside.Rows.Count < residents || !City.Open); i++) await _runner!.AwaitMillis(100);
        AssertThat(inside.IsVisibleInTree()).IsTrue();
        AssertThat(inside.Rows.Count).IsEqual(residents);
        AssertThat(inside.Signs.Count).IsEqual(Art.HasRooms ? residents : 0);
        await _runner!.AwaitMillis(500);
        return inside;
    }

    async Task WaitOutside()
    {
        for (var i = 0; i < 100 && City.Indoors; i++) await _runner!.AwaitMillis(100);
        AssertThat(City.Indoors || Indoors.IsVisibleInTree()).IsFalse();
        AssertThat(List.IsVisibleInTree()).IsTrue();
    }

    void ShotOfAll(string name)
    {
        Directory.CreateDirectory(Path.Combine(Here(), "out"));
        _runner!.Scene().GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Here(), "out", $"{name}-{Method}.png"));
    }

    // Every room is in the picture, every sign points at its own, and no two signs overlap.
    static void SignsPointAtTheirRooms(Inside inside, CityView city)
    {
        var all = new Rect2(Vector2.Zero, city.Size);
        for (var n = 0; n < inside.Signs.Count; n++)
        {
            AssertThat(all.HasPoint(city.RoomOf(n)) && all.Encloses(inside.Signs[n].GetRect())).IsTrue();
            AssertThat(city.RoomAt(city.RoomOf(n)) == n).IsTrue();
            AssertThat(city.Boxes.Count(b => inside.Signs[n].GetRect().HasPoint(b))).IsEqual(0);   // the boxes say something
            for (var m = 0; m < n; m++) AssertThat(inside.Signs[n].GetRect().Intersects(inside.Signs[m].GetRect())).IsFalse();
        }
    }

    static string Tiles(Inside inside) => string.Join("|", inside.GetNode("%Tiles").GetChildren().Select(t => string.Join(" ", t.FindChildren("*", "Label", true, false).Select(l => ((Label)l).Text))));

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ClickingAHouseGoesInside(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city, home, at) = await OpenAtTheDisks(WithDisks(4) with { Links = (_, _, _) => ["Fine", "Win32_Elsewhere"] });
        ShotOfAll($"house-before-{choice}");
        var wide = city.Wide;
        city._GuiInput(new InputEventMouseMotion { Position = at });
        AssertThat(_runner!.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text").Text).EndsWith("4 instances\nClick to go inside");
        Click(city, at);
        var inside = await WaitInside(4);
        AssertThat(city.IsVisibleInTree() && city.Indoors).IsTrue();   // it's the same picture: nobody leaves the city
        AssertThat(List.IsVisibleInTree() || _runner.Scene().GetNode<Control>("%Sign").Visible).IsFalse();
        AssertThat(inside.GetNode<Label>("%Class").Text).IsEqual(Names.Friendly("Win32_LogicalDisk"));
        AssertThat(inside.GetNode<Label>("%Where").Text).IsEqual("Win32_LogicalDisk in root");
        AssertThat(Tiles(inside)).IsEqual("4 instances|20.7 KB in total|7.35 KB free");
        AssertThat(string.Join("|", inside.Rows.Select(r => string.Join(" ", r.FindChildren("*", "Label", true, false).Select(l => ((Label)l).Text.Replace("\n", " ")))))).IsEqual(
            "C: 18% full 821 bytes free of 999 bytes|D:  Storage 20% full 803 bytes free of 1000 bytes|F:  Storage2 65% full 705 bytes free of 1.95 KB|P:  Plex 70% full Network, 5.07 KB free of 16.8 KB");
        if (Art.HasRooms)
        {
            AssertThat(string.Join("|", inside.Signs.Select(s => s.Text))).IsEqual("C:\n18% full, 821 bytes free|D:  Storage\n20% full, 803 bytes free|F:  Storage2\n65% full, 705 bytes free|P:  Plex\nNetwork, 70% full, 5.07 KB free");
            SignsPointAtTheirRooms(inside, city);
            AssertThat(Colours(city.Texture.GetImage())).IsGreater(100);
        }
        ShotOfAll($"house-{choice}");

        // A row, a sign and anywhere in the room all choose whoever lives there.
        var properties = inside.GetNode<Tree>("%Properties");
        AssertThat(properties.IsVisibleInTree()).IsFalse();
        if (Art.HasRooms) Click(city, city.RoomOf(2)); else inside.Rows[2].EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(properties.IsVisibleInTree()).IsTrue();
        AssertThat(string.Join("|", properties.GetRoot().GetChildren().Select(r => $"{r.GetText(0)}={r.GetText(1)}"))).IsEqual("DeviceID=F:|Name=F:|VolumeName=Storage2|Size=2000|FreeSpace=705|DriveType=3");
        AssertThat(string.Join(" ", inside.Rows.Select(r => r.ButtonPressed))).IsEqual("False False True False");
        await _runner.AwaitMillis(300);
        ShotOfAll($"house-resident-{choice}");
        AssertThat(inside.GetNode<Control>("%Body").GetGlobalRect().Grow(1).Encloses(properties.GetGlobalRect())).IsTrue();
        if (Art.HasRooms)
        {
            inside.Signs[0].EmitSignal(BaseButton.SignalName.Pressed);
            AssertThat(properties.GetRoot().GetChild(0).GetText(1)).IsEqual("C:");
        }
        // Dragging and the wheel do nothing in here.
        city._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = at });
        AssertThat(city.Wide).IsEqual(wide);

        // The way out ends where the way in began.
        inside.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        await _runner.AwaitMillis(300);
        AssertThat(city.Middle.DistanceTo(new Vector2(home.At.X, home.At.Y))).IsLess(.01f);
        AssertThat(city.Wide).IsEqual(wide);
        AssertThat(city.At(at) == home).IsTrue();
        ShotOfAll($"house-after-{choice}");
    }

    // With a graphics card the way in takes a moment: here it's stopped along the way, to be looked at.
    [TestCase]
    public async Task TheWayInIsOneMovement()
    {
        if (!Art.HasRooms) return;
        Main.Settings.Save(Choice.ThreeD);
        var (main, city, home, _) = await OpenAtTheDisks(WithDisks(4));
        city.GoIn(home);
        city.Furnish(new House(Art.Models[Art.Building(home.Class, city.SizeOf(home))], home.Class, Disks));
        var far = new List<float>();
        foreach (var t in new[] { 0f, .5f, 1f, 1.5f, 1.9f, 2.1f, 2.5f })
        {
            city.Pose(t);
            far.Add(city.Distance);
            await _runner!.AwaitMillis(300);
            Shot(city, $"way-in-{t:F1}");
        }
        AssertThat(string.Join(" ", far.Zip(far.Skip(1)).Select(p => p.Second <= p.First + .001f))).IsEqual("True True True True True True");
        AssertThat(far[^1]).IsLess(far[0] / 4);
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public async Task ASmallerHouseHasFewerRooms(int residents)
    {
        Main.Settings.Save(Choice.ThreeD);
        // For the one with three, the last count said something else.
        var (_, city, _, at) = await OpenAtTheDisks(WithDisks(residents == 3 ? 4 : residents, () => Disks[..residents]));
        Click(city, at);
        var inside = await WaitInside(residents);
        AssertThat(inside.GetNode<Control>("%Ask").IsVisibleInTree()).IsEqual(residents > 1);   // there's nothing to filter in one
        AssertThat(Tiles(inside)).StartsWith(residents == 1 ? "1 instance|" : $"{residents} instances|");
        SignsPointAtTheirRooms(inside, city);
        ShotOfAll($"house-of-{residents}");
    }

    // Dragging the map with the pointer on a house isn't a click, and a class that isn't counted yet has no way in.
    [TestCase]
    public async Task OnlyAClickOnAHouseGoesIn()
    {
        using var go = new ManualResetEventSlim();
        Census.Limit = TimeSpan.FromSeconds(60);
        var (main, city, _, at) = await OpenAtTheDisks(WithDisks(4) with { Count = (_, name, _, _) => { if (name == "Fine") go.Wait(50000); return 4; } });
        Click(city, at, new Vector2(40, 0));
        AssertThat(Indoors.IsVisibleInTree()).IsFalse();
        var fine = Homes(main).First(b => b.Class == "Fine");
        city.Look(new Vector2(fine.At.X, fine.At.Y), 12);
        at = city.On(new Vector2(fine.At.X, fine.At.Y), .1f);
        city._GuiInput(new InputEventMouseMotion { Position = at });
        AssertThat(_runner!.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text").Text).EndsWith("Not counted yet");
        Click(city, at);
        AssertThat(Indoors.IsVisibleInTree() || city.Indoors).IsFalse();
        go.Set();
    }

    // The same by keyboard alone: Enter on the class's row goes in, and Escape comes out.
    [TestCase]
    public async Task TheKeyboardGoesInAndOut()
    {
        await OpenAtTheDisks(WithDisks(4));
        var row = List.GetRoot().GetChildren().Single().GetChildren().First(c => Raw(c) == "Win32_LogicalDisk");
        row.Select(0);
        List.EmitSignal(Tree.SignalName.ItemActivated);
        var inside = await WaitInside(4);
        AssertThat(inside.Rows[0].HasFocus()).IsTrue();
        _runner!.SimulateKeyPressed(Key.Escape);
        await _runner.AwaitMillis(200);
        await WaitOutside();
        // Straight in again while the last way out hasn't ended.
        List.EmitSignal(Tree.SignalName.ItemActivated);
        await WaitInside(4);
        Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        List.EmitSignal(Tree.SignalName.ItemActivated);
        await WaitInside(4);
    }

    // A linked class is a way to its building. One that has none in this namespace isn't shown as if it had.
    [TestCase]
    public async Task ALinkedClassLeadsToItsBuilding()
    {
        var (main, city, _, at) = await OpenAtTheDisks(WithDisks(4) with { Links = (_, _, _) => ["Fine", "Win32_Elsewhere"] });
        Click(city, at);
        var inside = await WaitInside(4);
        var links = inside.GetNode("%Links").GetChildren().OfType<Button>().ToList();
        AssertThat(string.Join("|", links.Select(l => l.Text))).IsEqual($"{Names.Friendly("Fine")}\nFine");
        links[0].EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        var fine = Homes(main).First(b => b.Class == "Fine").At;
        AssertThat(city.Middle.DistanceTo(new Vector2(fine.X, fine.Y))).IsLess(.01f);
    }

    // What the count said can be out of date by the time the door opens.
    [TestCase]
    public async Task ItSaysWhyThereIsNobodyToSee()
    {
        Func<IReadOnlyList<Resident>> read = () => throw new InvalidOperationException("the provider said no");
        var (_, city, _, at) = await OpenAtTheDisks(WithDisks(4, () => read()));
        var says = Indoors.GetNode<Label>("%Says");
        async Task<string> Enter()
        {
            Click(city, at);
            for (var i = 0; i < 100 && (!says.IsVisibleInTree() || says.Text.StartsWith("Reading")); i++) await _runner!.AwaitMillis(50);
            var text = says.Text;
            AssertThat(Indoors.Signs.Count + Indoors.Rows.Count).IsEqual(0);
            AssertThat(city.Open && Art.HasRooms).IsFalse();   // the roof stays on
            Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
            await WaitOutside();
            return text;
        }
        AssertThat(await Enter()).IsEqual("Roadworks. Couldn't read: an error\nthe provider said no");
        read = () => [];
        AssertThat(await Enter()).IsEqual("Nobody lives here any more: the class has no instances now.");
        read = () => [.. Disks, .. Disks];
        AssertThat(await Enter()).IsEqual("The class has more than 4 instances now, so it's moving to a bigger building. Try again in a few minutes.");
    }

    // A slow class doesn't hold the window up, and its answer isn't shown to someone who has left.
    [TestCase]
    public async Task LeavingBeforeItIsReadIsFine()
    {
        using var go = new ManualResetEventSlim();
        var (_, city, _, at) = await OpenAtTheDisks(WithDisks(4, () => { go.Wait(20000); return Disks; }));
        Click(city, at);
        await _runner!.AwaitMillis(300);
        AssertThat(Indoors.GetNode<Label>("%Says").Text).IsEqual("Reading...");
        Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        go.Set();
        await WaitOutside();
        await _runner.AwaitMillis(500);
        AssertThat(city.Indoors || Indoors.IsVisibleInTree()).IsFalse();
        AssertThat(Indoors.Signs.Count).IsEqual(0);
    }

    // This device's own disks and processor, read by the app itself.
    [TestCase("Win32_LogicalDisk")]
    [TestCase("Win32_Processor")]
    public async Task ThisDevicesOwnAreAtHome(string name)
    {
        var own = Wmi.Reader.Residents(@"root\cimv2", name, 100, CancellationToken.None);
        if (!House.Fits(own.Count)) { Console.WriteLine($"{own.Count} here, which isn't a house"); return; }
        var reader = WithDisks(own.Count) with { Classes = (_, _) => [name, "Fine", "Win32_DiskPartition", "Win32_CacheMemory"], Residents = (_, _, most, stop) => Wmi.Reader.Residents(@"root\cimv2", name, most, stop), Links = (_, _, stop) => Wmi.Reader.Links(@"root\cimv2", name, stop) };
        var (_, city, _, at) = await OpenAtTheDisks(reader, name);
        Click(city, at);
        var inside = await WaitInside(own.Count);
        for (var i = 0; i < 200 && inside.GetNode("%Links").GetChildCount() == 0; i++) await _runner!.AwaitMillis(100);
        if (name == "Win32_LogicalDisk" && Art.HasRooms) AssertThat(string.Join(" ", inside.Signs.Select(s => s.Text[..2]).Order())).IsEqual(string.Join(" ", DriveInfo.GetDrives().Select(d => d.Name[..2]).Order()));
        inside.Rows[0].EmitSignal(BaseButton.SignalName.Pressed);
        await _runner!.AwaitMillis(300);
        ShotOfAll($"device-{name}");
    }

    // ---------- filters in a house and in a block of flats (#85) ----------

    // How light the picture is in the middle of everyone's room.
    static List<float> Light(CityView city, int residents)
    {
        using var img = city.Texture.GetImage();
        var scale = new Vector2(img.GetWidth(), img.GetHeight()) / city.Size;
        return [.. Enumerable.Range(0, residents).Select(n => city.RoomOf(n) * scale).Select(at =>
            (from x in Enumerable.Range(-6, 13) from y in Enumerable.Range(-6, 13) select img.GetPixel((int)at.X + x, (int)at.Y + y).Luminance).Average())];
    }

    // What matches stays as it was, and everything else is dark.
    static void OnlyTheseAreLit(CityView city, List<float> before, Func<int, bool> match)
    {
        var after = Light(city, before.Count);
        for (var n = 0; n < before.Count; n++)
        {
            AssertThat(city.IsDark(n)).IsEqual(!match(n));
            if (match(n)) AssertThat(MathF.Abs(after[n] - before[n])).IsLess(.02f);
            else AssertThat(after[n]).IsLess(before[n] * .6f);
        }
    }

    static string Shown(Inside inside) => string.Join(" ", Enumerable.Range(0, inside.Rows.Count).Where(n => inside.Rows[n].Visible));

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AQuestionInAHouseKeepsWhatMatchesLit(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city, _, at) = await OpenAtTheDisks(WithDisks(4));
        Click(city, at);
        var inside = await WaitInside(4);
        var (tiles, key) = (Tiles(inside), inside.GetNode<Label>("%Key").Text);
        var before = Art.HasRooms ? Light(city, 4) : [];
        AssertThat(inside.GetNode<Control>("%By").IsVisibleInTree()).IsFalse();   // nothing is on shelves here
        inside.Rows[3].EmitSignal(BaseButton.SignalName.Pressed);
        inside.GetNode<Button>("%ShowOnly").EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(inside.GetNode<Control>("%Filter").IsVisibleInTree()).IsTrue();
        Ask(inside, "DriveType", "is", "3");
        await _runner!.AwaitMillis(400);
        ShotOfAll($"house-question-{choice}");
        AssertThat(Tiles(inside)).IsEqual("3 match|4 instances|75% of the building");
        AssertThat(Shown(inside)).IsEqual("0 1 2");
        AssertThat(inside.GetNode<Button>("%ShowOnly").Text).IsEqual("1 filter");
        AssertThat(inside.GetNode<Tree>("%Properties").IsVisibleInTree() || inside.Rows[3].ButtonPressed).IsFalse();   // the one that was chosen is dark now
        if (Art.HasRooms)
        {
            OnlyTheseAreLit(city, before, n => n < 3);
            AssertThat(string.Join(" ", inside.Signs.Select(s => s.Visible))).IsEqual("True True True False");
            Click(city, city.RoomOf(3));
            AssertThat(inside.GetNode<Tree>("%Properties").IsVisibleInTree()).IsFalse();
            Click(city, city.RoomOf(1));
            AssertThat(inside.GetNode<Tree>("%Properties").GetRoot().GetChild(0).GetText(1)).IsEqual("D:");
        }
        // Both have to hold, and a chip takes its own away.
        Ask(inside, "Size", "more than", "1500");
        AssertThat(Shown(inside)).IsEqual("2");
        Ask(inside, "Name", "contains", "nothing like it");
        AssertThat(Tiles(inside)).StartsWith("0 match|");
        AssertThat(inside.GetNode<Label>("%RowsTitle").Text).IsEqual("Nothing matches");
        foreach (var _ in Enumerable.Range(0, 3)) inside.GetNode("%Chips").GetChildren().OfType<Button>().First().EmitSignal(BaseButton.SignalName.Pressed);
        await _runner.AwaitMillis(400);
        AssertThat(Tiles(inside)).IsEqual(tiles);
        AssertThat(inside.GetNode<Label>("%Key").Text).IsEqual(key);
        AssertThat(Shown(inside)).IsEqual("0 1 2 3");
        if (Art.HasRooms) OnlyTheseAreLit(city, before, _ => true);
        // Nothing of the question is left for the next visit.
        Ask(inside, "DriveType", "is", "4");
        inside.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        Click(city, at);
        await WaitInside(4);
        AssertThat(Tiles(inside)).IsEqual(tiles);
        AssertThat(Shown(inside)).IsEqual("0 1 2 3");
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AQuestionInABlockKeepsWhatMatchesLit(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city, _, at) = await OpenAtTheDisks(WithOne(Groups, LoadOrder, () => Members), Groups);
        Click(city, at);
        var inside = await WaitInside(79);
        var before = Art.HasRooms ? Light(city, 79) : [];
        bool Match(int n) => LoadOrder[n]["Name"] is string s && s.Contains('7');
        if (Art.HasRooms) { Click(city, city.RoomOf(43)); await Settled(); }
        inside.GetNode<Button>("%ShowOnly").EmitSignal(BaseButton.SignalName.Pressed);
        Ask(inside, "Name", "contains", "7");
        await Settled();
        ShotOfAll($"block-question-{choice}");
        AssertThat(Tiles(inside)).IsEqual("17 match|79 instances|21% of the building");
        AssertThat(inside.GetNode<Control>("%Body").GetGlobalRect().Grow(1).Encloses(inside.GetNode<Control>("%Tiles").GetGlobalRect())).IsTrue();
        AssertThat(Shown(inside)).IsEqual(string.Join(" ", Enumerable.Range(0, 79).Where(Match)));
        if (!Art.HasRooms) return;
        AssertThat(city.CloseUp).IsFalse();   // out of the flat it was in, to see them all
        for (var n = 0; n < 79; n++) AssertThat(city.IsDark(n)).IsEqual(!Match(n));
        // The rooms are small from here, so this is about most of them.
        var after = Light(city, 79);
        AssertThat(Enumerable.Range(0, 79).Count(n => Match(n) ? MathF.Abs(after[n] - before[n]) < .03f : after[n] < before[n] * .7f)).IsGreater(74);
        // Close to one that matches, only those that match have a sign.
        Click(city, city.RoomOf(Enumerable.Range(0, 79).First(n => !Match(n))));
        AssertThat(city.CloseUp).IsFalse();
        Click(city, city.RoomOf(72));
        await Settled();
        ShotOfAll($"block-question-one-{choice}");
        AssertThat(city.CloseUp && inside.Signs[72].Visible).IsTrue();
        for (var n = 0; n < 79; n++) if (inside.Signs[n].Visible) AssertThat(Match(n)).IsTrue();
    }

    // ---------- a class with no instances (#85) ----------

    // Nobody lives there, so nothing opens. The view goes to the house, and the panel tells what an instance would say about itself.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AnEmptyClassSaysWhatAnInstanceWouldTell(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        _fine = 0;
        var fail = false;
        var (main, city, home, at) = await OpenAtTheDisks(WithDisks(4) with
        {
            Shape = (_, _, _) => fail ? throw new InvalidOperationException("the provider said no") : [("Name", "Text"), ("Size", "Number"), ("Tags", "List of text")],
            Links = (_, _, _) => ["Win32_LogicalDisk"]
        }, "Fine");
        city._GuiInput(new InputEventMouseMotion { Position = at });
        AssertThat(_runner!.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text").Text).EndsWith("0 instances\nClick to see its properties");
        var far = city.Wide;
        Click(city, at);
        for (var i = 0; i < 200 && (!city.Open || Indoors.GetNode("%Links").GetChildCount() == 0); i++) await _runner.AwaitMillis(100);
        await _runner.AwaitMillis(500);
        ShotOfAll($"empty-{choice}");
        AssertThat(city.Open && !city.Furnished).IsTrue();
        AssertThat(Indoors.GetNode<Label>("%Class").Text).IsEqual(Names.Friendly("Fine"));
        AssertThat(Tiles(Indoors)).IsEqual("0 instances|3 properties");
        AssertThat(Indoors.GetNode<Label>("%Key").Text).IsEqual("In the building: nobody. The class has no instances on this device now.");
        var properties = Indoors.GetNode<Tree>("%Properties");
        AssertThat(properties.IsVisibleInTree()).IsTrue();
        AssertThat(properties.GetColumnTitle(1)).IsEqual("Kind of value");
        AssertThat(string.Join("|", properties.GetRoot().GetChildren().Select(r => $"{r.GetText(0)}={r.GetText(1)}"))).IsEqual("Name=Text|Size=Number|Tags=List of text");
        AssertThat(Indoors.Rows.Count + Indoors.Signs.Count).IsEqual(0);
        AssertThat(Indoors.GetNode<Control>("%Ask").IsVisibleInTree()).IsFalse();
        Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        AssertThat(city.At(at) == home && city.Wide == far).IsTrue();

        fail = true;
        Click(city, at);
        for (var i = 0; i < 100 && Indoors.GetNode<Label>("%Says").Text.StartsWith("Reading"); i++) await _runner.AwaitMillis(50);
        AssertThat(Indoors.GetNode<Label>("%Says").Text).IsEqual("Roadworks. Couldn't read: an error\nthe provider said no");
        Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();

        // The next house has its own columns again.
        var disks = Homes(main).First(b => b.Class == "Win32_LogicalDisk");
        city.Look(new Vector2(disks.At.X, disks.At.Y), 12);
        Click(city, city.On(new Vector2(disks.At.X, disks.At.Y), .1f));
        await WaitInside(4);
        Indoors.Rows[0].EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(properties.GetColumnTitle(1)).IsEqual("Value");
    }

    // ---------- a class that's never counted or can't be read (#85) ----------

    const string Never = "CIM City never reads this class, because it's abstract, it links other classes, or reading it is slow or has side effects.";

    // It can be chosen like an empty one. Its building stays shut, the panel says why, and it lists the properties when the class's definition can be read.
    [TestCase("TwoD", "never")]
    [TestCase("ThreeD", "never")]
    [TestCase("TwoD", "denied")]
    [TestCase("ThreeD", "denied")]
    [TestCase("TwoD", "failed")]
    [TestCase("ThreeD", "failed")]
    public async Task AClosedClassSaysWhyAndWhatAnInstanceWouldTell(string choice, string kind)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var fail = false;
        var asked = 0;
        var (main, city, home, at) = await OpenAtTheDisks(WithDisks(4) with
        {
            Count = (_, name, _, _) => name != "Fine" ? 4 : kind switch { "never" => null, "denied" => throw new UnauthorizedAccessException("not for you"), _ => throw new InvalidOperationException("the provider said no") },
            Residents = (_, name, most, _) => { if (name == "Fine") asked++; return [.. Disks.Take(most)]; },
            Shape = (_, _, _) => fail ? throw new UnauthorizedAccessException("nor this") : [("Name", "Text"), ("Size", "Number"), ("Tags", "List of text")],
            Links = (_, _, _) => ["Win32_LogicalDisk"]
        }, "Fine");
        city._GuiInput(new InputEventMouseMotion { Position = at });
        AssertThat(SignText).EndsWith("\nClick to see its properties");
        var (far, mark) = (city.Wide, city.MarkOf(home));
        Mark? closed = kind switch { "never" => null, "denied" => Mark.Fence, _ => Mark.Roadworks };
        AssertThat(mark == closed).IsTrue();
        Click(city, at);
        for (var i = 0; i < 200 && Indoors.GetNode("%Links").GetChildCount() == 0; i++) await _runner!.AwaitMillis(100);
        await _runner!.AwaitMillis(500);
        ShotOfAll($"closed-{kind}-{choice}");
        var why = kind switch { "never" => Never, "denied" => "Fenced off: you don't have permission\nnot for you", _ => "Roadworks. Couldn't read: an error\nthe provider said no" };
        await StaysShut("Fine", why);
        AssertThat(city.Open).IsTrue();   // the view has arrived
        AssertThat(Tiles(Indoors)).IsEqual("3 properties");
        var properties = Indoors.GetNode<Tree>("%Properties");
        AssertThat(properties.IsVisibleInTree() && properties.GetColumnTitle(1) == "Kind of value").IsTrue();
        AssertThat(string.Join("|", properties.GetRoot().GetChildren().Select(r => $"{r.GetText(0)}={r.GetText(1)}"))).IsEqual("Name=Text|Size=Number|Tags=List of text");
        Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        AssertThat(city.At(at) == home && city.Wide == far && city.MarkOf(home) == mark).IsTrue();

        // With the keyboard, and when the definition can't be read either.
        fail = true;
        List.GetRoot().GetChildren().Single().GetChildren().First(c => Raw(c) == "Fine").Select(0);
        List.EmitSignal(Tree.SignalName.ItemActivated);
        await StaysShut("Fine", $"{why}\n\nIts properties can't be read either. Fenced off: you don't have permission\nnor this");
        AssertThat(Tiles(Indoors)).IsEqual("");
        AssertThat(properties.IsVisibleInTree() || Indoors.GetNode<Control>("%RowsTitle").IsVisibleInTree()).IsFalse();
        AssertThat(asked).IsEqual(0);   // none of its instances are ever asked for
    }

    // ---------- a class that changes while the user is inside (#85) ----------

    // Reading takes a moment here, as in the real thing, so there's time to see what the panel says meanwhile.
    static Reader Slow(Reader r) => r with { Residents = (ns, name, most, stop) => { Thread.Sleep(150); return r.Residents(ns, name, most, stop); } };

    async Task Refresh()
    {
        Indoors.GetNode<Button>("%Refresh").EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(Indoors.News).IsEqual("Reading it again...");
        for (var i = 0; i < 200 && NewsIsUp && Indoors.News.StartsWith("Reading"); i++) await _runner!.AwaitMillis(50);
    }

    // Nothing moves: the panel says that the number has changed, and Refresh reads the class again.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AnOpenHouseSaysWhenItsClassHasChanged(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.Often = TimeSpan.FromMilliseconds(200);
        var (here, fail, reads) = (4, false, 0);
        var (_, city, home, at) = await OpenAtTheDisks(Slow(WithDisks(4) with
        {
            Count = (_, name, _, _) => name == "Fine" ? 1 : Volatile.Read(ref here),
            Residents = (_, _, most, _) => { reads++; return fail ? throw new InvalidOperationException("the provider said no") : [.. Disks.Take(Math.Min(most, here))]; }
        }));
        var wide = city.Wide;
        Click(city, at);
        var inside = await WaitInside(4);
        await _runner!.AwaitMillis(1000);
        AssertThat(NewsIsUp).IsFalse();   // it was counted again, and nothing has changed
        Ask(inside, "DriveType", "is", "3");
        await _runner.AwaitMillis(400);
        using var before = city.Texture.GetImage();
        var (rows, signs, far, size) = (inside.Rows.ToList(), inside.Signs.ToList(), city.Distance, city.SizeOf(home));
        here = 3;
        await Until(() => NewsIsUp, 20);
        AssertThat(Indoors.News).IsEqual("The class has 3 instances now. This is how it was when it was read, with 4 instances.");
        await _runner.AwaitMillis(1500);
        ShotOfAll($"changed-{choice}");
        // Everything is as it was, and nothing was read again by itself.
        using (var after = city.Texture.GetImage()) AssertThat(before.GetData().AsSpan().SequenceEqual(after.GetData())).IsTrue();
        AssertThat(inside.Rows.SequenceEqual(rows) && inside.Signs.SequenceEqual(signs) && city.Distance == far && reads == 1).IsTrue();
        // Back to what it was, and there's nothing to say any more.
        here = 4;
        await Until(() => !NewsIsUp, 20);

        here = 3;
        await Until(() => NewsIsUp, 20);
        fail = true;
        await Refresh();
        AssertThat(Indoors.News).IsEqual("Couldn't read it again. Roadworks. Couldn't read: an error\nthe provider said no");
        AssertThat(inside.Rows.SequenceEqual(rows) && city.Distance == far).IsTrue();
        fail = false;
        await Refresh();
        AssertThat(NewsIsUp).IsFalse();
        AssertThat(city.Open && city.Indoors && city.SizeOf(home) == size).IsTrue();
        await WaitInside(3);
        ShotOfAll($"refreshed-{choice}");
        AssertThat(Tiles(inside)).IsEqual("3 match|3 instances|100% of the building");   // the question is still asked
        AssertThat(inside.GetNode<Button>("%ShowOnly").Text).IsEqual("1 filter");
        if (Art.HasRooms) SignsPointAtTheirRooms(inside, city);

        // Nobody is left, so it's shut.
        here = 0;
        await Until(() => NewsIsUp, 20);
        AssertThat(Indoors.News).StartsWith("The class has 0 instances now.");
        await Refresh();
        AssertThat(inside.GetNode<Label>("%Key").Text).StartsWith("In the building: nobody.");
        AssertThat(inside.Rows.Count + inside.Signs.Count).IsEqual(0);
        AssertThat(city.Indoors && !city.Furnished).IsTrue();
        inside.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        AssertThat(city.Wide).IsEqual(wide);
        AssertThat(NewsIsUp).IsFalse();
    }

    // A class that has outgrown its house: the house stays open, a crew comes, and after that Refresh opens the bigger building.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AClassThatOutgrowsItsBuildingMovesOnRefresh(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.Often = TimeSpan.FromMilliseconds(200);
        var here = 4;
        Resident[] many = [.. Enumerable.Range(0, 6).Select(n => Disk($"{(char)('C' + n)}:", $"Disk {n}", 1000, 500))];
        var (_, city, home, at) = await OpenAtTheDisks(Slow(WithDisks(4) with { Count = (_, name, _, _) => name == "Fine" ? 1 : Volatile.Read(ref here), Residents = (_, _, most, _) => [.. many.Take(Math.Min(most, here))] }));
        Click(city, at);
        var inside = await WaitInside(4);
        var (size, far) = (city.SizeOf(home), city.Distance);
        here = 6;
        await Until(() => NewsIsUp, 20);
        AssertThat(city.SizeOf(home)).IsEqual(size);
        await Refresh();
        AssertThat(inside.Rows.Count == 4 && city.Distance == far).IsTrue();
        await Until(() => city.SizeOf(home) != size, 90);
        await _runner!.AwaitMillis(1500);
        AssertThat(inside.Rows.Count == 4 && city.Distance == far && city.Open).IsTrue();   // not before the user says so
        await Refresh();
        await WaitInside(6);
        ShotOfAll($"moved-{choice}");
        AssertThat(Tiles(inside)).StartsWith("6 instances");
        AssertThat(city.Home == CityView.ModelOf(home, Art.Size(6))).IsTrue();
        inside.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
    }

    // In a shop, what's asked and what the shelves are sorted by are still the same afterwards.
    [TestCase]
    public async Task ARefreshedShopKeepsItsQuestionAndItsShelves()
    {
        Main.Often = TimeSpan.FromMilliseconds(200);
        var here = 250;
        var (_, city, _, at) = await OpenAtTheDisks(Slow(WithOne(Processes, [], null, 250) with { Count = (_, _, _, _) => Volatile.Read(ref here), Residents = (_, _, most, _) => [.. Running(here).Take(most)] }), Processes);
        Click(city, at);
        var inside = await WaitShop();
        Pick(inside.GetNode<OptionButton>("%By"), "WorkingSetSize");
        Ask(inside, "Name", "is", "svchost.exe");
        here = 280;
        await Until(() => NewsIsUp, 20);
        AssertThat(Tiles(inside)).StartsWith($"{Running(250).Count(r => (string)r["Name"]! == "svchost.exe")} match|250 instances");
        await Refresh();
        await WaitShop();
        ShotOfAll("shop-refreshed");
        AssertThat(Tiles(inside)).StartsWith($"{Running(280).Count(r => (string)r["Name"]! == "svchost.exe")} match|280 instances");
        var by = inside.GetNode<OptionButton>("%By");
        AssertThat(by.GetItemText(by.Selected)).IsEqual("WorkingSetSize");
        AssertThat(inside.GetNode("%Chips").GetChildCount()).IsEqual(1);
        if (Art.HasRooms) AssertThat(city.Shop!.Goods.Sum(g => g.Who.Count)).IsEqual(280);
    }

    // The warehouse has a class with thousands, and a change among those is a change too.
    [TestCase]
    public async Task AWarehouseSaysWhenItsClassHasChanged()
    {
        Main.Often = TimeSpan.FromMilliseconds(200);
        var here = 4826;
        var (_, city, _, at) = await OpenAtTheDisks(Slow(WithOne(Threads, [], null, 4826) with
        {
            Count = (_, _, most, _) => Math.Min(Volatile.Read(ref here), most),
            Residents = (_, _, most, _) => [.. Enumerable.Range(0, Math.Min(Volatile.Read(ref here), most)).Select(i => new Resident([("Handle", $"{i}"), ("ProcessHandle", $"{i % 9}"), ("ThreadState", (uint)(i % 6))], ["Handle"]))]
        }), Threads);
        Click(city, at);
        var inside = await WaitShop();
        await _runner!.AwaitMillis(1000);
        AssertThat(NewsIsUp).IsFalse();
        here = 4026;
        await Until(() => NewsIsUp, 20);
        AssertThat(Indoors.News).IsEqual("The class has 4,026 instances now. This is how it was when it was read, with 4,826 instances.");
        await Refresh();
        await WaitShop();
        AssertThat(NewsIsUp).IsFalse();
        AssertThat(Tiles(inside)).Contains("4,026 instances");
    }

    // An error that nobody thought of: what's inside stays, the panel says so, and it can be tried again.
    [TestCase]
    public async Task ARefreshThatGoesWrongCanBeTriedAgain()
    {
        Main.Often = TimeSpan.FromMilliseconds(200);
        var (here, wrong) = (4, false);
        var (_, city, _, at) = await OpenAtTheDisks(Slow(WithDisks(4) with { Count = (_, name, _, _) => name == "Fine" ? 1 : Volatile.Read(ref here), Residents = (_, _, most, _) => wrong ? [null!, null!] : [.. Disks.Take(Math.Min(most, here))] }));
        Click(city, at);
        var inside = await WaitInside(4);
        here = 3;
        await Until(() => NewsIsUp, 20);
        wrong = true;
        await Refresh();
        AssertThat(Indoors.News).StartsWith("Couldn't draw it again: ");
        AssertThat(Indoors.GetNode<Button>("%Refresh").Disabled || Indoors.GetNode<Label>("%Says").Visible).IsFalse();
        AssertThat(inside.Rows.Count).IsEqual(4);
        wrong = false;
        await Refresh();
        await WaitInside(3);
    }

    // The building of a class that can't be read any more keeps its size. Once it can be read again, the panel says so.
    [TestCase(false)]
    [TestCase(true)]   // it never could before
    public async Task AClassThatCanBeReadAgainSaysSo(bool never)
    {
        Main.Fresh = Main.Often = TimeSpan.FromMilliseconds(200);
        var fail = never;
        var (main, city, home, at) = await OpenAtTheDisks(Slow(WithDisks(4) with { Count = (_, name, _, _) => name == "Fine" ? 1 : Volatile.Read(ref fail) ? throw new InvalidOperationException("the provider said no") : 4 }));
        fail = true;
        await Until(() => main.Residents(home).StartsWith("Roadworks"), 20);
        Click(city, at);
        await StaysShut("Win32_LogicalDisk", "Roadworks. Couldn't read: an error\nthe provider said no");
        fail = false;
        await Until(() => NewsIsUp, 20);
        AssertThat(Indoors.News).IsEqual("The class can be read now. It has 4 instances.");
        AssertThat(city.Furnished).IsFalse();
        await Refresh();
        await WaitInside(4);
    }

    // ---------- the computer's tower (#85) ----------

    const string Computer = "Win32_ComputerSystem";
    static readonly Resident Pc = new([("Name", "TEST-PC"), ("Manufacturer", "Contoso"), ("Model", "Model 5"), ("NumberOfLogicalProcessors", 8u), ("TotalPhysicalMemory", 34359738368ul), ("Workgroup", "WORKGROUP")], ["Name"]);

    // A made-up city, big enough for a tower. Its first view is of the centre, so the tower is counted among the first.
    async Task<(Main main, CityView city, Building tower)> OpenAtTheTower(Reader? own = null)
    {
        Main.Reader = own ?? Fake with
        {
            Namespaces = (_, _) => [],
            Classes = (_, _) => [Computer, "Fine", .. Enumerable.Range(0, 520).Select(n => "Win32_Service" + n)],
            Count = (_, name, _, _) => name == Computer ? 1 : name.Length * 7 % 120,
            Residents = (_, _, _, _) => [Pc],
            Links = (_, _, _) => ["Fine"]
        };
        Main.MachineId = () => "0f8fad5b-d9cb-469f-a165-70867728950e";
        await Open(30);
        var (main, city) = ((Main)_runner!.Scene(), City);
        for (var i = 0; i < 300 && (city.Pieces == 0 || main.Residents(Homes(main).First(b => b.Class == Computer)) != "1 instance"); i++) await _runner.AwaitMillis(100);
        await _runner.AwaitMillis(1500);
        return (main, city, Homes(main).First(b => b.Class == Computer));
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheComputerHasATowerInTheCentre(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city, tower) = await OpenAtTheTower();
        AssertThat(tower.Tower).IsTrue();
        if (Art.Computer is not { } model) { AssertThat(city.Landmark == null).IsTrue(); return; }   // the free models have no tower
        AssertThat(city.Landmark == tower).IsTrue();
        AssertThat(city.Label.Text).IsEqual($"The computer\n{System.Environment.MachineName}");
        var all = new Rect2(Vector2.Zero, city.Size);
        foreach (var wide in new[] { 200f, 50f, 14f, 8f })
        {
            city.Look(new Vector2(tower.At.X, tower.At.Y), wide);
            await _runner!.AwaitMillis(300);
            AssertThat(city.Label.IsVisibleInTree() && all.Encloses(city.Label.GetRect())).IsTrue();
            AssertThat(Math.Abs(city.Label.GetRect().GetCenter().X - city.Size.X / 2)).IsLess(city.Size.X / 6);
            ShotOfAll($"tower-{wide:F0}-{choice}");
        }
        city.Look(new Vector2(tower.At.X + 60, tower.At.Y), 14);
        AssertThat(city.Label.Visible).IsFalse();

        city.Look(new Vector2(tower.At.X, tower.At.Y), 14);
        var at = city.On(new Vector2(tower.At.X, tower.At.Y + .3f), .05f);
        AssertThat(city.At(at) == tower).IsTrue();
        city._GuiInput(new InputEventMouseMotion { Position = at });
        AssertThat(_runner!.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text").Text).IsEqual($"{Names.Friendly(Computer)}\n{Computer}\nroot, City Centre\n1 instance\nClick to see its properties");

        // The panel, with everything the computer says about itself at once. Nothing opens, and there are no rooms.
        Click(city, at);
        for (var i = 0; i < 300 && (Indoors.Rows.Count < 1 || !city.Open || Indoors.GetNode("%Links").GetChildCount() == 0); i++) await _runner.AwaitMillis(100);
        await _runner.AwaitMillis(500);
        AssertThat(city.Open && !city.Furnished && !city.Label.Visible).IsTrue();
        AssertThat(Indoors.Signs.Count).IsEqual(0);
        AssertThat(Indoors.GetNode<Label>("%Class").Text).IsEqual("The computer");
        AssertThat(Indoors.GetNode<Label>("%Where").Text).IsEqual($"{Computer} in root");
        AssertThat(Indoors.GetNode<Label>("%Key").Text).IsEqual("In the building: nothing. What's in the computer is the city around it.");
        AssertThat(Tiles(Indoors)).IsEqual("1 instance|32.0 GB memory|8 logical CPUs");
        AssertThat(Text(Indoors.Rows.Single())).IsEqual("TEST-PC Contoso Model 5");
        AssertThat(Indoors.GetNode<Tree>("%Properties").IsVisibleInTree()).IsTrue();
        AssertThat(Indoors.GetNode<Tree>("%Properties").GetRoot().GetChildCount()).IsEqual(6);
        AssertThat(Indoors.GetNode<Button>("%Back").Text).IsEqual("Back to the city");
        ShotOfAll($"tower-panel-{choice}");
        Indoors.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        AssertThat(city.Label.IsVisibleInTree()).IsTrue();
        AssertThat(city.At(at) == tower).IsTrue();
    }

    // This device's own computer, read by the app itself.
    [TestCase]
    public async Task ThisDevicesOwnComputerSaysWhatItIs()
    {
        var (_, city, _) = await OpenAtTheTower(Fake with
        {
            Namespaces = (_, _) => [],
            Classes = (_, _) => [.. Wmi.Reader.Classes(@"root\cimv2", CancellationToken.None)],
            Count = (_, name, _, _) => name == Computer ? 1 : 0,
            Residents = (_, name, most, stop) => Wmi.Reader.Residents(@"root\cimv2", name, most, stop),
            Links = (_, name, stop) => Wmi.Reader.Links(@"root\cimv2", name, stop)
        });
        var row = List.GetRoot().GetChildren().Single().GetChildren().First(c => Raw(c) == Computer);
        row.Select(0);
        List.EmitSignal(Tree.SignalName.ItemActivated);
        for (var i = 0; i < 300 && (Indoors.Rows.Count < 1 || !city.Open || Indoors.GetNode("%Links").GetChildCount() == 0); i++) await _runner!.AwaitMillis(100);
        await _runner!.AwaitMillis(500);
        AssertThat(Text(Indoors.Rows.Single())).StartsWith(System.Environment.MachineName);
        AssertThat(Indoors.GetNode("%Links").GetChildCount()).IsGreater(5);
        ShotOfAll("device-computer");
    }

    // ---------- inside a block of flats (#85) ----------

    const string Nets = "Win32_NetworkAdapter", Groups = "Win32_LoadOrderGroup";
    static readonly Resident[] Adapters = [.. Enumerable.Range(0, 16).Select(i => new Resident([("DeviceID", $"{i}"), ("Name", i is 10 or 12 or 14 ? "Hyper-V Virtual Ethernet Adapter" : $"WAN Miniport ({i})"), ("NetConnectionID", i is 10 or 12 or 14 ? $"Ethernet {i}" : null), ("NetConnectionStatus", i is 10 or 12 or 14 ? (ushort)2 : null), ("Speed", i == 12 ? 1000000000UL : null)], ["DeviceID"]))];
    static readonly Resident[] LoadOrder = [.. Enumerable.Range(1, 79).Select(i => new Resident([("Name", $"Group {i}"), ("GroupOrder", (uint)i)], ["Name"]))];
    static readonly Resident[] Members = [.. Enumerable.Range(1, 200).Select(i => i * 7 % 79 + 1).Where(i => i % 4 != 0).Select((g, i) => new Resident([("GroupComponent", $"Win32_LoadOrderGroup (Name = \"Group {g}\")"), ("PartComponent", $"Win32_Service (Name = \"s{i}\")")], []))];

    static Reader WithOne(string name, Resident[] own, Func<Resident[]>? linked = null, int? counted = null) => Fake with
    {
        Namespaces = (_, _) => [],
        Classes = (_, _) => [name, "Fine"],
        Count = (_, c, _, _) => c == name ? counted ?? own.Length : _fine,
        Residents = (_, c, most, _) => [.. (c == name ? own : linked?.Invoke() ?? []).Take(most)]
    };

    static void FlatsAreInTheirPlaces(CityView city, int residents)
    {
        for (var n = 0; n < residents; n++)
        {
            AssertThat(new Rect2(Vector2.Zero, city.Size).HasPoint(city.RoomOf(n))).IsTrue();
            AssertThat(city.RoomAt(city.RoomOf(n)) == n).IsTrue();
        }
    }

    static List<Button> Up(Inside inside) => [.. inside.Signs.Where(s => s.Visible)];
    static void NoSignsOverlap(CityView city, IEnumerable<Control> signs)
    {
        var all = signs.Select(s => s.GetRect()).ToList();
        for (var a = 0; a < all.Count; a++)
        {
            AssertThat(new Rect2(Vector2.Zero, city.Size).Encloses(all[a])).IsTrue();
            for (var b = 0; b < a; b++) AssertThat(all[a].Intersects(all[b])).IsFalse();
        }
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ClickingABlockOfFlatsGoesInside(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city, home, at) = await OpenAtTheDisks(WithOne(Nets, Adapters), Nets);
        ShotOfAll($"flats-before-{choice}");
        city._GuiInput(new InputEventMouseMotion { Position = at });
        AssertThat(_runner!.Scene().GetNode<Control>("%Sign").GetNode<Label>("Text").Text).EndsWith("16 instances\nClick to go inside");
        Click(city, at);
        var inside = await WaitInside(16);
        AssertThat(Tiles(inside)).IsEqual("16 instances|3 connected|13 not connected");
        ShotOfAll($"flats-{choice}");
        if (Art.HasRooms)
        {
            FlatsAreInTheirPlaces(city, 16);
            AssertThat(Up(inside).Count).IsEqual(16);
            NoSignsOverlap(city, Up(inside));
            AssertThat(Colours(city.Texture.GetImage())).IsGreater(100);
            Click(city, city.RoomOf(1));
        }
        else inside.Rows[1].EmitSignal(BaseButton.SignalName.Pressed);
        var properties = inside.GetNode<Tree>("%Properties");
        AssertThat(properties.GetRoot().GetChild(2).GetText(1)).IsEqual("Ethernet 12");
        AssertThat(city.CloseUp).IsFalse();   // it's all in view as it is
        inside.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        AssertThat(city.At(at) == home).IsTrue();
        await _runner.AwaitMillis(300);
        ShotOfAll($"flats-after-{choice}");
    }

    // 79 flats at once: a sign for each floor. Choosing one moves in to it, and the way back is through the whole block.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ABigBlockShowsItAllAndThenOneFlat(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city, _, at) = await OpenAtTheDisks(WithOne(Groups, LoadOrder, () => Members), Groups);
        var time = System.Diagnostics.Stopwatch.StartNew();
        Click(city, at);
        var inside = await WaitInside(79);
        Console.WriteLine($"79 flats, {choice}, {Method}: open after {time.Elapsed.TotalSeconds:F1} s");
        ShotOfAll($"block-{choice}");
        var back = inside.GetNode<Button>("%Back");
        if (Art.HasRooms)
        {
            FlatsAreInTheirPlaces(city, 79);
            AssertThat(Up(inside).Count).IsEqual(0);
            AssertThat(inside.Floors.Count(f => f.Visible)).IsEqual(10);
            NoSignsOverlap(city, inside.Floors);
            var far = city.Distance;
            time.Restart();
            Click(city, city.RoomOf(43));
            for (var i = 0; i < 100 && !(city.CloseUp && city.Open); i++) await _runner!.AwaitMillis(50);
            AssertThat(city.CloseUp).IsTrue();
            AssertThat(city.Distance).IsLess(far / 2);
            await _runner!.AwaitMillis(500);
            ShotOfAll($"block-one-{choice}");
            AssertThat(inside.Signs[43].Visible && inside.Signs[43].ButtonPressed).IsTrue();
            AssertThat(Up(inside).Count).IsBetween(4, 15);
            NoSignsOverlap(city, Up(inside));
            AssertThat(inside.Floors.Any(f => f.Visible)).IsFalse();
            AssertThat(back.Text).IsEqual("Back to the building");
            back.EmitSignal(BaseButton.SignalName.Pressed);
            for (var i = 0; i < 100 && city.CloseUp; i++) await _runner.AwaitMillis(50);
            await _runner.AwaitMillis(1000);
            AssertThat(city.CloseUp).IsFalse();
            AssertThat(city.Indoors && inside.IsVisibleInTree()).IsTrue();
            AssertThat(MathF.Abs(city.Distance - far)).IsLess(.01f);
        }
        AssertThat(back.Text).IsEqual("Back to the city");
        back.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
    }

    // Between one flat and ninety-nine, to be looked at: the smallest block, one with laundries, and the biggest.
    [TestCase(5)]
    [TestCase(33)]
    [TestCase(99)]
    public async Task EveryBlockHasRoomForItsOwn(int residents)
    {
        Main.Settings.Save(Choice.ThreeD);
        var (_, city, _, at) = await OpenAtTheDisks(WithOne("Thing", [.. Enumerable.Range(1, residents).Select(i => new Resident([("Name", $"Thing {i}")], ["Name"]))]), "Thing");
        ShotOfAll($"block-of-{residents}-outside");
        Click(city, at);
        await WaitInside(residents);
        ShotOfAll($"block-of-{residents}");
        if (Art.HasRooms) FlatsAreInTheirPlaces(city, residents);
    }

    // The front lifts off on the way in.
    [TestCase]
    public async Task TheFrontOfABlockLiftsOff()
    {
        if (!Art.HasRooms) return;
        Main.Settings.Save(Choice.ThreeD);
        var (_, city, home, _) = await OpenAtTheDisks(WithOne(Nets, Adapters), Nets);
        city.GoIn(home);
        city.Furnish(new Flats(city.Home, Nets, [.. Enumerable.Range(0, 16).Select(i => (bool?)(i < 3))]));
        foreach (var t in new[] { 1.5f, 1.9f, 2.5f })
        {
            city.Pose(t);
            await _runner!.AwaitMillis(300);
            Shot(city, $"front-off-{t:F1}");
        }
    }

    // What says who's in use can't be read: everyone is still shown, and nobody is called unused.
    [TestCase]
    public async Task ABlockOpensWithoutWhatItIsLinkedTo()
    {
        var (_, city, _, at) = await OpenAtTheDisks(WithOne(Groups, LoadOrder, () => throw new InvalidOperationException("the provider said no")), Groups);
        Click(city, at);
        var inside = await WaitInside(79);
        AssertThat(Tiles(inside)).IsEqual("79 instances");
    }

    [TestCase]
    public async Task ABlockThatIsTooSmallNowSaysSo()
    {
        var (_, city, _, at) = await OpenAtTheDisks(WithOne(Groups, LoadOrder, null, 6), Groups);
        Click(city, at);
        var says = Indoors.GetNode<Label>("%Says");
        for (var i = 0; i < 100 && (!says.IsVisibleInTree() || says.Text.StartsWith("Reading")); i++) await _runner!.AwaitMillis(50);
        AssertThat(says.Text).IsEqual($"The class has more than {Art.Holds(Art.Size(6))} instances now, so it's moving to a bigger building. Try again in a few minutes.");
        AssertThat(Indoors.Rows.Count).IsEqual(0);
    }

    // ---------- inside a shop and the warehouse (#85) ----------

    const string Processes = "Win32_Process", Threads = "Win32_Thread";
    static readonly string[] Programs = ["svchost.exe", "msedge.exe", "conhost.exe", "claude.exe", "explorer.exe", "System", "vmwp.exe"];
    // Fewer and fewer of each program, and one of many others.
    static string Program(int i) => i % 3 == 0 ? Programs[0] : i % 5 == 0 ? Programs[1] : i % 7 == 0 ? Programs[2] : i % 11 == 0 ? Programs[3] : i % 13 == 0 ? Programs[4] : $"app{i % 97}.exe";
    static Resident[] Running(int n) => [.. Enumerable.Range(0, n).Select(i => new Resident([("Name", Program(i)), ("Handle", $"{i * 4}"), ("WorkingSetSize", i % 60 == 1 ? (2UL << 30) + (ulong)i : (ulong)(i % 9 + 1) << 20)], ["Handle"]))];
    static Resident[] Jobs(int n) => [.. Enumerable.Range(0, n).Select(i => new Resident([("Handle", $"{i}"), ("ProcessHandle", $"{(i * i + i / 3) % 100 * 4}"), ("ThreadState", i % 400 == 0 ? 2u : 5u)], ["Handle"]))];

    async Task<Inside> WaitShop()
    {
        for (var i = 0; i < 400 && (Indoors.Crowd == null || !City.Open); i++) await _runner!.AwaitMillis(100);
        AssertThat(Indoors.Crowd != null && Indoors.IsVisibleInTree() && City.Open).IsTrue();
        await _runner!.AwaitMillis(500);
        return Indoors;
    }
    async Task Settled() { for (var i = 0; i < 100 && !City.Open; i++) await _runner!.AwaitMillis(50); await _runner!.AwaitMillis(400); }
    static string Text(Control row) => string.Join(" ", row.FindChildren("*", "Label", true, false).Select(l => ((Label)l).Text));
    static void Pick(OptionButton from, string text)
    {
        var n = Enumerable.Range(0, from.ItemCount).First(i => from.GetItemText(i) == text);
        from.Select(n);
        from.EmitSignal(OptionButton.SignalName.ItemSelected, n);
    }
    static void Ask(Inside inside, string property, string test, string value)
    {
        Pick(inside.GetNode<OptionButton>("%Property"), property);
        Pick(inside.GetNode<OptionButton>("%Test"), test);
        inside.GetNode<LineEdit>("%Value").Text = value;
        inside.GetNode<Button>("%Add").EmitSignal(BaseButton.SignalName.Pressed);
    }

    // Issue 85: a user can filter Win32_Process by name inside its building without leaving the app.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AShopHasAProductForEachProcess(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city, home, at) = await OpenAtTheDisks(WithOne(Processes, Running(250)), Processes);
        ShotOfAll($"shop-before-{choice}");
        Click(city, at);
        var inside = await WaitShop();
        ShotOfAll($"shop-{choice}");
        AssertThat(Tiles(inside)).StartsWith("250 instances|");
        AssertThat(string.Join("|", inside.Rows.Select(Text))).Contains("svchost.exe");
        AssertThat(inside.Rows.Count).IsEqual(Inside.Most);
        if (Art.HasRooms)
        {
            var shop = city.Shop!;
            AssertThat(shop.Goods.Sum(g => g.Who.Count)).IsEqual(250);
            AssertThat(shop.Goods.All(g => new Rect2(Vector2.Zero, city.Size).HasPoint(city.Spot(g.X, g.Y, g.Z)))).IsTrue();
            AssertThat(Up(inside).Count).IsGreater(4);
            NoSignsOverlap(city, Up(inside));
            // Clicking a product chooses that instance.
            var top = Enumerable.Range(0, shop.Goods.Count).First(n => city.RoomAt(city.Spot(shop.Goods[n].X, shop.Goods[n].Y + .12f, shop.Goods[n].Z)) == n);
            Click(city, city.Spot(shop.Goods[top].X, shop.Goods[top].Y + .12f, shop.Goods[top].Z));
            AssertThat(inside.GetNode<Tree>("%Properties").GetRoot().GetChild(1).GetText(1)).IsEqual($"{shop.Goods[top].Who[0] * 4}");
            await _runner!.AwaitMillis(300);
            ShotOfAll($"shop-one-{choice}");
        }

        // The question: what matches keeps its colour, the rest goes dark, and nothing moves.
        var goods = city.Shop?.Goods;
        inside.GetNode<Button>("%ShowOnly").ButtonPressed = true;   // as a real click leaves it
        inside.GetNode<Button>("%ShowOnly").EmitSignal(BaseButton.SignalName.Pressed);
        Ask(inside, "Name", "is", "svchost.exe");
        await _runner!.AwaitMillis(300);
        ShotOfAll($"shop-question-{choice}");
        AssertThat(Tiles(inside)).IsEqual("84 match|250 instances|33% of the shop");
        AssertThat(inside.Rows.Count).IsEqual(1);
        AssertThat(inside.GetNode<Button>("%See").Text).IsEqual("See these 84");
        if (Art.HasRooms)
        {
            AssertThat(ReferenceEquals(city.Shop!.Goods, goods)).IsTrue();
            for (var n = 0; n < goods!.Count; n++) AssertThat(city.IsLit(n)).IsEqual(goods[n].Who[0] % 3 == 0);
        }
        // All of them have to hold, and a chip takes its own away.
        Ask(inside, "WorkingSetSize", "more than", "1 GB");
        AssertThat(Tiles(inside)).StartsWith("0 match|");
        Ask(inside, "WorkingSetSize", "more than", "lots");
        AssertThat(inside.GetNode<Label>("%Wrong").Text).IsNotEqual("");
        var chips = inside.GetNode("%Chips").GetChildren().OfType<Button>().ToList();
        AssertThat(chips.Count).IsEqual(2);
        chips[0].EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(Tiles(inside)).StartsWith("5 match|");
        // Everyone in a list, and one of them chosen there.
        inside.GetNode<Button>("%See").EmitSignal(BaseButton.SignalName.Pressed);
        var several = inside.GetNode<Tree>("%Several");
        AssertThat(several.IsVisibleInTree() && several.GetRoot().GetChildCount() == 5).IsTrue();
        several.GetRoot().GetChild(0).Select(0);
        several.EmitSignal(Tree.SignalName.ItemSelected);
        AssertThat(inside.GetNode<Tree>("%Properties").GetRoot().GetChild(1).GetText(1)).IsEqual("964");   // the one with the most memory comes first
        await _runner.AwaitMillis(300);
        ShotOfAll($"shop-list-{choice}");
        inside.GetNode("%Chips").GetChildren().OfType<Button>().Single().EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(Tiles(inside)).StartsWith("250 instances|");
        if (Art.HasRooms) AssertThat(Enumerable.Range(0, 250).All(city.IsLit)).IsTrue();

        inside.GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
        AssertThat(city.At(at) == home).IsTrue();
        // Nothing of it is left for the next one.
        AssertThat(inside.Crowd == null && city.Shop == null).IsTrue();
        AssertThat(inside.GetNode<Button>("%ShowOnly").ButtonPressed).IsFalse();
        await _runner.AwaitMillis(300);
        ShotOfAll($"shop-after-{choice}");
    }

    // Another way to sort puts everything on other shelves.
    [TestCase]
    public async Task TheShelvesCanBeSortedAnotherWay()
    {
        var rules = Enumerable.Range(0, 459).Select(i => new Resident([("DisplayName", $"Rule {i}"), ("Direction", (ushort)(1 + i % 3 / 2)), ("Enabled", (ushort)(1 + i % 2)), ("DisplayGroup", $"Group {i * i % 23}")], ["DisplayName"])).ToArray();
        var (_, city, _, at) = await OpenAtTheDisks(WithOne("MSFT_NetFirewallRule", rules), "MSFT_NetFirewallRule");
        Click(city, at);
        var inside = await WaitShop();
        ShotOfAll("rules");
        AssertThat(string.Join("|", inside.Rows.Select(Text))).IsEqual("Inbound 306|Outbound 153");
        Pick(inside.GetNode<OptionButton>("%By"), "DisplayGroup");
        await _runner!.AwaitMillis(500);
        ShotOfAll("rules-by-group");
        AssertThat(Text(inside.Rows[0])).StartsWith("Group ");
        if (Art.HasRooms) AssertThat(city.Shop!.Goods.Sum(g => g.Who.Count)).IsEqual(459);
    }

    // A big building: picking a group moves the view in to its shelves, and the way back is through the whole building.
    [TestCase("TwoD", 4469)]
    [TestCase("ThreeD", 4469)]
    [TestCase("ThreeD", 700)]
    [TestCase("ThreeD", 1900)]
    public async Task ABigShopShowsItAllAndThenOneGroup(string choice, int count)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (_, city, home, at) = await OpenAtTheDisks(WithOne(Threads, Jobs(count), () => Running(100), Math.Min(count, Art.Top)), Threads);
        ShotOfAll($"threads-{count}-before-{choice}");
        var time = System.Diagnostics.Stopwatch.StartNew();
        Click(city, at);
        var inside = await WaitShop();
        Console.WriteLine($"{count} threads, {choice}, {Method}: open after {time.Elapsed.TotalSeconds:F1} s");
        ShotOfAll($"threads-{count}-{choice}");
        AssertThat(Tiles(inside)).StartsWith($"{count:N0} instances|");
        var back = inside.GetNode<Button>("%Back");
        inside.Rows[1].EmitSignal(BaseButton.SignalName.Pressed);
        var group = inside.Picked;
        AssertThat(group.Count).IsGreater(1);
        AssertThat(inside.GetNode<Button>("%See").Text).StartsWith($"See the {group.Count:N0} ");
        if (Art.HasRooms)
        {
            NoSignsOverlap(city, Up(inside));
            await Settled();
            ShotOfAll($"threads-{count}-near-{choice}");
            AssertThat(city.CloseUp).IsTrue();
            AssertThat(back.Text).IsEqual("Back to the building");
            AssertThat(Up(inside).Count()).IsEqual(1);   // only the chosen group's
            var goods = city.Shop!.Goods;
            for (var n = 0; n < goods.Count; n++) AssertThat(city.IsLit(n)).IsEqual(goods[n].Who.Any(group.Contains));
            AssertThat(goods.Where((_, n) => city.IsLit(n)).All(g => new Rect2(Vector2.Zero, city.Size).HasPoint(city.Spot(g.X, g.Y, g.Z)))).IsTrue();
            NoSignsOverlap(city, Up(inside));
            back.EmitSignal(BaseButton.SignalName.Pressed);
            await Settled();
            AssertThat(city.CloseUp || !city.Indoors).IsFalse();
            AssertThat(Enumerable.Range(0, goods.Count).All(city.IsLit)).IsTrue();
        }
        AssertThat(back.Text).IsEqual("Back to the city");
        back.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitOutside();
    }

    // More than are ever read, and a class that's too slow for that: both open, and say that it isn't everything.
    [TestCase(false)]
    [TestCase(true)]
    public async Task AClassThatIsTooBigSaysSo(bool slow)
    {
        Main.CrowdLimit = TimeSpan.FromSeconds(slow ? 1 : 60);
        try
        {
            var many = Enumerable.Range(0, Art.Most + 5).Select(i => new Resident([("Name", $"Thing {i}"), ("Kind", $"kind {i % 12}")], ["Name"])).ToArray();
            var reader = WithOne("Thing", many, null, Art.Top);
            var (_, city, _, at) = await OpenAtTheDisks(reader with { Residents = (ns, c, most, stop) => { if (slow && most > Art.Top + 1) { stop.WaitHandle.WaitOne(20000); stop.ThrowIfCancellationRequested(); } return reader.Residents(ns, c, most, stop); } }, "Thing");
            Click(city, at);
            var inside = await WaitShop();
            var read = slow ? Art.Top : Art.Most;
            AssertThat(Tiles(inside)).StartsWith($"{read:N0} instances|");
            AssertThat(inside.GetNode<Label>("%About").Text).IsEqual($"Only the first {read:N0} instances were read. There are more.");
            ShotOfAll($"too-many-{slow}");
        }
        finally { Main.CrowdLimit = TimeSpan.FromSeconds(45); }
    }

    // This device's own processes and devices, read by the app itself.
    [TestCase("Win32_Process")]
    [TestCase("Win32_Service")]
    public async Task ThisDevicesOwnAreInTheShop(string name)
    {
        Main.Settings.Save(Choice.ThreeD);
        var own = Wmi.Reader.Residents(@"root\cimv2", name, 5000, CancellationToken.None).Count;
        if (own < 100) { Console.WriteLine($"{own} here, which isn't a shop"); return; }
        var (_, city, _, at) = await OpenAtTheDisks(WithOne(name, [], null, own) with { Residents = (_, _, most, stop) => Wmi.Reader.Residents(@"root\cimv2", name, most, stop) }, name);
        Click(city, at);
        await WaitShop();
        ShotOfAll($"device-{name}");
    }

    // The three classes that #85 names, as they are on this device. Each opens to the inside of the very building that's on the map, with everyone in it.
    [TestCase("TwoD", "Win32_LogicalDisk")]
    [TestCase("ThreeD", "Win32_LogicalDisk")]
    [TestCase("TwoD", "Win32_NetworkAdapter")]
    [TestCase("ThreeD", "Win32_NetworkAdapter")]
    [TestCase("TwoD", "Win32_Process")]
    [TestCase("ThreeD", "Win32_Process")]
    public async Task ThisDevicesOwnOpenToTheInsideThatMatches(string choice, string name)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var own = Wmi.Reader.Residents(@"root\cimv2", name, 5000, CancellationToken.None).Count;
        AssertThat(own).IsGreater(0);
        var read = 0;
        var (_, city, home, at) = await OpenAtTheDisks(WithOne(name, [], null, own) with
        {
            Residents = (_, asked, most, stop) => { var all = Wmi.Reader.Residents(@"root\cimv2", asked, most, stop); if (asked == name) read = all.Count; return all; }
        }, name);
        var outside = CityView.ModelOf(home, city.SizeOf(home));
        if (Art.HasRooms) AssertThat(outside.Trade != null ? "shop" : outside.Flats != null ? "flats" : "house").IsEqual(own < 5 ? "house" : own < 100 ? "flats" : "shop");
        Click(city, at);
        for (var i = 0; i < 300 && (Indoors.Rows.Count == 0 || !city.Open); i++) await _runner!.AwaitMillis(100);
        await _runner!.AwaitMillis(500);
        ShotOfAll($"device-{name}-{choice}");
        AssertThat(city.Open && city.Home == outside).IsTrue();
        AssertThat(Tiles(Indoors)).Contains($"{read} instance");
        if (Art.HasRooms) AssertThat(city.Shop is { } shop ? shop.Goods.Sum(g => g.Who.Count) : Indoors.Signs.Count).IsEqual(read);
    }

    [TestCase]
    public async Task TheListIsDrawn()
    {
        await Open();
        await _runner!.AwaitMillis(500);
        var img = _runner.Scene().GetViewport().GetTexture().GetImage();
        Directory.CreateDirectory(Path.Combine(Here(), "out"));
        img.SavePng(Path.Combine(Here(), "out", $"list-{Method}.png"));
        AssertThat(Colours(img)).IsGreater(20);
    }

    [TestCase]
    public async Task WhatCannotBeReadIsMarkedWithTheFullReasonOnHover()
    {
        Main.Reader = Fake;
        var (heading, towns) = await Open(10);
        AssertThat(heading).IsEqual("6 classes in 4 namespaces. 1 fenced off, 1 under roadworks.");
        AssertThat(string.Join("\n", towns.Select(t => $"{t.GetText(0)} | {t.GetText(1)} | {t.GetTooltipText(1)}"))).IsEqual(string.Join("\n",
            "root | 3 classes | ",
            @"root\broken | Roadworks. Couldn't read: an error | the planned reason",
            @"root\good | 3 classes | ",
            @"root\locked | Fenced off: you don't have permission | no entry"));
    }

    [TestCase]
    public async Task OpeningAClassSaysWhetherItCanBeRead()
    {
        using var go = new ManualResetEventSlim();
        Census.Limit = TimeSpan.FromSeconds(60);
        Main.Reader = Fake with { Count = (_, _, _, _) => { go.Wait(50000); return null; } };   // one that's counted would show its building
        var (_, towns) = await Open(10);
        var good = towns.Single(t => t.GetText(0) == @"root\good");
        good.Collapsed = false;
        foreach (var c in good.GetChildren())
        {
            c.Select(0);
            List.EmitSignal(Tree.SignalName.ItemActivated);   // what a double-click or Enter sends
            for (int i = 0; i < 50 && (c.GetText(1) is "" or "Reading..."); i++) await _runner!.AwaitMillis(100);
        }
        AssertThat(string.Join("\n", good.GetChildren().Select(c => $"{Raw(c)} | {c.GetText(1)} | {c.GetTooltipText(1)}"))).IsEqual(string.Join("\n",
            "Denied | Fenced off: you don't have permission | not for you",
            "Failed | Roadworks. Couldn't read: an error | the provider said no",
            "Fine | Can be read | "));
        go.Set();
    }

    [TestCase]
    public async Task TheWindowStaysResponsiveWhileItReads()
    {
        using var go = new ManualResetEventSlim();
        Main.Reader = Fake with { Namespaces = (_, _) => [], Classes = (_, _) => { go.Wait(20000); return ["Win32_Late"]; } };
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        await _runner.AwaitMillis(500);   // frames go by while the read is still held
        var heading = _runner.Scene().GetNode<Label>("%Heading");
        AssertThat(heading.Text).IsEqual("Reading this device's namespaces...");
        go.Set();
        for (int i = 0; i < 50 && heading.Text.StartsWith("Reading"); i++) await _runner.AwaitMillis(100);
        AssertThat(heading.Text).IsEqual("1 class in 1 namespace");
    }

    [TestCase]
    public async Task ItSaysHowItDraws()
    {
        Main.Reader = Fake;
        await Open(10);
        var how = _runner!.Scene().GetNode<Label>("%Drawing").Text;
        AssertThat(how.StartsWith(Method == "gl_compatibility" ? "2D (automatic)" : "3D (chosen in Settings)")).IsTrue();
        AssertThat(how.Contains(RenderingServer.GetVideoAdapterName())).IsTrue();
        AssertThat(_restarts.Count).IsEqual(0);
    }

    // On a software adapter in the 3D renderer the app starts again in the other one, and this copy reads nothing.
    [TestCase("Automatic")]
    [TestCase("ThreeD")]
    public async Task ItsRendererFitsTheAdapter(string choice)
    {
        var reads = 0;
        Main.Reader = Fake with { Classes = (_, _) => { Interlocked.Increment(ref reads); return []; } };
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.HasRestarted = false;
        var restart = Method != "gl_compatibility" && Drawing.IsSoftware(RenderingServer.GetVideoAdapterName());
        _runner = ISceneRunner.Load("res://Main.tscn", true);
        await _runner.AwaitMillis(1000);
        AssertThat(string.Join("|", _restarts)).IsEqual(restart ? "--rendering-method gl_compatibility --rendering-driver opengl3_angle -- --restarted" : "");
        AssertThat(reads > 0).IsEqual(!restart);
    }

    // Opens Settings, and picks the entry at this place in the list as a user would.
    async Task<(ConfirmationDialog dialog, OptionButton view, Label hint)> PickInSettings(int index)
    {
        Main.Reader = Fake;
        await Open(10);
        var scene = _runner!.Scene();
        scene.GetNode<Button>("%Settings").EmitSignal(BaseButton.SignalName.Pressed);
        await _runner.AwaitMillis(200);
        var dialog = scene.GetNode<ConfirmationDialog>("%SettingsDialog");
        AssertThat(dialog.Visible).IsTrue();
        AssertThat(dialog.Exclusive).IsFalse();   // or the app can't be closed while Settings is open
        AssertThat(dialog.GetOkButton().Disabled).IsTrue();   // nothing is changed yet
        var view = scene.GetNode<OptionButton>("%View");
        AssertThat(string.Join("|", Enumerable.Range(0, view.ItemCount).Select(view.GetItemText))).IsEqual("Automatic|3D|2D");
        view.Select(index);
        view.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        return (dialog, view, scene.GetNode<Label>("%Hint"));
    }

    [TestCase]
    public async Task SettingsKeepTheChoiceAndRestart()
    {
        var other = Method == "gl_compatibility" ? 1 : 2;
        var (dialog, _, _) = await PickInSettings(other);
        AssertThat(dialog.GetOkButton().Disabled).IsFalse();
        AssertThat(_restarts.Count).IsEqual(0);
        dialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
        AssertThat(new Settings(_dir).Choice == (Choice)other).IsTrue();
        AssertThat(_restarts.Count == 1 && _restarts[0] == "").IsTrue();   // a plain start: the new copy decides
    }

    [TestCase]
    public async Task ChoosingThreeDWithoutAGraphicsCardSaysItIsSlow()
    {
        var (_, view, hint) = await PickInSettings(1);
        AssertThat(hint.Text.Contains("slow")).IsEqual(Drawing.IsSoftware(RenderingServer.GetVideoAdapterName()));
        view.Select(2);
        view.EmitSignal(OptionButton.SignalName.ItemSelected, 2);
        AssertThat(hint.Text.Contains("slow")).IsFalse();
    }

    // Here a file stands where the settings folder should go.
    [TestCase]
    public async Task SettingsThatCannotBeSavedSayWhyAndDoNotRestart()
    {
        var (dialog, _, hint) = await PickInSettings(2);
        var taken = Path.Combine(_dir, "taken");
        File.WriteAllText(taken, "");
        Main.Settings = new Settings(taken);
        dialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
        AssertThat(hint.Text.StartsWith("Couldn't save")).IsTrue();
        AssertThat(dialog.Visible).IsTrue();
        AssertThat(_restarts.Count).IsEqual(0);
    }
}
