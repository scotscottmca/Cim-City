// The weather (#143): which sky a load gives, what the tower holds, the words for both, and how the device is read. No Godot here.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class WeatherTest
{
    const long Gb = 1L << 30;
    static Load At(double cpu, double used = 50) => new(cpu, 32 * Gb, (long)(32 * Gb * (1 - used / 100)));

    static string Skies(params double[] loads)
    {
        var w = new Weather();
        return string.Join(" ", loads.Select(l => { w.Take(At(l), null); return w.Sky; }));
    }

    [TestCase]
    public void TheSkyFollowsTheProcessor()
    {
        AssertThat(Skies(10, 30, 60, 95, 95)).IsEqual("Clear Cloudy Smog Smog Storm");
        AssertThat(Skies(0, 19, 20, 49, 50, 89)).IsEqual("Clear Clear Cloudy Cloudy Smog Smog");
        AssertThat(Skies(95, 60, 95, 90, 84, 100)).IsEqual("Smog Smog Smog Storm Smog Smog");   // two running, and not any two
        AssertThat(Skies(49.4, 49.6)).IsEqual("Cloudy Smog");   // the words say 49% and 50%
    }

    // A processor that's busy around a limit mustn't change the sky with every reading.
    [TestCase]
    public void TheSkyDoesNotFlicker()
    {
        AssertThat(Skies(48, 51, 48, 52, 46, 50, 45)).IsEqual("Cloudy Smog Smog Smog Smog Smog Smog");
        AssertThat(Skies(51, 44, 48, 50)).IsEqual("Smog Cloudy Cloudy Smog");
        AssertThat(Skies(21, 18, 15, 14, 19)).IsEqual("Cloudy Cloudy Cloudy Clear Clear");
        AssertThat(Skies(95, 95, 88, 91, 85, 84)).IsEqual("Smog Storm Storm Storm Storm Smog");
        AssertThat(Skies(95, 95, 3)).IsEqual("Smog Storm Clear");   // and it doesn't get stuck
    }

    [TestCase(0, 1f)]
    [TestCase(50, .5f)]
    [TestCase(90, .1f)]
    [TestCase(100, 0f)]
    public void TheWaterIsTheFreeMemory(double used, float level)
    {
        var w = new Weather();
        w.Take(At(10, used), null);
        AssertThat(w.Water!.Value).IsEqualApprox(level, .001f);
        AssertThat(w.Text.Contains("running dry")).IsEqual(used >= 90);
    }

    [TestCase]
    public void TheWordsSayTheSame()
    {
        var w = new Weather();
        AssertThat(w.Text).IsEqual("The weather isn't known yet");
        w.Take(new Load(82.3, 32 * Gb, (long)(9.3 * Gb)), null);
        AssertThat(w.Text).IsEqual($"Smog: CPU 82%, memory 71% used ({22.7:N1} of {32.0:N1} GB)");
        AssertThat(w.Tower.EndsWith($"\n71% used ({22.7:N1} of {32.0:N1} GB)")).IsTrue();
        // After a failed reading there's nothing of the old one left.
        w.Take(null, "the planned reason");
        AssertThat(w.Sky == Sky.Clear && w.Water == null).IsTrue();
        AssertThat(w.Text).IsEqual("The weather isn't known: the processor and the memory couldn't be read (the planned reason)");
        AssertThat(w.Tower.Contains("the planned reason")).IsTrue();
        // Back from the background, the words of before would be old.
        w.Take(At(95), null);
        w.Wait();
        AssertThat(w.Text).IsEqual("The weather isn't known yet");
        w.Take(At(95), null);
        AssertThat(w.Sky == Sky.Smog).IsTrue();
    }

    // A device whose processor is this busy from one reading to the next.
    static Func<Counters> Busy(Func<double> cpu) { double idle = 0, all = 0; return () => { idle += 100 - cpu(); all += 100; return new(idle, all, 32 * Gb, 8 * Gb); }; }

    static async Task<List<string>> Read(Func<Counters> read, int millis, Action<Meter>? during = null)
    {
        var (found, stop) = (new List<string>(), new CancellationTokenSource());
        var meter = new Meter(read) { Every = TimeSpan.FromMilliseconds(50) };
        var run = Task.Run(() => meter.Run((l, p) => { lock (found) found.Add(p ?? $"{l!.Cpu:F0} {l.Used:F0}"); }, stop.Token));
        await Task.Delay(millis);
        if (during != null) { during(meter); await Task.Delay(millis); }
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        return found;
    }

    [TestCase]
    public async Task TheFirstReadingOnlyStartsTheNext()
    {
        var n = 0;
        var found = await Read(Busy(() => n++ == 0 ? 77 : 30), 600);
        AssertThat(found.Count).IsGreater(1);
        AssertThat(found.Distinct().Single()).IsEqual("30 75");
        AssertThat(n).IsGreater(found.Count - 1);
    }

    [TestCase]
    public async Task AFailedReadingIsToldAndTheNextStartsAgain()
    {
        var n = 0;
        var busy = Busy(() => 40);
        var found = await Read(() => ++n == 3 ? throw new InvalidOperationException("no") : busy(), 600);
        AssertThat(string.Join("|", found.Take(3))).IsEqual("40 75|no|40 75");
    }

    [TestCase]
    public async Task NothingIsReadInTheBackground()
    {
        var n = 0;
        var busy = Busy(() => 40);
        var before = 0;
        await Read(() => { n++; return busy(); }, 500, m => { m.Paused = true; Thread.Sleep(200); before = n; });
        AssertThat(before).IsGreater(1);
        AssertThat(n).IsEqual(before);
    }

    // Statement 53, with the pace the app has, and in and out of the background.
    [TestCase]
    public async Task ItNeverReadsMoreOftenThanEveryTwoSeconds()
    {
        AssertThat(Meter.Pace).IsEqual(TimeSpan.FromSeconds(2));
        var (times, stop, busy) = (new List<long>(), new CancellationTokenSource(), Busy(() => 40));
        var meter = new Meter(() => { lock (times) times.Add(Stopwatch.GetTimestamp()); return busy(); });
        var run = Task.Run(() => meter.Run((_, _) => { }, stop.Token));
        for (var i = 0; i < 24; i++) { meter.Paused = i % 3 == 1; await Task.Delay(210); }
        stop.Cancel();
        try { await run; } catch (OperationCanceledException) { }
        AssertThat(times.Count).IsGreater(1);
        foreach (var (a, b) in times.Zip(times.Skip(1))) AssertThat(Stopwatch.GetElapsedTime(a, b).TotalSeconds).IsGreater(1.95);
    }

    // This device's own, beside what .NET knows of its memory.
    [TestCase]
    public async Task ThisDeviceIsRead()
    {
        var a = Meter.Windows();
        await Task.Delay(300);
        var b = Meter.Windows();
        AssertThat(b.Total > a.Total && b.Idle >= a.Idle && b.Idle - a.Idle <= (b.Total - a.Total) * 1.01).IsTrue();
        AssertThat(b.Memory).IsEqual(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
        AssertThat(b.Free > 0 && b.Free < b.Memory).IsTrue();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void EverySkyTakesSomeLight(bool adds)
    {
        foreach (var day in new[] { 0f, 1f })
        {
            var all = Enumerable.Range(0, 4).Select(s => Daylight.Of(day, s, adds)).ToList();
            AssertThat(all.Zip(all.Skip(1)).All(p => p.Second.Sun < p.First.Sun)).IsTrue();
            AssertThat(all[0] is { Haze: 0, Clouds: 0, Rain: 0 } && all[1].Clouds > 0 && all[2].Haze > all[1].Haze && all[3].Rain == 1 && all[2].Rain == 0).IsTrue();
        }
        // A storm at night isn't black.
        var (night, storm) = (Daylight.Of(0, 0, adds), Daylight.Of(0, 3, adds));
        AssertThat(storm.Ambient).IsGreater(night.Ambient * .75f);
        AssertThat(storm.Tint.G).IsGreater(night.Tint.G * .75f);
    }

    [TestCase("", true)]
    [TestCase("{\"weather\": \"off\"}", false)]
    [TestCase("{\"weather\": \"on\"}", true)]
    [TestCase("{\"weather\": false, \"view\": \"2d\"}", true)]
    public void TheWeatherIsOnUnlessItWasTurnedOff(string text, bool on)
    {
        var dir = Directory.CreateTempSubdirectory("cimcity-test-").FullName;
        try
        {
            AssertThat(new Settings(dir).Weather).IsTrue();
            File.WriteAllText(Path.Combine(dir, "settings.json"), text);
            AssertThat(new Settings(dir).Weather).IsEqual(on);
            new Settings(dir).Save(Hours.Night);
            AssertThat(new Settings(dir).Weather).IsEqual(on);
            new Settings(dir).Save(!on);
            new Settings(dir).Save(Travel.Direct);
            new Settings(dir).Save(Choice.TwoD);
            AssertThat(new Settings(dir) is { Hours: Hours.Night, Travel: Travel.Direct, Choice: Choice.TwoD } s && s.Weather == !on).IsTrue();
        }
        finally { Directory.Delete(dir, true); }
    }
}
