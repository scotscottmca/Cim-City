// Day and night (#144): when it's which, what the settings keep, and how much light there is. No Godot here.
using System;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class LightTest
{
    string _dir = "";

    [BeforeTest]
    public void MakeFolder() => _dir = Directory.CreateTempSubdirectory("cimcity-test-").FullName;

    [AfterTest]
    public void RemoveFolder() => Directory.Delete(_dir, true);

    static DateTime At(string time) => DateTime.Parse($"2027-01-01T{time}");

    [TestCase("00:00", false)]
    [TestCase("06:59", false)]
    [TestCase("07:00", true)]
    [TestCase("18:59", true)]
    [TestCase("19:00", false)]
    public void DayIsFromSevenToSeven(string time, bool day)
    {
        AssertThat(Daylight.IsDay(Hours.Clock, At(time))).IsEqual(day);
        AssertThat(Daylight.IsDay(Hours.Day, At(time))).IsTrue();
        AssertThat(Daylight.IsDay(Hours.Night, At(time))).IsFalse();
    }

    // Windows' own clock, which .NET's agrees with while nobody changes the time zone.
    [TestCase]
    public void TheClockIsWindowsOwn() => AssertThat(Math.Abs((Main.WindowsClock() - DateTime.Now).TotalSeconds)).IsLess(2.0);

    [TestCase("", "Automatic Tour Clock")]
    [TestCase("{", "Automatic Tour Clock")]
    [TestCase("{\"time\": \"night\"}", "Automatic Tour Night")]
    [TestCase("{\"time\": \"day\"}", "Automatic Tour Day")]
    [TestCase("{\"time\": \"noon\", \"view\": \"2d\"}", "TwoD Tour Clock")]
    [TestCase("{\"time\": 7, \"search\": \"direct\"}", "Automatic Direct Clock")]
    [TestCase("{\"time\": \"night\", \"view\": 7}", "Automatic Tour Night")]
    public void TheSettingIsReadByItself(string text, string want)
    {
        AssertThat(new Settings(_dir).Hours.ToString()).IsEqual("Clock");   // no file
        File.WriteAllText(Path.Combine(_dir, "settings.json"), text);
        var read = new Settings(_dir);
        AssertThat($"{read.Choice} {read.Travel} {read.Hours}").IsEqual(want);
    }

    [TestCase]
    public void ChangingOneSettingKeepsTheOthers()
    {
        string Now() => new Settings(_dir) is var s ? $"{s.Choice} {s.Travel} {s.Hours}" : "";
        new Settings(_dir).Save(Hours.Night);
        AssertThat(Now()).IsEqual("Automatic Tour Night");
        new Settings(_dir).Save(Choice.TwoD);
        AssertThat(Now()).IsEqual("TwoD Tour Night");
        new Settings(_dir).Save(Travel.Direct);
        AssertThat(Now()).IsEqual("TwoD Direct Night");
        new Settings(_dir).Save(Hours.Day);
        AssertThat(Now()).IsEqual("TwoD Direct Day");
    }

    static float Grey(Tone t) => t.R * .3f + t.G * .59f + t.B * .11f;

    // In either renderer and in 2D: the night is darker and bluer, and not black.
    [TestCase(false)]
    [TestCase(true)]
    public void TheNightIsDarkAndBlue(bool adds)
    {
        var (day, night) = (Daylight.Of(1, 0, adds), Daylight.Of(0, 0, adds));
        AssertThat(night.Sun).IsBetween(day.Sun * .1f, day.Sun * .5f);
        AssertThat(night.Ambient).IsBetween(day.Ambient * .2f, day.Ambient * .8f);
        AssertThat(Grey(night.Tint)).IsBetween(.35f, .65f);
        AssertThat(day.Tint == new Tone(1, 1, 1)).IsTrue();
        foreach (var t in new[] { night.Tint, night.SunColour, night.AmbientColour }) AssertThat(t.B > t.G && t.G > t.R).IsTrue();
        AssertThat(night.Shadow).IsLess(day.Shadow);
        // Halfway is between the two.
        AssertThat(Daylight.Of(.5f, 0, adds).Sun).IsBetween(night.Sun, day.Sun);
    }
}
