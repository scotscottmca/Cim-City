// The weather over the city and the water in its tower (#143).
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    static double _cpu, _used, _idle, _all;   // what the made-up device's processor and memory are at, in percent
    static int _looks;
    static Counters MadeUp()
    {
        Interlocked.Increment(ref _looks);
        if (_cpu < 0) throw new InvalidOperationException("the planned reason");
        (_idle, _all) = (_idle + 100 - _cpu, _all + 100);
        return new(_idle, _all, 32L << 30, (long)((32L << 30) * (1 - _used / 100)));
    }

    // Big enough to have a water tower.
    static Reader Town => Fake with
    {
        Classes = (ns, stop) => ns == @"root\good" ? ["Denied", "Failed", "Fine", .. Enumerable.Range(0, 70).Select(i => $"Win32_Thing{i:00}")] : Fake.Classes(ns, stop),
        Count = (ns, name, most, stop) => name.StartsWith("Win32_Thing") ? name.Sum(c => c) * 37 % 400 : Fake.Count(ns, name, most, stop)
    };

    async Task Weather(CityView city, double cpu, double used, Sky sky)
    {
        (_cpu, _used) = (cpu, used);
        for (var i = 0; i < 150 && !(city.Sky == (int)sky && !city.Fading && _runner!.Scene().GetNode<Label>("%Weather").Text.StartsWith($"{sky}: CPU {cpu}%, memory {used}%")); i++) await _runner!.AwaitMillis(50);
        AssertThat(city.Sky).IsEqual((float)sky);
        await _runner!.AwaitMillis(300);
    }

    // The window as the user sees it, with what's over the city.
    Image Seen(CityView city, string name)
    {
        using var all = city.GetViewport().GetTexture().GetImage();
        var at = city.GetGlobalRect();
        var scale = (float)all.GetWidth() / city.GetViewportRect().Size.X;
        var img = all.GetRegion(new Rect2I((Vector2I)(at.Position * scale), (Vector2I)(at.Size * scale)));
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(Here(), "out"));
        img.SavePng(System.IO.Path.Combine(Here(), "out", $"{name}-{Method}.png"));
        return img;
    }

    static float Apart(Image a, Image b)
    {
        var (sum, n) = (0f, 0);
        for (var y = 3; y < a.GetHeight(); y += 5) for (var x = 3; x < a.GetWidth(); x += 5) { Color p = a.GetPixel(x, y), q = b.GetPixel(x, y); sum += Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B); n++; }
        return sum / n;
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheSkyShowsTheLoad(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        (_cpu, _used, Main.Glance) = (5, 40, TimeSpan.FromMilliseconds(200));
        var (main, city) = await OpenCityOf(Town);
        var denied = Homes(main).First(b => b.Class == "Denied").At;
        foreach (var hours in new[] { Hours.Day, Hours.Night })
        {
            Main.Settings.Save(hours);
            city.Look(new Vector2(denied.X, denied.Y), 14);
            await _runner!.AwaitMillis(1200);
            Image? clear = null, before = null;
            foreach (var (sky, cpu) in new[] { (Sky.Clear, 10), (Sky.Cloudy, 30), (Sky.Smog, 60), (Sky.Storm, 95) })
            {
                await Weather(city, cpu, 71, sky);
                var seen = Seen(city, $"sky-{hours}-{sky}-{choice}");
                AssertThat(city.WeatherShows).IsEqual(sky != Sky.Clear);
                if (before != null) AssertThat(Apart(seen, before)).IsGreater(.03f);
                clear ??= seen;
                before = seen;
            }
            AssertThat(Lightness(before!)).IsBetween(Lightness(clear!) * .45f, Lightness(clear!) * (hours == Hours.Day ? .85f : 1.1f));
            await Weather(city, 10, 71, Sky.Clear);
            AssertThat(Apart(Seen(city, "sky-again"), clear!)).IsLess(.01f);
        }

        // Turned off, the words stay.
        Main.Settings.Save(false);
        (_cpu, _used) = (95, 71);
        for (var i = 0; i < 60 && !main.GetNode<Label>("%Weather").Text.StartsWith("Storm"); i++) await _runner!.AwaitMillis(100);
        AssertThat(main.GetNode<Label>("%Weather").Text).IsEqual($"Storm: CPU 95%, memory 71% used ({22.7:N1} of {32.0:N1} GB)");
        AssertThat(city.Sky == 0 && !city.WeatherShows).IsTrue();
    }

    // The clouds and the rain move in a layer of their own, and where Windows shows no animations they stand still.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task AStormDoesNotDrawTheCityAgain(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        (_cpu, _used, Main.Glance) = (95, 40, TimeSpan.FromMilliseconds(200));
        var (_, city) = await OpenCityOf(Town);
        city.Still = false;   // whatever this PC is set to
        await Weather(city, 95, 40, Sky.Storm);
        var half = Drawing.IsSoftware(RenderingServer.GetVideoAdapterName());
        var (drawn, blown, a) = (city.Draws, city.Blows, Seen(city, "rain-1"));
        await _runner!.AwaitMillis(1500);
        AssertThat(city.Draws).IsEqual(drawn);
        AssertThat(city.Blows > blown).IsEqual(!half);
        AssertThat(Apart(Seen(city, "rain-2"), a) > .002f).IsEqual(!half);
        AssertThat(city.Blows - blown).IsLess(35);
        city.Still = true;
        await _runner.AwaitMillis(200);
        blown = city.Blows;
        a = Seen(city, "rain-1");
        await _runner.AwaitMillis(1000);
        AssertThat(city.Blows).IsEqual(blown);
        AssertThat(Apart(Seen(city, "rain-2"), a)).IsLess(.001f);
        (_cpu, _used) = (10, 40);   // at once
        for (var i = 0; i < 60 && city.Sky != 0; i++) { await _runner.AwaitMillis(50); AssertThat(city.Sky is 0 or 3).IsTrue(); }
        AssertThat(city.Sky).IsEqual(0f);
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ARoomIsAsLightInAStorm(string choice)
    {
        if (!Art.HasRooms) return;
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        (_cpu, _used, Main.Glance) = (5, 40, TimeSpan.FromMilliseconds(200));
        var (main, city) = await OpenCityOf(WithDisks(4));
        var home = Homes(main).First(b => b.Class == "Win32_LogicalDisk");
        city.Look(new Vector2(home.At.X, home.At.Y), 14);
        async Task<Image> Inside(string name)
        {
            Click(city, city.On(new Vector2(home.At.X, home.At.Y), .1f));
            for (var i = 0; i < 150 && !city.Open; i++) await _runner!.AwaitMillis(100);
            await _runner!.AwaitMillis(400);
            AssertThat(city.WeatherShows).IsFalse();
            var seen = Seen(city, $"{name}-{choice}");
            _runner.Scene().GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
            for (var i = 0; i < 150 && city.Indoors; i++) await _runner.AwaitMillis(100);
            return seen;
        }
        var fine = await Inside("inside-clear");
        Main.Settings.Save(Hours.Night);
        await Weather(city, 95, 40, Sky.Storm);
        AssertThat(Apart(await Inside("inside-storm"), fine)).IsLess(.01f);
        AssertThat(city.WeatherShows && city.Day == 0).IsTrue();
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheTowerHoldsTheFreeMemory(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        (_cpu, _used, Main.Glance) = (5, 0, TimeSpan.FromMilliseconds(200));
        var (main, city) = await OpenCityOf(Town);
        var sight = main.City!.Sights.Services.Single(s => s.Duty == Duty.Water);
        AssertThat(sight.Place.Town.Path).IsEqual(@"root\good");   // the biggest place
        AssertThat(city.Tower).IsEqual(new Vector2(sight.Plot.X, sight.Plot.Y));
        city.Look(city.Tower!.Value, 8);
        var blues = new System.Collections.Generic.List<int>();
        foreach (var (used, level) in new[] { (0, 1f), (50, .5f), (90, .1f), (100, 0f) })
        {
            _used = used;
            for (var i = 0; i < 100 && city.Level != level; i++) await _runner!.AwaitMillis(50);
            AssertThat(city.Level!.Value).IsEqualApprox(level, .001f);
            await _runner!.AwaitMillis(300);
            blues.Add(Water(Shot(city, $"tower-{used}-{choice}")));
        }
        AssertThat(string.Join(" ", blues.Zip(blues.Skip(1)).Select(p => p.First > p.Second))).IsEqual("True True True");

        // Under the pointer, and it follows the readings.
        var text = main.GetNode<Control>("%Sign").GetNode<Label>("Text");
        city._GuiInput(new InputEventMouseMotion { Position = city.On(city.Tower.Value, .3f) });
        AssertThat(text.IsVisibleInTree() && text.Text.StartsWith("Water tower\n") && text.Text.Contains("100% used")).IsTrue();
        _used = 71;
        for (var i = 0; i < 100 && !text.Text.Contains("71% used"); i++) await _runner!.AwaitMillis(50);
        AssertThat(text.Text.EndsWith($"71% used ({22.7:N1} of {32.0:N1} GB)")).IsTrue();
        city._GuiInput(new InputEventMouseMotion { Position = new Vector2(3, 3) });
        await _runner!.AwaitMillis(600);
        AssertThat(text.IsVisibleInTree() && text.Text.Contains("Water tower")).IsFalse();

        // It can't be read: no water, a clear sky, and the line says so.
        _cpu = -1;
        for (var i = 0; i < 100 && city.Level != null; i++) await _runner.AwaitMillis(50);
        await _runner.AwaitMillis(300);
        AssertThat(city.Level == null && city.Sky == 0).IsTrue();
        AssertThat(Water(Shot(city, $"tower-unknown-{choice}"))).IsEqual(blues[^1]);
        AssertThat(main.GetNode<Label>("%Weather").Text).IsEqual("The weather isn't known: the processor and the memory couldn't be read (the planned reason)");

        int Water(Image img)
        {
            Vector2 from = city.On(city.Tower!.Value + new Vector2(-.45f, -1.6f)) / city.Size * img.GetSize(), to = city.On(city.Tower.Value + new Vector2(.45f, .45f)) / city.Size * img.GetSize();
            var n = 0;
            for (var y = (int)from.Y; y < to.Y; y++) for (var x = (int)from.X; x < to.X; x++) if (img.GetPixel(x, y) is var p && p.B > p.R * 1.3f && p.B > p.G * 1.1f && p.B > .2f) n++;
            return n;
        }
    }

    // Without a graphics card every picture of the city costs, so the sky and the water change in steps and not with every reading.
    [TestCase]
    public async Task WithoutAGraphicsCardTheSkyKeepsForAWhile()
    {
        if (!Drawing.IsSoftware(RenderingServer.GetVideoAdapterName())) return;
        (_cpu, _used, Main.Glance) = (5, 40, TimeSpan.FromMilliseconds(200));
        var (_, city) = await OpenCityOf(Town);
        city.Look(city.Tower!.Value, 14);
        await Weather(city, 30, 40, Sky.Cloudy);
        CityView.Hold = 3;
        await _runner!.AwaitMillis(500);
        var (drawn, moved) = (city.Draws, city.Moves);
        for (var i = 0; i < 20; i++) { (_cpu, _used) = (i % 2 == 0 ? 60 : 30, 30 + i * 2); await _runner.AwaitMillis(250); }
        // In 3D the traffic lights that change are part of the picture (#88).
        AssertThat(city.Draws - drawn - (city.Sprites == null ? city.Moves - moved : 0)).IsBetween(1, 3);
    }

    [TestCase]
    public async Task TheWeatherStopsInTheBackgroundAndCanBeTurnedOff()
    {
        (_cpu, _used, Main.Glance) = (60, 40, TimeSpan.FromMilliseconds(200));
        var (dialog, _, _) = await PickInSettings(0);
        var main = (Main)_runner!.Scene();
        var (city, on, says) = (main.GetNode<CityView>("%City"), main.GetNode<CheckButton>("%WeatherOn"), main.GetNode<Label>("%Weather"));
        for (var i = 0; i < 100 && !city.WeatherShows; i++) await _runner.AwaitMillis(100);
        AssertThat(on.ButtonPressed).IsTrue();
        on.ButtonPressed = false;
        await Settled(city);
        AssertThat(city.WeatherShows).IsFalse();
        AssertThat(new Settings(_dir).Weather).IsFalse();
        AssertThat(says.Text.StartsWith("Smog: CPU 60%")).IsTrue();
        on.ButtonPressed = true;
        await Settled(city);
        AssertThat(city.WeatherShows && new Settings(_dir).Weather && _restarts.Count == 0 && dialog.Visible).IsTrue();

        Main.Away = _ => true;
        await _runner.AwaitMillis(1000);
        var (read, blown) = (_looks, city.Blows);
        await _runner.AwaitMillis(1500);
        AssertThat(_looks).IsEqual(read);
        AssertThat(city.Blows).IsEqual(blown);
        Main.Away = _ => false;
        await _runner.AwaitMillis(1500);
        AssertThat(_looks).IsGreater(read);
    }
}
