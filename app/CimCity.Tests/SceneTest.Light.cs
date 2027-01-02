// Day and night over the city (#144).
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    static DateTime Hour(int hour, int minute = 0) => new(2027, 1, 1, hour, minute, 0);

    // How light a picture is, from 0 to 1.
    static float Lightness(Image img)
    {
        var (sum, n) = (0f, 0);
        for (var y = 2; y < img.GetHeight(); y += 7) for (var x = 2; x < img.GetWidth(); x += 7) { sum += img.GetPixel(x, y).Luminance; n++; }
        return sum / n;
    }

    async Task Settled(CityView city)
    {
        for (var i = 0; i < 100 && city.Fading; i++) await _runner!.AwaitMillis(100);
        await _runner!.AwaitMillis(400);
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheCityGetsDarkWhenTheClockSaysSo(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.Clock = () => Hour(18, 59);
        var (main, city) = await OpenCity();
        var fine = Homes(main).First(b => b.Class == "Fine");
        city.Look(new Vector2(fine.At.X, fine.At.Y), 16);
        city.Still = false;   // whatever this PC is set to
        await Settled(city);
        var day = Lightness(Shot(city, $"day-{choice}"));
        AssertThat(city.Day).IsEqual(1f);

        Main.Clock = () => Hour(19);
        for (var i = 0; i < 40 && !city.Fading; i++) await _runner!.AwaitMillis(50);
        AssertThat(city.Fading || city.InSteps).IsTrue();   // it doesn't jump
        await Settled(city);
        AssertThat(city.Day).IsEqual(0f);
        var night = Lightness(Shot(city, $"night-{choice}"));
        AssertThat(night).IsBetween(day * .2f, day * .75f);

        // Nothing is drawn any more once it's dark, apart from what moves: the traffic lights change, and in 3D they're part of the picture (#88).
        var (drawn, moved) = (city.Draws, city.Moves);
        await _runner!.AwaitMillis(2500);
        AssertThat(city.Draws - drawn).IsEqual(choice == "ThreeD" ? city.Moves - moved : 0);
        AssertThat(city.Moves - moved).IsLess(15);   // a light changes now and then, not in every frame

        // The clock jumps, such as after a night's sleep.
        Main.Clock = () => Hour(11).AddDays(3);
        await _runner.AwaitMillis(1300);
        await Settled(city);
        AssertThat(Lightness(city.Texture.GetImage())).IsEqualApprox(day, .01f);

        // Windows is set to show no animations.
        city.Still = true;
        Main.Clock = () => Hour(6, 59);
        for (var i = 0; i < 40 && city.Day == 1; i++) await _runner.AwaitMillis(50);
        AssertThat(city.Day).IsEqual(0f);
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ACityOpenedAtNightIsDarkAtOnce(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        Main.Clock = () => Hour(23);
        var (main, city) = await OpenCity();
        AssertThat(city.Day).IsEqual(0f);
        // Every kind of sign, near and far.
        foreach (var (name, at, wide) in new[] { ("fence", Homes(main).First(b => b.Class == "Denied").At, 10f), ("roadworks", Homes(main).First(b => b.Class == "Failed").At, 10f), ("rank", main.City!.Sights.Ranks[0].Plot, 8f), ("board", main.City.Sights.Boards.Values.First(), 8f), ("gate", main.City.Settlements.SelectMany(s => s.Gates).First(), 8f), ("far", main.City.Settlements[0].Centre, 60f) })
        {
            city.Look(new Vector2(at.X, at.Y), wide);
            await _runner!.AwaitMillis(300);
            Shot(city, $"night-{name}-{choice}");
        }
    }

    // A dark room means that it doesn't match, or isn't in use. The night has nothing to do with that.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task ARoomIsAsLightByNightAsByDay(string choice)
    {
        if (!Art.HasRooms) return;
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city) = await OpenCityOf(WithDisks(4));
        var home = Homes(main).First(b => b.Class == "Win32_LogicalDisk");
        city.Look(new Vector2(home.At.X, home.At.Y), 14);
        city.AtOnce = true;
        async Task<float> Inside(string name)
        {
            Click(city, city.On(new Vector2(home.At.X, home.At.Y), .1f));
            for (var i = 0; i < 150 && !city.Open; i++) await _runner!.AwaitMillis(100);
            await _runner!.AwaitMillis(400);
            var light = Lightness(Shot(city, $"{name}-{choice}"));
            _runner.Scene().GetNode<Button>("%Back").EmitSignal(BaseButton.SignalName.Pressed);
            for (var i = 0; i < 150 && city.Indoors; i++) await _runner.AwaitMillis(100);
            await _runner.AwaitMillis(400);
            return light;
        }
        var day = await Inside("inside-by-day");
        Main.Settings.Save(Hours.Night);
        await _runner!.AwaitMillis(1200);
        await Settled(city);
        var before = Lightness(city.Texture.GetImage());
        AssertThat(await Inside("inside-by-night")).IsEqualApprox(day, .005f);
        AssertThat(Lightness(city.Texture.GetImage())).IsEqualApprox(before, .005f);
        AssertThat(before).IsLess(day * .75f);
    }

    [TestCase]
    public async Task DayAndNightCanBeFixedInSettings()
    {
        var (dialog, view, hint) = await PickInSettings(0);
        var main = (Main)_runner!.Scene();
        var (city, hours) = (main.GetNode<CityView>("%City"), main.GetNode<OptionButton>("%Hours"));
        for (var i = 0; i < 100 && city.Pieces == 0; i++) await _runner.AwaitMillis(100);
        AssertThat(string.Join("|", Enumerable.Range(0, hours.ItemCount).Select(hours.GetItemText))).IsEqual("Follow the clock|Always day|Always night");
        AssertThat(hours.Selected).IsEqual(0);
        async Task Pick(Hours h) { hours.Select((int)h); hours.EmitSignal(OptionButton.SignalName.ItemSelected, (int)h); await _runner!.AwaitMillis(100); await Settled(city); }
        var before = new Settings(_dir).Choice;
        await Pick(Hours.Night);
        AssertThat(city.Day).IsEqual(0f);
        Main.Clock = () => Hour(3);
        await Pick(Hours.Day);
        AssertThat(city.Day).IsEqual(1f);
        await _runner.AwaitMillis(1500);
        AssertThat(city.Day).IsEqual(1f);   // whatever the clock says
        AssertThat(new Settings(_dir).Hours == Hours.Day && new Settings(_dir).Choice == before).IsTrue();
        AssertThat(_restarts.Count).IsEqual(0);
        AssertThat(dialog.Visible).IsTrue();

        // It can't be saved: it says so, and stays as it was.
        var taken = Path.Combine(_dir, "taken");
        File.WriteAllText(taken, "");
        Main.Settings = new Settings(taken);
        hours.EmitSignal(OptionButton.SignalName.ItemSelected, (int)Hours.Night);
        AssertThat(hint.Text.StartsWith("Couldn't save")).IsTrue();
        AssertThat(hours.Selected).IsEqual((int)Main.Settings.Hours);
    }
}
