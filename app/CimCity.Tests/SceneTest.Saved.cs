// Saving the city and opening a saved one (#91, statements 16 and 54): a frozen snapshot, and back to the live city.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    static readonly string UsualFolder = Main.CitiesFolder;
    string SavedIn => Main.CitiesFolder = Path.Combine(_dir, "cities");
    Cities Dialog => _runner!.Scene().GetNode<Cities>("%Cities");
    Control Banner => _runner!.Scene().GetNode<Control>("%Banner");
    string BannerSays => _runner!.Scene().GetNode<Label>("%BannerText").Text;
    static string FilesIn(string folder) => !Directory.Exists(folder) ? "" : string.Join("|", Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Order().Select(f => $"{f} {File.GetLastWriteTimeUtc(f):O}"));
    static void Push(Node button) => ((Button)button).EmitSignal(BaseButton.SignalName.Pressed);
    static Button In(Control row, string name) => (Button)row.FindChild(name, true, false);

    async Task OpenDialog(int rows)
    {
        Push(_runner!.Scene().GetNode("%OpenCities"));
        await Until(() => Dialog.Visible && Dialog.Rows.Count == rows);
        AssertThat(Dialog.Exclusive).IsFalse();
        await _runner.AwaitMillis(200);
    }

    async Task SaveAs(string name, int before = 0)
    {
        await OpenDialog(before);
        Dialog.GetNode<LineEdit>("%Name").Text = name;
        Push(Dialog.GetNode("%Save"));
        await Until(() => Dialog.Rows.Count == before + 1);
        AssertThat(Dialog.Says).IsEqual($"Saved: {name}");
    }

    async Task OpenSaved(int rows = 1, int which = 0)
    {
        await OpenDialog(rows);
        Push(In(Dialog.Rows[which], "Open"));
        await Until(() => Main_.Snapshot != null && !Dialog.Visible);
        await _runner!.AwaitMillis(300);
    }
    Main Main_ => (Main)_runner!.Scene();

    async Task<Image> Seen(string name, Vector2 middle, float wide)
    {
        City.Look(middle, wide);
        await _runner!.AwaitMillis(400);
        return Shot(City, name);
    }

    // The share of the picture that isn't the same, give or take what a card rounds.
    static float Differs(Image a, Image b)
    {
        AssertThat(a.GetSize() == b.GetSize()).IsTrue();
        var (n, all) = (0, 0);
        for (var y = 0; y < a.GetHeight(); y += 2)
            for (var x = 0; x < a.GetWidth(); x += 2, all++)
                if (a.GetPixel(x, y) is var p && b.GetPixel(x, y) is var q && Math.Max(Math.Max(Math.Abs(p.R - q.R), Math.Abs(p.G - q.G)), Math.Abs(p.B - q.B)) > .05f) n++;
        return n / (float)all;
    }

    // The app is closed and started again on a device that has changed since. The city that was saved after a building grew is the same in every way.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ACitySavedAfterGrowthComesBackTheSame(string choice)
    {
        AssertThat(UsualFolder).IsEqual(Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "CimCity", "cities"));
        var (roams, folder) = (Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "CimCity"), SavedIn);
        var before = FilesIn(roams);
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.Fresh = TimeSpan.FromMilliseconds(200);
        var (main, city) = await OpenCity();
        var fine = Homes(main).First(b => b.Class == "Fine");
        city.Look(new Vector2(fine.At.X, fine.At.Y), 10);
        _fine = 3000;
        await Until(() => city.Moving > 0);
        await Until(() => Homes(main).Where(b => b.Class == "Fine").All(b => city.SizeOf(b) == Art.Size(3000)) && city.Moving == 0, 90);
        await _runner!.AwaitMillis(1500);
        Vector2 near = new(fine.At.X, fine.At.Y), far = city.Middle;
        var (plan, sizes, marks) = (main.City!.Fingerprint(), Homes(main).Select(city.SizeOf).ToList(), Homes(main).Select(city.MarkOf).ToList());
        var was = new[] { await Seen($"saved-before-near-{choice}", near, 12), await Seen($"saved-before-far-{choice}", far, 60) };
        await SaveAs("After it grew");
        await _runner.AwaitMillis(200);
        ShotOfAll($"saved-dialog-{choice}");
        AssertThat(Directory.GetFiles(folder).Length).IsEqual(1);

        // Another day: there's another class, and everything has another size.
        _runner.Dispose();
        _fine = 3;
        (main, city) = await OpenCityOf(Fake with { Classes = (ns, stop) => ns == @"root\good" ? ["Denied", "Failed", "Fine", "New", "Newer", "Newest"] : Fake.Classes(ns, stop) });
        AssertThat(main.Snapshot == null && !Banner.Visible).IsTrue();   // it always opens on the device
        AssertThat(main.City!.Fingerprint()).IsNotEqual(plan);
        await OpenSaved();
        AssertThat(main.City!.Fingerprint()).IsEqual(plan);
        AssertThat(Homes(main).Select(city.SizeOf).SequenceEqual(sizes)).IsTrue();
        AssertThat(Homes(main).Select(city.MarkOf).SequenceEqual(marks)).IsTrue();
        AssertThat(Banner.IsVisibleInTree()).IsTrue();
        AssertThat(BannerSays).StartsWith("Saved city: After it grew, ").EndsWith(". Nothing here is live.").Contains($"{DateTime.Now:yyyy}");
        // The banner takes some height, so the picture is made as high as it was.
        Banner.Hide();
        await _runner!.AwaitMillis(200);
        AssertThat(Differs(was[0], await Seen($"saved-after-near-{choice}", near, 12))).IsLess(.001f);
        AssertThat(Differs(was[1], await Seen($"saved-after-far-{choice}", far, 60))).IsLess(.001f);
        Banner.Show();
        fine = Homes(main).First(b => b.Class == "Fine");
        city.Look(near, 12);
        await _runner.AwaitMillis(300);
        city._GuiInput(new InputEventMouseMotion { Position = city.On(near, .1f) });
        AssertThat(SignText).Contains("2,000 instances or more\nThat was when the city was saved, on ");
        ShotOfAll($"saved-open-{choice}");
        AssertThat(FilesIn(roams)).IsEqual(before);
        AssertThat(string.Join("|", Directory.GetFileSystemEntries(_dir).Select(Path.GetFileName).Order())).IsEqual("cities|settings.json");
    }

    // The search, going direct, the tour, a closed building and the list all work in it, and none of them asks the device for anything.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task NothingIsReadWhileASavedCityIsOpen(string choice)
    {
        _ = SavedIn;
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        (Main.Fresh, Main.Often, Main.Hurry) = (TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(200), 4);
        var reads = 0;
        T Counted<T>(T value) { Interlocked.Increment(ref reads); return value; }
        Main.Processes = () => Counted<IReadOnlyList<Proc>>([]);
        (Main.Glance, Main.Lists, Main.Pace) = (TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100), .01);
        Main.Counters = () => Counted(new Counters(reads, reads * 2, 100, 50));
        Main.Looks = new Looks { Hung = () => Counted<IReadOnlyList<HungWindow>>([]), Services = () => Counted<IReadOnlyList<ServiceLook>>([]) };
        Main.Wires = new(() => Counted<IReadOnlyList<Tcp>>([]), () => 0, () => 0, () => new HashSet<int>(), _ => new MemoryStream());
        var all = Apart(4);
        var (main, city) = await OpenCityOf(new Reader((a, t) => Counted(all).Namespaces(a, t), (a, t) => Counted(all).Classes(a, t), (a, b, t) => Counted(all).Class(a, b, t), (a, b, n, t) => Counted(all).Count(a, b, n, t))
            { Residents = (a, b, n, t) => Counted(all).Residents(a, b, n, t), Links = (a, b, t) => Counted(all).Links(a, b, t), Shape = (a, b, t) => Counted(all).Shape(a, b, t) });
        city.Look(city.Middle + new Vector2(2, 1), 33);
        var (plan, view, wide, heading, rows) = (main.City, city.Middle, city.Wide, main.GetNode<Label>("%Heading").Text, List.GetRoot().GetChildCount());
        await SaveAs("Quiet");
        await OpenSaved();
        await _runner!.AwaitMillis(1500);   // what had begun is finished
        var then = reads;
        AssertThat(List.GetRoot().GetChildren().Count(r => r.Visible)).IsEqual(3);

        // Direct, and the building stays shut.
        var disks = Homes(main).First(b => b.Class == "Win32_LogicalDisk");
        await Search("logicaldisk");
        Push(Direct(Finder.Rows[0]));
        await _runner.AwaitMillis(600);
        AssertThat(city.Indoors && !city.Furnished && Indoors.IsVisibleInTree()).IsTrue();
        AssertThat(Indoors.GetNode<Label>("%Key").Text).StartsWith("In the building: nobody. A saved city has its buildings, and not their residents. The class had 4 instances when the city was saved, on ");
        AssertThat(Tiles(Indoors)).IsEqual("4 instances");
        ShotOfAll($"saved-inside-{choice}");
        Push(Indoors.GetNode("%Back"));
        await WaitOutside();
        // By taxi.
        await Search("logicaldisk");
        Push(TourOf(Finder.Rows[0]));
        AssertThat(main.Tour != null).IsTrue();
        await Until(() => city.Moving > 0);
        await Until(() => main.Tour == null && city.Indoors);
        Push(Indoors.GetNode("%Back"));
        await WaitOutside();
        // A row in the list, and a click on the map.
        var row = List.GetRoot().GetChildren().Where(r => r.Visible).SelectMany(r => r.GetChildren()).First(r => Raw(r) == "Win32_LogicalDisk");
        row.Select(0);
        List.EmitSignal(Tree.SignalName.ItemActivated);
        await Until(() => city.Indoors);
        Push(Indoors.GetNode("%Back"));
        await WaitOutside();
        city.Look(new Vector2(disks.At.X, disks.At.Y), 12);
        await _runner.AwaitMillis(300);
        Click(city, city.On(new Vector2(disks.At.X, disks.At.Y), .1f));
        await Until(() => city.Indoors);
        await _runner.AwaitMillis(1500);
        AssertThat(reads).IsEqual(then);

        // Back, from inside a building: the live city is where it was, and goes on.
        Push(main.GetNode("%GoLive"));
        AssertThat(main.Snapshot == null && !Banner.IsVisibleInTree() && !city.Indoors && !Indoors.Visible && List.IsVisibleInTree()).IsTrue();
        AssertThat(ReferenceEquals(main.City, plan)).IsTrue();
        AssertThat(city.Middle.DistanceTo(view) < .01f && Math.Abs(city.Wide - wide) < .01f).IsTrue();
        AssertThat(main.GetNode<Label>("%Heading").Text).IsEqual(heading);
        AssertThat(List.GetRoot().GetChildCount() == rows && List.GetRoot().GetChildren().All(r => r.Visible)).IsTrue();
        AssertThat(main.Residents(disks)).IsEqual("4 instances");
        AssertThat(city.SizeOf(disks)).IsEqual(Art.Size(4));
        var resumed = reads;
        await Until(() => reads > resumed + 3);
        // A building opens again, with its residents.
        await Search("logicaldisk");
        Push(Direct(Finder.Rows[0]));
        await WaitInside(4);
    }

    // The railway, the trams, the metro, the weather and the night are those of the moment it was saved, and the live ones are back afterwards.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ASavedCityHasItsLinesItsWeatherAndItsNight(string choice)
    {
        _ = SavedIn;
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.Clock = () => new DateTime(2027, 1, 1, 23, 0, 0);
        Main.Glance = TimeSpan.FromMilliseconds(100);
        var hosts = 0;
        var (main, city) = await OpenCityOf(WithTransit() with { Hosts = _ => { Interlocked.Increment(ref hosts); return [new(4711, @"root\CIMV2", "cimwin32", "DefaultNetworkServiceHost")]; } });
        await Until(() => main.Metro?.Lines.Count > 0);
        await Weather(city, 60, 40, Sky.Smog);
        await Until(() => city.Level == .6f);
        var (rails, line, live, metro) = (main.City!.Rails, main.Trams!.Lines[0], main.City, main.Metro!);
        var station = rails.Stations[1];
        var plots = main.City.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings).Select(b => b.At).ToHashSet();
        var on = main.Trams.Track.Keys.First(c => main.Trams.LinesAt(c).Count == 1 && !metro.Lines.Any(l => l.Street == c) && !Enumerable.Range(1, 3).Any(n => plots.Contains(new Cell(c.X, c.Y + n))));   // in 3D a tall building would be in front of it
        var b = line.Family.First(b => metro.Of(b) != null);
        var (x, y) = metro.Lines[0].Point(0);
        Vector2 door = new((float)x, (float)y), tower = city.Tower!.Value;
        async Task<string> Told(Vector2 at, float wide) { city.Look(at, wide); await _runner!.AwaitMillis(200); return await SignAt(city, at); }
        async Task<string[]> All() => [await Told(Tile(station.Plot), 14), await Told(Tile(on), 20), await Told(door, 10), await Told(Tile(b.At), 14)];
        var was = await All();
        AssertThat(was[0]).StartsWith("Railway station of ");
        AssertThat(was[1]).StartsWith("Tram line CIM_");
        AssertThat(was[2]).StartsWith("Metro station\n");
        city.Look(Tile(line.Place.Centre), 45);
        await _runner!.AwaitMillis(300);
        Control banner = Banner, sign = main.GetNode<Control>("%Sign");
        sign.Hide();
        await _runner.AwaitMillis(200);
        var before = Seen(city, $"saved-lines-live-{choice}");
        await SaveAs("At night");

        // It's noon by now, and the device has nothing to do.
        Main.Clock = () => new DateTime(2027, 1, 2, 12, 0, 0);
        (_cpu, _used) = (5, 80);
        await OpenSaved();
        AssertThat(city.Day == 0 && !city.Fading && city.Sky == (float)Sky.Smog && city.Level == .6f).IsTrue();
        AssertThat(main.GetNode<Label>("%Weather").Text).StartsWith("Smog: CPU 60%, memory 40% used").EndsWith(", when the city was saved");
        AssertThat(main.FindChild("Summary", true, false) is Button { Disabled: true }).IsTrue();
        main.GetNode<OptionButton>("%Hours").EmitSignal(OptionButton.SignalName.ItemSelected, (int)Hours.Day);
        var now = await All();
        AssertThat(string.Join("\n---\n", now[..3])).IsEqual(string.Join("\n---\n", was[..3]));
        AssertThat(now[3]).Contains($"Inherits from {line.Ancestor}").Contains($"Tram line {line.Ancestor}").Contains("That was when the city was saved, on ");
        AssertThat(await Told(tower, 8)).StartsWith("Water tower\n").Contains("40% used").Contains("That was when the city was saved, on ");
        city.Look(Tile(line.Place.Centre), 45);
        await _runner.AwaitMillis(2000);
        AssertThat(city.Day).IsEqual(0f);
        AssertThat(city.Moving + city.Riding).IsEqual(0);
        sign.Hide();
        banner.Hide();   // it takes some height
        await _runner.AwaitMillis(300);
        AssertThat(Differs(before, Seen(city, $"saved-lines-{choice}"))).IsLess(.12f);   // the trains and trams are gone, and the haze may have moved
        banner.Show();
        await _runner.AwaitMillis(300);
        ShotOfAll($"saved-night-{choice}");

        // Underground too, without the process that serves it.
        var button = main.GetNode<Button>("%Settings").GetParent().GetNode<Button>("Metro");
        AssertThat(button.Disabled).IsFalse();
        button.ButtonPressed = true;
        await _runner.AwaitMillis(500);
        AssertThat(city.Underground && city.ShownLines.Count == metro.Lines.Count && !ReferenceEquals(main.Metro, metro)).IsTrue();
        AssertThat(await SignAt(city, door)).Contains(@"classes in root\cimv2").NotContains("Runs now");
        ShotOfAll($"saved-metro-{choice}");
        // The night is over the streets and not over the lines.
        var (below, red) = (city.Texture.GetImage(), new Color(Metro.Colours[metro.Lines[0].Colour]));
        AssertThat(Enumerable.Range(0, below.GetWidth() * below.GetHeight()).Select(n => below.GetPixel(n % below.GetWidth(), n / below.GetWidth()))
            .Min(p => Math.Abs(p.R - red.R) + Math.Abs(p.G - red.G) + Math.Abs(p.B - red.B))).IsLess(.3f);
        AssertThat(hosts).IsEqual(0);

        Push(main.GetNode("%GoLive"));
        AssertThat(city.Underground || button.ButtonPressed || button.Disabled).IsFalse();
        AssertThat(ReferenceEquals(main.City, live) && ReferenceEquals(main.Metro, metro)).IsTrue();
        await Until(() => city.Day == 1);
        await Until(() => city.Level == .2f);
        AssertThat(main.GetNode<Label>("%Weather").Text).NotContains("saved");
        AssertThat(main.FindChild("Summary", true, false) is Button { Disabled: false, Text: "No emergencies" }).IsTrue();
        var again = await All();
        AssertThat(string.Join("\n---\n", again)).IsEqual(string.Join("\n---\n", was));
        city.Look(Tile(line.Place.Centre), 45);
        await Until(() => city.Riding > 0);
        ShotOfAll($"saved-lines-back-{choice}");
    }

    // Classes that come and go: in the file as they were, and while a saved city is open they wait.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task WhatCameAndWentIsInItAndNothingIsLostMeanwhile(string choice)
    {
        _ = SavedIn;
        var (main, city) = await OpenGrowing(choice);
        await _runner!.AwaitMillis(1500);   // every list has been read again
        lock (_classes) _classes.Remove("Win32_Thing5");   // that takes 5 seconds to be sure of
        await Wait(() => main.City!.Removed.Count == 1, 20);
        lock (_classes) _classes.Add("Contoso_Newcomer");
        await Wait(() => main.City!.Added.Count == 1, 20);
        var (live, came, went) = (main.City!, main.City!.Added.Single().Building, main.City.Removed.Single());
        AssertThat(main.Sites!.On(came) is { Bare: true }).IsTrue();
        var heading = main.GetNode<Label>("%Heading");
        AssertThat(heading.Text).IsEqual("152 classes in 2 namespaces");   // one more and one less
        await SaveAs("In between");
        await OpenSaved();
        AssertThat(heading.Text).IsEqual("152 classes in 2 namespaces");
        AssertThat(ReferenceEquals(main.City, live)).IsFalse();
        AssertThat(Homes(main).Contains(came) && main.City!.Removed.Single() == went).IsTrue();
        city.Look(Tile(went.At), 9);
        await _runner.AwaitMillis(300);
        AssertThat(SignAt(city, went)).Contains("This class was deleted. Its building was still there when the city was saved, on ");
        Click(city, city.On(Tile(went.At), .05f));
        AssertThat(city.Indoors).IsFalse();
        ShotOfAll($"saved-boarded-{choice}");
        city.Look(Tile(came.At), 9);
        await _runner.AwaitMillis(300);
        AssertThat(SignAt(city, came)).Contains("Contoso_Newcomer").NotContains("Under construction");
        await Search("Thing5 ");
        AssertThat(Finder.Rows.Any(r => Says(r).Contains("Win32_Thing5\n") || Says(r).EndsWith("Win32_Thing5"))).IsFalse();
        await Press(Key.Escape);
        // More of it while the saved city is open.
        lock (_classes) { _classes.Add("Contoso_Second"); _classes.Remove("Win32_Thing7"); }
        await _runner.AwaitMillis(7000);
        AssertThat($"{live.Added.Count} {live.Removed.Count} {main.City.Added.Count} {main.City.Removed.Count}").IsEqual("1 1 0 1");

        Push(main.GetNode("%GoLive"));
        city.Look(Tile(came.At), 9);
        await _runner.AwaitMillis(300);
        AssertThat(SignAt(city, came)).Contains("Under construction. New class");
        await Wait(() => live.Added.Count == 2 && live.Removed.Count == 2, 20);
        AssertThat(string.Join(" ", live.Added.Select(a => a.Building.Class))).IsEqual("Contoso_Newcomer Contoso_Second");
        AssertThat(string.Join(" ", live.Removed.Select(b => b.Class).Order())).IsEqual("Win32_Thing5 Win32_Thing7");
        await Wait(() => main.Residents(came) == "2 instances" && main.Garbage.Out.Count == 0, 90);
        // Both plots are parks by now, and stay that after another round.
        await OpenSaved();
        Push(main.GetNode("%GoLive"));
        city.Look(Tile(went.At), 9);
        await _runner.AwaitMillis(300);
        AssertThat(SignAt(city, went)).IsEqual("");
        AssertThat(city.SizeOf(came)).IsEqual(Art.Size(2));
        ShotOfAll($"saved-parks-{choice}");
    }

    // In the background a saved city stands still too, and when it's back the live one is still not read.
    [TestCase]
    public async Task ASavedCityRestsInTheBackground()
    {
        _ = SavedIn;
        Main.Fresh = TimeSpan.FromMilliseconds(200);
        var counts = 0;
        var (_, city) = await OpenCityOf(Fake with { Count = (ns, name, most, stop) => { Interlocked.Increment(ref counts); return Fake.Count(ns, name, most, stop); } });
        await SaveAs("Resting");
        await OpenSaved();
        await _runner!.AwaitMillis(1000);
        var read = counts;
        Main.Away = _ => true;
        await _runner.AwaitMillis(500);
        var drawn = city.Draws;
        AssertThat(Engine.MaxFps).IsLessEqual(5);
        await _runner.AwaitMillis(1000);
        Main.Away = _ => false;
        await _runner.AwaitMillis(1000);
        AssertThat(city.Draws).IsEqual(drawn);
        AssertThat(Engine.MaxFps).IsEqual(30);
        AssertThat(counts).IsEqual(read);
        // Back to the live city while the app is in the background: it doesn't start before the app is in front again.
        Main.Away = _ => true;
        Push(_runner.Scene().GetNode("%GoLive"));
        await _runner.AwaitMillis(1000);
        read = counts;
        await _runner.AwaitMillis(1500);
        AssertThat(counts).IsEqual(read);
        Main.Away = _ => false;
        await Until(() => counts > read);
    }

    // Opening and going back leaves nothing behind.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task OpeningAndGoingBackLeavesNothingBehind(string choice)
    {
        _ = SavedIn;
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city) = await OpenTransit(choice);
        await SaveAs("Again and again");
        var seen = new List<(double nodes, double resources, double orphans, double memory)>();
        for (var n = 0; n < 10; n++)
        {
            await OpenSaved();
            // From inside a building, in the middle of a tour, and from underground.
            if (n % 3 == 2) main.ShowMetro(null);
            else
            {
                await Search("Printer4");
                Push(n % 3 == 0 ? Direct(Finder.Rows[0]) : TourOf(Finder.Rows[0]));
            }
            await _runner!.AwaitMillis(300);
            Push(main.GetNode("%GoLive"));
            AssertThat(main.Tour == null && !city.Indoors && !city.Underground).IsTrue();
            if (n % 3 == 2) { main.ShowMetro(null); await _runner.AwaitMillis(300); await Press(Key.Escape); }
            await _runner.AwaitMillis(300);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await _runner.AwaitMillis(200);
            seen.Add((Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), Performance.GetMonitor(Performance.Monitor.ObjectResourceCount), Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount), Performance.GetMonitor(Performance.Monitor.MemoryStatic)));
        }
        Console.WriteLine($"{choice}: " + string.Join("; ", seen.Select(s => $"{s.nodes} nodes, {s.resources} resources, {s.orphans} orphans, {s.memory / 1048576:F1} MB")));
        // The first three rounds set up what stays, such as the camera for inside. Of what moves, each model has a node, and not all of them are near each time.
        var (then, last) = (seen[2..6], seen[6..]);
        AssertThat(last.Min(s => s.nodes)).IsLessEqual(then.Max(s => s.nodes));
        AssertThat(last[^1].orphans).IsLessEqual(then.Max(s => s.orphans));
        AssertThat(last.Min(s => s.resources)).IsLessEqual(then.Max(s => s.resources) + 2);
        AssertThat(last.Min(s => s.memory) - then.Max(s => s.memory)).IsLess(1048576.0);
    }

    [TestCase]
    public async Task AFileThatCannotBeOpenedLeavesTheCityAlone()
    {
        var folder = SavedIn;
        var (main, _) = await OpenCity();
        await SaveAs("Broken");
        var file = Directory.GetFiles(folder).Single();
        var bytes = File.ReadAllBytes(file);
        // Good when it was listed, and broken by the time it's opened.
        File.WriteAllBytes(file, bytes[..(bytes.Length / 2)]);
        var plan = main.City;
        Push(In(Dialog.Rows[0], "Open"));
        await Until(() => Dialog.Says.StartsWith("Couldn't"));
        AssertThat(Dialog.Says).IsEqual("Couldn't open it. The file is damaged.");
        AssertThat(main.Snapshot == null && ReferenceEquals(main.City, plan) && !Banner.Visible && Dialog.Visible).IsTrue();
        AssertThat(In(Dialog.Rows[0], "Open").Disabled).IsFalse();
        File.WriteAllText(file, "nothing like a city");
        Dialog.Hide();
        await OpenDialog(1);
        AssertThat(In(Dialog.Rows[0], "Open").Disabled).IsTrue();
        AssertThat(Says(Dialog.Rows[0])).IsEqual($"{Path.GetFileName(file)}|The file is damaged.");
        ShotOfAll("saved-damaged");
        // A folder that can't be written to.
        Main.CitiesFolder = Path.Combine(file, "below");
        Dialog.Hide();
        await OpenDialog(0);
        Push(Dialog.GetNode("%Save"));
        await Until(() => Dialog.Says.StartsWith("Couldn't save: "));
    }

    [TestCase]
    public async Task DeletingAsksFirst()
    {
        var folder = SavedIn;
        await OpenCity();
        await SaveAs("First");
        Dialog.Hide();
        await SaveAs("Second", 1);
        int Files() => Directory.GetFiles(folder).Length;
        var row = Dialog.Rows.Single(r => Says(r).StartsWith("Second|"));
        AssertThat(Says(row)).EndsWith(". 6 classes");
        Push(In(row, "Delete"));
        AssertThat(Files()).IsEqual(2);
        AssertThat(In(row, "Keep").HasFocus()).IsTrue();   // Enter by mistake keeps it
        await _runner!.AwaitMillis(200);
        ShotOfAll("saved-delete");
        Push(In(row, "Keep"));
        AssertThat(Files() == 2 && In(row, "Delete").Visible && In(row, "Delete").HasFocus()).IsTrue();
        Push(In(row, "Delete"));
        Push(In(row, "Really"));
        AssertThat(Files()).IsEqual(1);
        AssertThat(Says(Dialog.Rows.Single())).StartsWith("First|");
        // The one that's open can go too: it has been read.
        Dialog.Hide();
        await OpenSaved();
        await OpenDialog(1);
        AssertThat(Dialog.GetNode<Control>("%This").Visible).IsFalse();   // a saved city isn't saved again
        Push(In(Dialog.Rows[0], "Delete"));
        Push(In(Dialog.Rows[0], "Really"));
        AssertThat(Files()).IsEqual(0);
        AssertThat(Main_.Snapshot != null && Banner.Visible).IsTrue();
        Push(Dialog.FindChild("Live", true, false) ?? Dialog.GetOkButton().GetParent().GetChildren().OfType<Button>().First(b => b.Text == "Back to the live city"));
        AssertThat(Main_.Snapshot == null && !Dialog.Visible).IsTrue();
    }

    // Where the live city can't be shown at all, a saved one still can.
    [TestCase]
    public async Task ASavedCityOpensWithoutALiveOne()
    {
        _ = SavedIn;
        await OpenCity();
        await SaveAs("Still here");
        Main.MachineId = () => throw new InvalidOperationException("no registry");
        _runner!.Dispose();
        await Open(10);
        await Until(() => !_runner!.Scene().GetNode<Button>("%OpenCities").Disabled);
        await OpenDialog(1);
        AssertThat(Dialog.GetNode<Control>("%This").Visible).IsFalse();
        Dialog.Hide();
        await OpenSaved();
        AssertThat(City.Pieces).IsGreater(0);
        Push(_runner!.Scene().GetNode("%GoLive"));
        await _runner.AwaitMillis(300);
        AssertThat(City.Pieces == 0 && Main_.City == null && !Banner.Visible).IsTrue();
        AssertThat(List.GetRoot().GetChildren().All(r => r.Visible)).IsTrue();
    }

    // This device's own city, with its thousands of classes.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ThisDevicesCityIsSavedAndOpened(string choice)
    {
        var folder = SavedIn;
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        await Open();
        await Until(() => City.Pieces > 0 && !_runner!.Scene().GetNode<Button>("%OpenCities").Disabled, 90);
        await _runner!.AwaitMillis(3000);
        var (plan, middle, wide) = (Main_.City!.Fingerprint(), City.Middle, City.Wide);
        await SaveAs("This one");
        var classes = Homes(Main_).Count();
        await OpenDialogAgain();
        var time = System.Diagnostics.Stopwatch.StartNew();
        Push(In(Dialog.Rows[0], "Open"));
        await Until(() => Main_.Snapshot != null);
        var opened = time.ElapsedMilliseconds;
        AssertThat(Main_.City!.Fingerprint()).IsEqual(plan);
        await _runner.AwaitMillis(300);
        ShotOfAll($"saved-device-{choice}");
        time.Restart();
        Push(Main_.GetNode("%GoLive"));
        Console.WriteLine($"{choice}: {classes:N0} classes, {new FileInfo(Directory.GetFiles(folder).Single()).Length / 1024} KB, opened in {opened} ms, back in {time.ElapsedMilliseconds} ms");
        AssertThat(Main_.City!.Fingerprint()).IsEqual(plan);
        AssertThat(City.Middle.DistanceTo(middle) < .01f && City.Wide == wide).IsTrue();

        async Task OpenDialogAgain() { Dialog.Hide(); await OpenDialog(1); }
    }
}
