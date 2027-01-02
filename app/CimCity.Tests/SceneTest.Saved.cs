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
        var (main, city) = await OpenCityOf(Apart(4));
        await SaveAs("Again and again");
        var seen = new List<(double nodes, double resources, double orphans, double memory)>();
        for (var n = 0; n < 6; n++)
        {
            await OpenSaved();
            // From inside a building, and in the middle of a tour.
            await Search("logicaldisk");
            Push(n % 2 == 0 ? Direct(Finder.Rows[0]) : TourOf(Finder.Rows[0]));
            await _runner!.AwaitMillis(300);
            Push(main.GetNode("%GoLive"));
            AssertThat(main.Tour == null && !city.Indoors).IsTrue();
            await _runner.AwaitMillis(300);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await _runner.AwaitMillis(200);
            seen.Add((Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), Performance.GetMonitor(Performance.Monitor.ObjectResourceCount), Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount), Performance.GetMonitor(Performance.Monitor.MemoryStatic)));
        }
        Console.WriteLine($"{choice}: " + string.Join("; ", seen.Select(s => $"{s.nodes} nodes, {s.resources} resources, {s.orphans} orphans, {s.memory / 1048576:F1} MB")));
        AssertThat(seen[^1].nodes).IsEqual(seen[1].nodes);   // the first two rounds set up what stays, such as the camera for inside
        AssertThat(seen[^1].orphans).IsEqual(seen[1].orphans);
        AssertThat(seen[^1].resources).IsLessEqual(seen[1].resources + 2);
        AssertThat(seen[^1].memory - seen[1].memory).IsLess(1048576.0);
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
