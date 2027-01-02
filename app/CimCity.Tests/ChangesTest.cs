// What's new on the device (statements 18 and 23): processes, instances and classes. No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class ChangesTest
{
    static readonly DateTime Then = new(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    static Proc Of(int id, string name, int second = 0) => new(id, name, Then.AddSeconds(second), 0, 0);
    static Snapshot Shot(bool first, params Proc[] all) => new(all, first ? null : TimeSpan.FromSeconds(2));

    [TestCase]
    public void AProcessThatStartsIsNewOnce()
    {
        var started = new Starts(99, "CimCity.exe");
        AssertThat(started.In(Shot(true, Of(1, "a.exe"), Of(2, "b.exe"))).Count).IsEqual(0);   // the first time everything runs already
        AssertThat(string.Join(" ", started.In(Shot(false, Of(1, "a.exe"), Of(3, "c.exe"))))).IsEqual("c.exe");
        AssertThat(started.In(Shot(false, Of(1, "a.exe"), Of(3, "c.exe"))).Count).IsEqual(0);
        // Windows uses a number again, and CIM City's own processes don't count.
        AssertThat(string.Join(" ", started.In(Shot(false, Of(1, "d.exe", 9), Of(99, "other.exe"), Of(5, "cimcity.exe"))))).IsEqual("d.exe");
    }

    [TestCase]
    public void AfterAPauseNoProcessIsNew()
    {
        var started = new Starts(99, "CimCity.exe");
        started.In(Shot(true, Of(1, "a.exe")));
        AssertThat(started.In(Shot(true, Of(1, "a.exe"), Of(2, "b.exe"), Of(3, "c.exe"))).Count).IsEqual(0);
        AssertThat(string.Join(" ", started.In(Shot(false, Of(2, "b.exe"), Of(4, "e.exe"))))).IsEqual("e.exe");
    }

    [TestCase]
    public void OnlyACountThatGrewIsNew()
    {
        static Tally Of(int? n, bool more = false, long since = 5) => new(n, null) { More = more, Since = since };
        AssertThat(Changes.Grown(Of(3), Of(5), 0)).IsEqual(2);
        AssertThat(Changes.Grown(Of(5), Of(3), 0)).IsEqual(0);
        AssertThat(Changes.Grown(Of(null), Of(3), 0)).IsEqual(0);      // it couldn't be read before
        AssertThat(Changes.Grown(Of(50, true), Of(80), 0)).IsEqual(0);   // nobody knows how many there were
        AssertThat(Changes.Grown(Of(3), Of(5), 9)).IsEqual(0);           // the app was in the background since
    }

    // A made-up device whose class lists the tests change, and that tells about it where it can.
    sealed class Device
    {
        public readonly Dictionary<string, List<string>> Classes = new() { ["root"] = ["A", "B"], [@"root\x"] = ["C", "D"] };
        public readonly HashSet<string> Broken = [];
        public bool Tells = true;
        public readonly Dictionary<string, Action> Told = [];
        public int Reads;
        public volatile bool Gone;   // somebody saw the list without A
        public Reader Reader => new((_, _) => [], (ns, _) =>
        {
            Interlocked.Increment(ref Reads);
            lock (Classes) Gone |= ns == "root" && !Classes[ns].Contains("A");
            lock (Classes) return Broken.Contains(ns) ? throw new InvalidOperationException("gone for now") : [.. Classes[ns]];
        }, (_, _, _) => { }, (_, _, _, _) => 1)
        {
            Watch = (ns, found) => { if (!Tells) throw new UnauthorizedAccessException("no"); lock (Told) Told[ns] = found; return new Stopper(); }
        };
        sealed class Stopper : IDisposable { public void Dispose() { } }
        public void Change(string ns, Action<List<string>> how) { lock (Classes) how(Classes[ns]); }
    }

    static async Task<List<string>> Watch(Device device, Func<Changes, List<string>, Task> meanwhile)
    {
        var towns = device.Classes.Select(c => new Town(c.Key, [.. c.Value], null, null)).Append(new Town(@"root\shut", [], new Unreadable(Mark.Fence, "no", "no"), null)).ToList();
        var changes = new Changes(device.Reader, towns) { Every = TimeSpan.FromMilliseconds(10), Settled = TimeSpan.FromMilliseconds(60) };
        var news = new List<string>();
        changes.Added += (ns, name, silent) => news.Add($"{(silent ? "silent " : "")}+{ns}:{name}");
        changes.Deleted += (ns, name) => news.Add($"-{ns}:{name}");
        using var stop = new CancellationTokenSource(20000);
        var run = Task.Run(() => changes.Run(stop.Token));
        await meanwhile(changes, news);
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        return news;
    }

    static async Task For(Changes changes, int ms) { for (var t = 0; t < ms; t += 10) { changes.Take(); await Task.Delay(10); } }
    static async Task Until(Changes changes, Func<bool> done) { for (var t = 0; t < 8000 && !done(); t += 10) { changes.Take(); await Task.Delay(10); } }

    // Without the events the lists are read again, one after another.
    [TestCase]
    public async Task ClassesAreFoundByReadingTheListsAgain()
    {
        var device = new Device { Tells = false };
        var news = await Watch(device, async (changes, found) =>
        {
            await Until(changes, () => device.Reads > 6);
            device.Change("root", l => l.Add("New"));
            device.Change(@"root\x", l => l.Remove("C"));
            await Until(changes, () => found.Count == 2);
            await For(changes, 200);
        });
        AssertThat(string.Join(" ", news.Order())).IsEqual(string.Join(" ", new[] { @"-root\x:C", "+root:New" }.Order()));
    }

    // What came between the first read of a list and the next one came with the app itself, or before anyone looked.
    [TestCase]
    public async Task ClassesFromDuringTheFirstReadAreAddedSilently()
    {
        var device = new Device();
        var news = await Watch(device, async (changes, found) =>
        {
            device.Change("root", l => l.Add("Early"));
            await Until(changes, () => found.Count > 0);
        });
        AssertThat(string.Join(" ", news)).IsEqual("silent +root:Early");
    }

    [TestCase]
    public async Task WindowsTellsAboutAClassAtOnce()
    {
        var device = new Device();
        var news = await Watch(device, async (changes, found) =>
        {
            await Until(changes, () => device.Told.Count == 2 && device.Reads > 4);
            device.Change("root", l => l.Add("New"));
            device.Told["root"]();
            device.Told["root"]();   // it says everything twice
            await Until(changes, () => found.Count > 0);
            await For(changes, 100);
        });
        AssertThat(string.Join(" ", news)).IsEqual("+root:New");
        AssertThat(device.Told.ContainsKey(@"root\shut")).IsFalse();
    }

    // Setup programs compile their classes again, which deletes and makes each of them.
    [TestCase]
    public async Task AClassThatIsMadeAgainWasNeverDeleted()
    {
        var device = new Device();
        var news = await Watch(device, async (changes, _) =>
        {
            await Until(changes, () => device.Told.Count == 2 && device.Reads > 4);
            device.Change("root", l => l.Remove("A"));
            device.Told["root"]();
            await Until(changes, () => device.Gone);
            device.Change("root", l => l.Add("A"));
            await For(changes, 200);
            device.Change("root", l => l.Remove("B"));
            device.Told["root"]();
            await For(changes, 300);
        });
        AssertThat(string.Join(" ", news)).IsEqual("-root:B");
    }

    [TestCase]
    public async Task ANamespaceThatCannotBeReadHasNotLostItsClasses()
    {
        var device = new Device { Tells = false };
        var news = await Watch(device, async (changes, _) =>
        {
            await Until(changes, () => device.Reads > 4);
            lock (device.Classes) device.Broken.Add("root");
            device.Change(@"root\x", l => l.Clear());   // and an empty list is no list
            await For(changes, 300);
            lock (device.Classes) { device.Broken.Clear(); device.Classes[@"root\x"].AddRange(["C", "D"]); }
            await For(changes, 200);
        });
        AssertThat(string.Join(" ", news)).IsEqual("");
    }

    [TestCase]
    public async Task NothingIsReadInTheBackground()
    {
        var device = new Device();
        await Watch(device, async (changes, _) =>
        {
            await Until(changes, () => device.Reads > 2);
            changes.Paused = true;
            await Task.Delay(100);
            var reads = device.Reads;
            await Task.Delay(300);
            AssertThat(device.Reads).IsEqual(reads);
            changes.Paused = false;
            await Until(changes, () => device.Reads > reads);
            AssertThat(device.Reads).IsGreater(reads);
        });
    }
}
