// The shops and the warehouse of a class with 100 instances or more: a product for each of them, on shelves by what they have in common (#85). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class ShopTest
{
    static Resident With(params (string, object?)[] properties) => new(properties, []);
    static Model For(int instances) => Art.Models[Art.Building("Win32_Thing", Art.Size(instances))];
    static string Name(int model) => Art.Models[model].Name;

    // A class nobody knows: a few big kinds and many small ones.
    static Resident Thing(int i) => With(("Name", $"Thing {i}"), ("Kind", $"kind {(int)Math.Sqrt(i * 7 % 900)}"), ("Same", "yes"), ("Number", (uint)i));
    static Crowd Things(int n) => new("Win32_Thing", [.. Enumerable.Range(0, n).Select(Thing)]);
    static Resident Process(string name, ulong bytes) => With(("Name", name), ("WorkingSetSize", bytes), ("Handle", $"{bytes % 9973}"));
    static Crowd Processes(int n) => new("Win32_Process", [.. Enumerable.Range(0, n).Select(i => Process(i < 80 ? "svchost.exe" : $"app{i % 40}.exe", i % 50 == 0 ? 3UL << 30 : 5UL << 20))]);
    static Shop Fill(int n, Crowd? crowd = null) { crowd ??= Things(n); return new Shop(For(Math.Max(n, 100)), crowd, crowd.By); }

    // ---------- the buildings ----------

    [TestCase]
    public void MoreInstancesHaveAWiderShopAndThenAWarehouse()
    {
        if (!Art.HasRooms) return;   // a build without the licensed models has no shops
        AssertThat(string.Join(" ", new[] { 100, 299, 300, 499, 500, 1099, 1100, 1999, 2000, 1000000 }.Select(n => For(n).Name))).IsEqual("shop-5 shop-5 shop-7 shop-7 market-6 market-6 market-10 market-10 warehouse warehouse");
        var widths = new[] { 100, 300, 500, 1100, 2000 }.Select(n => Math.Max(For(n).Size[0], For(n).Size[2]) * For(n).Scale).ToList();
        AssertThat(widths.SequenceEqual(widths.Order()) && widths.Distinct().Count() == 5 && widths[^1] < 1).IsTrue();
        foreach (var on in new[] { 100, 300, 500, 1100, 2000 }.Select(For))
            AssertThat(string.Join(" ", Shop.Outside(on).Select(f => $"{Name(f.Model)}:{f.Part}"))).IsEqual($"{on.Name}-stay:Stays {on.Name}-front:Front {on.Name}-roof:Roof");
    }

    [TestCase]
    public void EveryBuildingWithInstancesCanBeEntered()
    {
        foreach (var n in new[] { 1, 4, 5, 99, 100, 299, 300, 499, 500, 1099, 1100, 1999, 2000, 50000 }) AssertThat(Art.Holds(Art.Size(n))).IsGreaterEqual(n);
        AssertThat(Art.Holds(Art.Size(0))).IsEqual(0);
        AssertThat(Art.IsCrowd(Art.Size(99)) || !Art.IsCrowd(Art.Size(100))).IsFalse();
    }

    // ---------- the shelves ----------

    // Every instance is in the building once, in the product that says so.
    [TestCase]
    public void EveryInstanceIsInTheShopOnce()
    {
        if (!Art.HasRooms) return;
        foreach (var n in new[] { 1, 100, 101, 150, 250, 299, 300, 459, 499, 500, 800, 1099, 1100, 1999, 2000, 4469, 5040, 5041, 20000, 50000 })
        {
            var shop = Fill(n);
            AssertThat(string.Join(",", shop.Goods.SelectMany(g => g.Who).Order()) == string.Join(",", Enumerable.Range(0, n))).IsTrue();
            for (var i = 0; i < n; i += 1 + n / 200) AssertThat(shop.Goods[shop.GoodOf(i)].Who.Contains(i)).IsTrue();
            AssertThat(shop.Each).IsEqual(n <= 5040 ? 1 : n <= 20000 ? 10 : shop.Each);
            AssertThat(shop.Goods.All(g => g.Who.Count >= 1 && g.Who.Count <= shop.Each)).IsTrue();
            if (n < 2000) AssertThat(shop.Each).IsEqual(1);   // only the warehouse has boxes that stand for more than one
        }
    }

    [TestCase]
    public void NoTwoProductsAreInOnePlaceAndAllAreIndoors()
    {
        if (!Art.HasRooms) return;
        foreach (var n in new[] { 100, 299, 499, 1099, 1999, 5040 })
        {
            var (shop, fit) = (Fill(n), For(n).InView!);
            AssertThat(shop.Goods.Select(g => (MathF.Round(g.X, 2), MathF.Round(g.Y, 2), MathF.Round(g.Z, 2))).Distinct().Count()).IsEqual(shop.Goods.Count);
            AssertThat(shop.Goods.All(g => g.X > fit[0] && g.X < fit[3] && g.Z > fit[2] && g.Z < fit[5] && g.Y > 0)).IsTrue();
            // Each stands on a shelf that's there.
            AssertThat(shop.Goods.All(g => shop.Shelves.Any(s => Math.Abs(s.X - g.X) + Math.Abs(s.Z - g.Z) < 1.7f))).IsTrue();
        }
    }

    [TestCase]
    public void WhatHasSomethingInCommonStandsTogether()
    {
        if (!Art.HasRooms) return;
        foreach (var n in new[] { 150, 459, 1999, 4469 })
        {
            var shop = Fill(n);
            var order = shop.Goods.Select(g => g.Group).ToList();
            AssertThat(order.Where((g, i) => i == 0 || order[i - 1] != g).Count()).IsEqual(order.Distinct().Count());
            foreach (var (a, b) in shop.Goods.Zip(shop.Goods.Skip(1))) if (a.Group != b.Group) AssertThat(a.Model).IsNotEqual(b.Model);   // neighbours can be told apart
            // The biggest comes first.
            AssertThat(shop.Groups.Select(g => g.Members.Count).SequenceEqual(shop.Groups.Select(g => g.Members.Count).OrderDescending())).IsTrue();
        }
    }

    [TestCase]
    public void WhatIsWorthALookStandsOnTheFloor()
    {
        if (!Art.HasRooms) return;
        var crowd = Processes(250);
        var shop = Fill(250, crowd);
        var floor = shop.Goods.Where(g => Name(g.Model) == "good-look").ToList();
        AssertThat(floor.Count).IsEqual(5);
        AssertThat(floor.All(g => g.Who.Count == 1 && crowd.Look[g.Who[0]] && g.Y < .2f)).IsTrue();
        AssertThat(crowd.Look.Count(l => l)).IsEqual(5);
        // With more of them than places, the rest stay on the shelves.
        var many = new Crowd("Win32_Process", [.. Enumerable.Range(0, 250).Select(i => Process("big.exe", 3UL << 30))]);
        shop = Fill(250, many);
        AssertThat(shop.Goods.Count).IsEqual(250);
        AssertThat(shop.Goods.Count(g => Name(g.Model) == "good-look")).IsEqual(For(250).Trade!.Floor.Length);
        AssertThat(many.Key(shop)).Contains($"{250 - For(250).Trade!.Floor.Length} more are on the shelves");
    }

    [TestCase]
    public void WhatIsSwitchedOffIsAnEmptyBox()
    {
        if (!Art.HasRooms) return;
        var crowd = Rules(400);
        foreach (var g in Fill(400, crowd).Goods) AssertThat(Name(g.Model) == "good-off").IsEqual(crowd.Off[g.Who[0]]);
        AssertThat(crowd.Off.Count(o => o)).IsEqual(200);
        AssertThat(Fill(400).Goods.Any(g => Name(g.Model) is "good-off" or "good-look")).IsFalse();   // a class nobody knows has full shelves
    }

    // ---------- what the instances have in common ----------

    [TestCase]
    public void AClassNobodyKnowsIsShelvedByWhatTellsMost()
    {
        var crowd = Things(400);
        AssertThat(crowd.By!).IsEqual("Kind");
        AssertThat(string.Join(" ", crowd.Ways)).IsEqual("Kind");   // a name each, or the same for all, is no way to sort
        AssertThat(crowd.Groups("Kind").Sum(g => g.Members.Count)).IsEqual(400);
        // Nothing in common at all: one long shelf.
        var alone = new Crowd("Win32_Thing", [.. Enumerable.Range(0, 120).Select(i => With(("Name", $"T{i}")))]);
        AssertThat(alone.By == null && alone.Ways.Count == 0).IsTrue();
        AssertThat(string.Join("|", alone.Groups(null).Select(g => $"{g.Name} {g.Members.Count}"))).IsEqual("All instances 120");
        AssertThat(new Crowd("Win32_Thing", [With()]).Groups(null).Count).IsEqual(1);
    }

    [TestCase]
    public void ProcessesGoByNameAndMemory()
    {
        var crowd = new Crowd("Win32_Process", [Process("a.exe", 1UL << 30), Process("b.exe", 3UL << 30), Process("A.EXE", 1UL << 30), Process("c.exe", 1UL << 20)]);
        AssertThat(crowd.By!).IsEqual("Name");
        AssertThat(string.Join("|", crowd.Groups("Name").Select(g => $"{g.Name}: {crowd.Says(g)}"))).IsEqual("a.exe: 2.00 GB, 2 processes|b.exe: 3.00 GB|c.exe: 1.00 MB");
        AssertThat(string.Join("|", crowd.Tiles("Name").Select(t => $"{t.Value} {t.Label}"))).IsEqual("4 instances|3 different names|5.00 GB memory in use");
        AssertThat(string.Join(" ", crowd.Look)).IsEqual("False True False False");   // over 1 GB, not exactly that
    }

    static Resident Rule(int i) => With(("DisplayName", $"Rule {i}"), ("Direction", (ushort)(1 + i % 2)), ("Enabled", (ushort)(1 + i / 2 % 2)), ("Action", (ushort)(i % 5 == 0 ? 4 : 2)), ("Profiles", (ushort)(i % 8)), ("DisplayGroup", $"Group {i % 30}"));
    static Crowd Rules(int n) => new("MSFT_NetFirewallRule", [.. Enumerable.Range(0, n).Select(Rule)]);

    [TestCase]
    public void NumbersThatMeanSomethingHaveNames()
    {
        var crowd = Rules(400);
        AssertThat(string.Join("|", crowd.Groups("Direction").Select(g => g.Name))).IsEqual("Inbound|Outbound");
        AssertThat(string.Join("|", crowd.Tiles("Direction").Select(t => $"{t.Value} {t.Label}"))).IsEqual("400 instances|200 switched on|200 switched off");
        Condition[] open = [new("Direction", Test.Is, "Inbound"), new("Enabled", Test.Is, "yes"), new("Action", Test.Is, "Allow"), new("Profiles", Test.Contains, "public")];
        var match = crowd.Matching(open);
        for (var i = 0; i < 400; i++) AssertThat(match[i]).IsEqual(i % 2 == 0 && i / 2 % 2 == 0 && i % 5 != 0 && (i % 8 == 0 || (i % 8 & 4) != 0));   // 0 is every network
        AssertThat(string.Join("|", open.Select(c => c.Text))).IsEqual("Direction is Inbound|Enabled is yes|Action is Allow|Profiles contains public");
    }

    [TestCase]
    public void DevicesWithAProblemAreWorthALook()
    {
        Resident Device(string name, string? kind, uint code) => With(("Name", name), ("PNPClass", kind), ("ConfigManagerErrorCode", code));
        var crowd = new Crowd("Win32_PnPEntity", [Device("Disk", "DiskDrive", 0), Device("Unknown thing", null, 28), Device("Off thing", "Net", 22), Device("Odd", "Net", 10), Device("Fine", "Net", 0)]);
        AssertThat(string.Join(" ", crowd.Look)).IsEqual("False True False True False");
        AssertThat(string.Join(" ", crowd.Off)).IsEqual("False False True False False");
        AssertThat($"{crowd.Problem(1)}|{crowd.Problem(3)}").IsEqual("No driver|Problem code 10");
        AssertThat(string.Join("|", crowd.Groups("PNPClass").Select(g => $"{g.Name} {g.Members.Count}"))).IsEqual("Net 3|DiskDrive 1|No PNPClass 1");
    }

    [TestCase]
    public void ThreadsGoByTheirProgram()
    {
        List<Resident> threads = [.. Enumerable.Range(0, 10).Select(i => With(("Handle", $"{i}"), ("ProcessHandle", i < 7 ? "4" : "8"), ("ThreadState", i == 0 ? 2u : 5u)))];
        AssertThat(Crowd.Needs("win32_thread")!).IsEqual("Win32_Process");
        var crowd = new Crowd("Win32_Thread", threads, [With(("Handle", "4"), ("Name", "System")), With(("Handle", "8"), ("Name", "x.exe"))]);
        AssertThat(crowd.By!).IsEqual("Process name");
        AssertThat(string.Join("|", crowd.Groups(crowd.By).Select(g => $"{g.Name}: {crowd.Says(g)}"))).IsEqual("System: 7 threads|x.exe: 3 threads");
        AssertThat(string.Join("|", crowd.Tiles(crowd.By).Select(t => $"{t.Value} {t.Label}"))).IsEqual("10 instances|9 waiting|1 running");
        AssertThat(crowd.Matching([new("Process name", Test.Is, "system")]).Count(m => m)).IsEqual(7);
        // Without the processes, by their number.
        AssertThat(new Crowd("Win32_Thread", threads).By!).IsEqual("ProcessHandle");
    }

    [TestCase]
    public void ServicesThatFailedAreWorthALook()
    {
        Resident Service(string name, string state, string start, uint exit) => With(("DisplayName", name), ("Name", name), ("State", state), ("StartMode", start), ("ExitCode", exit));
        var crowd = new Crowd("Win32_Service", [Service("a", "Running", "Auto", 0), Service("b", "Stopped", "Manual", 1077), Service("c", "Stopped", "Auto", 5), Service("d", "Stopped", "Disabled", 0)]);
        AssertThat(string.Join(" ", crowd.Look)).IsEqual("False False True False");   // 1077 only means that it was never started
        AssertThat(string.Join(" ", crowd.Off)).IsEqual("False True True True");
        AssertThat(crowd.By!).IsEqual("StartMode");
    }

    // ---------- the question ----------

    [TestCase]
    public void EveryFilterDoesWhatItSays()
    {
        var crowd = new Crowd("Win32_Thing", [With(("Name", "Alpha"), ("Size", 100UL)), With(("Name", "beta"), ("Size", 2048UL)), With(("Name", null), ("Size", null)), With(("Name", "Alphabet"), ("Size", 5UL << 30))]);
        string Which(string property, Test test, string value) => string.Join("", crowd.Matching([new(property, test, value)]).Select((m, i) => m ? $"{i}" : ""));
        AssertThat(Which("Name", Test.Is, "ALPHA")).IsEqual("0");
        AssertThat(Which("Name", Test.IsNot, "alpha")).IsEqual("123");
        AssertThat(Which("Name", Test.Contains, "alpha")).IsEqual("03");
        AssertThat(Which("Name", Test.Is, "")).IsEqual("2");
        AssertThat(Which("Size", Test.More, "100")).IsEqual("13");
        AssertThat(Which("Size", Test.More, "1 GB")).IsEqual("3");
        AssertThat(Which("Size", Test.Less, "2 KB")).IsEqual("0");
        AssertThat(Which("Nothing", Test.Is, "x")).IsEqual("");
        AssertThat(string.Join("", crowd.Matching([new("Name", Test.Contains, "a"), new("Size", Test.Less, "1 MB")]).Select(m => m ? 1 : 0))).IsEqual("1100");   // all of them have to hold
        AssertThat(crowd.Matching([]).All(m => m)).IsTrue();
        AssertThat(new Condition("Name", Test.Is, "").Text).IsEqual("Name is empty");
        AssertThat(Crowd.Wrong(new("Size", Test.More, "big")) != null && Crowd.Wrong(new("Size", Test.More, "1 GB")) == null && Crowd.Wrong(new("Size", Test.Contains, "")) != null && Crowd.Wrong(new("Size", Test.Is, "")) == null).IsTrue();
        AssertThat(string.Join("|", crowd.Groups("Name", crowd.Matching([new("Name", Test.Contains, "alpha")])).Select(g => g.Name))).IsEqual("Alpha|Alphabet");
    }

    // ---------- what it says ----------

    [TestCase]
    public void ThePanelSaysWhatAProductIs()
    {
        if (!Art.HasRooms) return;
        AssertThat(Things(400).Key(Fill(400))).IsEqual("one product for each instance, shelved by Kind. The kind of product only tells neighbours apart.");
        AssertThat(Processes(250).Key(Fill(250, Processes(250)))).IsEqual("one product for each process, shelved by Name. Cardboard boxes on the floor use over 1 GB each.");
        AssertThat(Things(4000).Key(Fill(4000))).IsEqual("one box for each instance, shelved by Kind. Dark and light only tell neighbours apart.");
        AssertThat(Things(20000).Key(Fill(20000))).IsEqual("one box for every 10 instances, shelved by Kind. Dark and light only tell neighbours apart.");
    }

    // ---------- the real thing ----------

    [TestCase]
    public void ThisDevicesOwnFillTheShelves()
    {
        foreach (var (ns, name) in new[] { (@"root\cimv2", "Win32_Process"), (@"root\cimv2", "Win32_PnPEntity"), (@"root\cimv2", "Win32_Service"), (@"root\cimv2", "Win32_Thread"), (@"root\StandardCimv2", "MSFT_NetFirewallRule"), (@"root\cimv2", "Win32_ClassicCOMClass") })
        {
            var time = System.Diagnostics.Stopwatch.StartNew();
            var own = Wmi.Reader.Residents(ns, name, Art.Most, CancellationToken.None);
            var read = time.Elapsed.TotalSeconds;
            time.Restart();
            var crowd = new Crowd(name, own, Crowd.Needs(name) is { } other ? Wmi.Reader.Residents(ns, other, Art.Most, CancellationToken.None) : null);
            var groups = crowd.Groups(crowd.By);
            Console.WriteLine($"{name}: {own.Count} read in {read:F1} s, sorted in {time.Elapsed.TotalSeconds:F1} s by {crowd.By} of {string.Join(", ", crowd.Ways)}: {string.Join(" | ", crowd.Tiles(crowd.By).Select(t => $"{t.Value} {t.Label}"))}. {string.Join("; ", groups.Take(5).Select(g => $"{g.Name}: {crowd.Says(g)}"))}. {crowd.Off.Count(o => o)} off, {crowd.Look.Count(l => l)} worth a look");
            AssertThat(own.Count).IsGreater(20);
            // The COM classes have nothing in common that WMI knows of.
            AssertThat((name == "Win32_ClassicCOMClass" ? groups.Count == 1 : crowd.By != null && groups.Count > 1) && groups.Sum(g => g.Members.Count) == own.Count).IsTrue();
            if (Art.HasRooms) AssertThat(new Shop(For(Math.Max(own.Count, 100)), crowd, crowd.By).Goods.Sum(g => g.Who.Count)).IsEqual(own.Count);
        }
    }
}
