// The emergency services (statements 24 to 28) and the garbage trucks (statement 63) in the window, with made-up troubles.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    Alarms Alarms => _runner!.Scene().GetNode<Alarms>("%Under/../Alarms");
    Button Summary => (Button)_runner!.Scene().FindChild("Summary", true, false);

    // A town that's big enough for every service.
    static readonly Reader TownOfTroubles = Fake with
    {
        Namespaces = (ns, _) => ns == "root" ? ["cimv2"] : [],
        Classes = (ns, _) => ns == "root" ? ["Top"] : ["Win32_Process", "Win32_Service", "Win32_PnPEntity", "Win32_DiskDrive", .. Enumerable.Range(0, 70).Select(n => "Thing" + n)],
        Count = (_, name, _, _) => name switch { "Win32_Process" => 3, "Win32_Service" => 4, "Win32_PnPEntity" => 40, _ => 1 },
        Residents = (_, name, most, _) => [.. Enumerable.Range(1, 3).Select(n => new Resident([("Name", $"{name} {n}")], ["Name"])).Take(most)]
    };

    static readonly IReadOnlyDictionary<string, object?> NoDriver = new Dictionary<string, object?> { ["Name"] = "Ethernet Controller", ["ConfigManagerErrorCode"] = 28u };
    static LogEvent Ended(string service) => new("Service Control Manager", 7034, DateTime.UtcNow, [service, "1"]);

    // What's wrong: each can be changed while the app runs.
    sealed class Wrong
    {
        public volatile HungWindow[] Hung = [];
        public volatile ServiceLook[] Services = [];
        public volatile IReadOnlyDictionary<string, object?>[] Devices = [];
        public readonly System.Collections.Concurrent.ConcurrentQueue<LogEvent> Events = [];
        public int Asked;
        public Looks Looks => new()
        {
            Hung = () => { Interlocked.Increment(ref Asked); return Hung; }, Services = () => Services, Start = _ => new(2),
            Ask = (_, query, _) => query.Contains("Win32_PnPEntity") ? Devices : [],
            Events = log => new(() => log == "System" && Events.TryDequeue(out var e) ? [e] : [], () => { })
        };
    }

    async Task<(Main main, CityView city)> OpenTown(Wrong wrong, string choice = "TwoD")
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        (Main.Looks, Main.Pace) = (wrong.Looks, .1);
        var (main, city) = await OpenCityOf(TownOfTroubles);
        return (main, city);
    }
    static Building At(Main main, string name) => Homes(main).First(b => b.Class == name);
    static void LookAt(CityView city, Building b, float wide = 9) => city.Look(new Vector2(b.At.X, b.At.Y), wide);
    static Emergency.Call? Out(Main main, Duty duty) => main.Emergency!.Out.FirstOrDefault(c => c.Duty == duty);

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheServicesComeWhereSomethingIsWrong(string choice)
    {
        var wrong = new Wrong { Hung = [new(7, "notes.exe", "My notes")], Services = [new("Spooler", "Print Spooler", 1, 1067)], Devices = [NoDriver] };
        wrong.Events.Enqueue(Ended("Time Server"));
        var (main, city) = await OpenTown(wrong, choice);
        await Until(() => main.Wrongs.Count == 4);
        AssertThat(Summary.Text).IsEqual("Police 1 · Ambulance 2 · Fire 1");
        foreach (var (duty, name, says) in new[] { (Duty.Police, "Win32_Process", "Police car\nAt Processes"), (Duty.Fire, "Win32_PnPEntity", "Fire engine\nAt ") })
        {
            await Until(() => Out(main, duty)?.Trip.Standing == true, 90);
            var b = At(main, name);
            LookAt(city, b);
            await _runner!.AwaitMillis(400);
            Shot(city, $"emergency-{duty}-{choice}");
            var v = Out(main, duty)!.Trip.Vehicle;
            city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(v.X, v.Y), Art.Models[v.Model].Height / 2) });
            AssertThat(SignText).StartsWith(says);
            AssertThat(SignText).Contains(duty == Duty.Police ? "notes.exe" : "Ethernet Controller: It has no driver (code 28).");
            city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(b.At.X, b.At.Y), .1f) });
            AssertThat(SignText).Contains(name).Contains(duty == Duty.Police ? "Police: Not responding" : "Fire: Device problem");
            await _runner.AwaitMillis(300);
            ShotOfAll($"emergency-sign-{duty}-{choice}");
        }
        // The ambulance has been, and both patients are in hospital.
        await Until(() => main.Emergency!.Patients.Count == 2, 90);
        var hospital = main.City!.Sights.Services.First(s => s.Duty == Duty.Hospital).Plot;
        city.Look(new Vector2(hospital.X, hospital.Y), 9);
        city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(hospital.X, hospital.Y), .1f) });
        AssertThat(SignText).StartsWith("Hospital\n").Contains("2 patients").Contains("Print Spooler");
        // It's over: they drive home, and the list is empty.
        (wrong.Hung, wrong.Services, wrong.Devices) = ([], [], []);
        await Until(() => main.Wrongs.Count == 1 && main.Emergency!.Out.Count == 0, 90);
        AssertThat(Summary.Text).IsEqual("Police 0 · Ambulance 1 · Fire 0");   // what happened stays for an hour
    }

    // A fire engine can stand there for days. While nothing moves, it's drawn only when its lights change, and not at all
    // where the processor draws. In 2D the city itself isn't drawn again even then.
    [TestCase]
    public async Task AVehicleThatStandsCostsLittle()
    {
        var (main, city) = await OpenTown(new Wrong { Devices = [NoDriver] });
        await Until(() => Out(main, Duty.Fire)?.Trip.Standing == true, 90);
        LookAt(city, At(main, "Win32_PnPEntity"));
        await _runner!.AwaitMillis(1500);
        city.Still = false;
        var (before, drawn) = (city.Moves, city.Draws);
        await _runner.AwaitMillis(3000);
        if (Drawing.IsSoftware(RenderingServer.GetVideoAdapterName())) AssertThat(city.Moves - before).IsEqual(0);
        else AssertThat(city.Moves - before).IsBetween(3, 8);
        AssertThat(city.Draws).IsEqual(drawn);
    }

    [TestCase]
    public async Task TheListSaysWhatIsWrongAndTheKeyboardIsEnough()
    {
        var wrong = new Wrong { Hung = [new(7, "notes.exe", "My notes")], Services = [new("Spooler", "Print Spooler", 1, 1067)], Devices = [NoDriver] };
        var (main, city) = await OpenTown(wrong);
        await Until(() => main.Wrongs.Count == 3);
        Summary.GrabFocus();
        await Press(Key.Enter);
        AssertThat(Alarms.Visible && !List.IsVisibleInTree()).IsTrue();
        AssertThat(Alarms.Rows.Count).IsEqual(3);
        AssertThat(Says(Alarms.Rows[0])).StartsWith("Police: Not responding|notes.exe|Its window \"My notes\" doesn't respond. Seen since ").Contains("What you can do: ").Contains("(Win32_Process)");
        AssertThat(Says(Alarms.Rows[1])).StartsWith("Ambulance: Service isn't running|Print Spooler|");
        AssertThat(Says(Alarms.Rows[2])).StartsWith("Fire: Device problem|Ethernet Controller|It has no driver (code 28).");
        AssertThat(Alarms.ButtonOf(Alarms.Rows[0]).HasFocus()).IsTrue();
        await _runner!.AwaitMillis(300);
        ShotOfAll("emergencies");
        // None of its buttons does anything but go there and close it (statement 28).
        AssertThat(string.Join("|", Alarms.FindChildren("*", "Button", true, false).Select(b => ((Button)b).Text))).IsEqual("Close (Esc)|Go there|Go there|Go there");
        await Press(Key.Down);
        AssertThat(Alarms.ButtonOf(Alarms.Rows[1]).HasFocus()).IsTrue();
        await Press(Key.Down);
        await Press(Key.Enter);
        var there = At(main, "Win32_PnPEntity").At;
        AssertThat(city.Middle.DistanceTo(new Vector2(there.X, there.Y))).IsLess(.01f);
        AssertThat(Alarms.Visible).IsTrue();
        AssertThat(SignText).Contains("Win32_PnPEntity").Contains("Ethernet Controller");
        // The list changes, and the focus stays where it was.
        wrong.Hung = [];
        await Until(() => Alarms.Rows.Count == 2);
        AssertThat(Alarms.ButtonOf(Alarms.Rows[1]).HasFocus()).IsTrue();
        await Press(Key.Escape);
        AssertThat(!Alarms.Visible && List.IsVisibleInTree() && Summary.HasFocus()).IsTrue();
        // A search takes its place, and it takes the place of a search.
        Summary.EmitSignal(BaseButton.SignalName.Pressed);
        await Search("thing1");
        AssertThat(!Alarms.Visible && Finder.Visible).IsTrue();
        Summary.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(Alarms.Visible && !Finder.Visible && !List.IsVisibleInTree()).IsTrue();
        await Press(Key.Escape);
        AssertThat(List.IsVisibleInTree()).IsTrue();
    }

    // Statement 17: nobody comes for what the app itself can't read, and the list says what that was.
    [TestCase]
    public async Task ReadsThatFailCallNobody()
    {
        static Exception No() => new UnauthorizedAccessException("not for you");
        (Main.Looks, Main.Pace) = (new Looks { Hung = () => throw No(), Services = () => throw No(), Events = _ => throw No(), Ask = (_, _, _) => throw No(), Zones = () => throw No() }, .1);
        var (main, city) = await OpenCity();   // with a class and a namespace that can't be read either
        await Until(() => Summary.Text == "No emergencies");
        await _runner!.AwaitMillis(1000);
        AssertThat(main.Wrongs.Count + main.Emergency!.Out.Count + city.Moving).IsEqual(0);
        Summary.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(Alarms.Rows.Count).IsEqual(0);
        AssertThat(Alarms.Unseen).Contains("Devices: Fenced off: you don't have permission").Contains("Services: ");
        await _runner.AwaitMillis(300);
        ShotOfAll("no-emergencies");
    }

    [TestCase]
    public async Task InTheBackgroundNobodyLooksForTrouble()
    {
        var wrong = new Wrong();
        var (main, _) = await OpenTown(wrong);
        await Until(() => wrong.Asked > 3);
        Main.Away = _ => true;
        await _runner!.AwaitMillis(1500);
        var asked = wrong.Asked;
        wrong.Events.Enqueue(Ended("Time Server"));
        await _runner.AwaitMillis(3000);
        AssertThat(wrong.Asked).IsEqual(asked);
        AssertThat(main.Wrongs.Count).IsEqual(0);
        Main.Away = _ => false;
        await Until(() => main.Wrongs.Count == 1);   // it catches up
        AssertThat(wrong.Asked).IsGreater(asked);
    }

    // Statement 63: boarded up, taken away, and a park from then on. Nothing of it can be found any more.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ADeletedClassIsTakenAway(string choice)
    {
        var (main, city) = await OpenTown(new Wrong(), choice);
        var b = At(main, "Win32_Process");
        LookAt(city, b, 7);
        await _runner!.AwaitMillis(1500);
        Shot(city, $"before-garbage-{choice}");
        var pieces = List.GetRoot().GetChildren().First(t => t.GetText(0) == @"root\cimv2");
        AssertThat(pieces.GetText(1)).IsEqual("74 classes");
        main.Remove(b);
        main.Remove(b);   // once is enough
        AssertThat(pieces.GetText(1)).IsEqual("73 classes");
        AssertThat(pieces.GetChildren().Any(r => Raw(r) == "Win32_Process")).IsFalse();
        AssertThat(main.City!.Removed.Single() == b).IsTrue();
        await Search("Win32_Process");
        AssertThat(Finder.Rows.Count).IsEqual(0);
        await Press(Key.Escape);
        await _runner.AwaitMillis(1500);
        Shot(city, $"boarded-up-{choice}");
        city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(b.At.X, b.At.Y), .1f) });
        AssertThat(SignText).Contains("Win32_Process\nThis class was deleted.");
        Click(city, city.On(new Vector2(b.At.X, b.At.Y), .1f));
        AssertThat(city.Indoors).IsFalse();
        await Until(() => main.Garbage.Out.Any(r => r.Trip.Standing), 90);
        await _runner.AwaitMillis(500);
        Shot(city, $"garbage-{choice}");
        await Until(() => city.At(city.On(new Vector2(b.At.X, b.At.Y), .05f)) == null);
        await _runner.AwaitMillis(1500);
        Shot(city, $"after-garbage-{choice}");
        await Until(() => main.Garbage.Out.Count == 0 && city.Moving == 0, 90);
        city._GuiInput(new InputEventMouseMotion { Position = city.On(new Vector2(b.At.X, b.At.Y), .1f) });
        AssertThat(SignText).IsEqual("");
    }

    // The user may be in it, or on the way there, or looking at it among the results of a search.
    [TestCase("inside")]
    [TestCase("search")]
    [TestCase("tour")]
    public async Task ADeletedClassLetsGoOfTheUser(string how)
    {
        var (main, city) = await OpenTown(new Wrong());
        var b = At(main, "Win32_Process");
        var orphans = (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);
        if (how == "inside")
        {
            LookAt(city, b);
            Click(city, city.On(new Vector2(b.At.X, b.At.Y), .1f));
            await WaitInside(3);
        }
        else
        {
            await Search("Win32_Process");
            AssertThat(Finder.Rows.Count).IsEqual(1);
            if (how == "tour") { TourOf(Finder.Rows[0]).EmitSignal(BaseButton.SignalName.Pressed); AssertThat(main.Tour != null).IsTrue(); }
        }
        main.Remove(b);
        if (how == "search") AssertThat(Finder.Rows.Count).IsEqual(0);
        else await WaitOutside();
        AssertThat(main.Tour == null).IsTrue();
        await Until(() => main.Garbage.Out.Count == 1);   // the truck is sent a moment later
        await Until(() => main.Garbage.Out.Count == 0, 90);
        // What was taken down is gone, not only out of the window.
        AssertThat((int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)).IsLessEqual(orphans);
    }

    // What's wrong with this very device, if anything is. Nobody has to come, and nothing may break.
    [TestCase]
    public async Task ThisDevicesOwnTroublesAreShown()
    {
        (Main.Looks, Main.Pace) = (Looks.Windows, 1);
        var (main, _) = await OpenCityOf(TownOfTroubles);
        await Until(() => !Summary.Text.StartsWith("Looking"), 60);
        Summary.EmitSignal(BaseButton.SignalName.Pressed);
        await _runner!.AwaitMillis(300);
        AssertThat(Alarms.Rows.Count).IsEqual(Math.Min(main.Wrongs.Count, 50));
        ShotOfAll("this-devices-emergencies");
    }
}
