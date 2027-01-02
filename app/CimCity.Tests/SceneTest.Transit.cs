// The railway, the trams and the metro in the window (#87).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

public partial class SceneTest
{
    // A device with families of classes, providers that serve many or few of them, and one provider in two namespaces.
    static readonly string[] Families = ["Setting", "LogicalElement", "Dependency"], Served = ["CIMWin32", "WmiPerfInst", "MSIProv", "DFSProvider"];
    static List<Fact> LinkedFacts => [new("CIM_Top", null, null), .. Families.Select(f => new Fact("CIM_" + f, "CIM_Top", null)),
        .. Enumerable.Range(0, 260).Select(n => new Fact($"Win32_{(n % 5 == 0 ? "Disk" : n % 5 == 1 ? "Network" : n % 5 == 2 ? "Service" : n % 5 == 3 ? "Process" : "Printer")}{n}", n < 90 ? "CIM_" + Families[n * 7 % 3] : null, n % 2 == 0 ? Served[n % 20 == 0 ? 3 : n % 12 == 0 ? 2 : n % 3 == 0 ? 1 : 0] : null))];
    static Reader WithTransit(Func<string, IReadOnlyList<Fact>>? facts = null) => new(
        (ns, _) => ns switch { "root" => ["cimv2", "DEFAULT", "subscription", "locked"], @"root\cimv2" => ["ms_409"], _ => [] },
        (ns, _) => ns == @"root\cimv2" ? [.. LinkedFacts.Select(f => f.Class)] : ns == @"root\locked" ? throw new UnauthorizedAccessException("no entry") : [.. Enumerable.Range(0, 20).Select(n => $"Win32_Thing{n}")],
        (_, _, _) => { }, (_, name, _, _) => name.StartsWith("CIM_") ? null : name.Length * 7 % 40)
    {
        Providers = (ns, _) => ns switch { @"root\cimv2" => [.. Served.Select(p => new Provider(p, $"{{{p}}}", p.ToLowerInvariant() + ".dll"))], @"root\DEFAULT" or @"root\subscription" => [new("Consumers", "{C}", "wbemcons.dll")], _ => [] },
        Facts = (ns, _) => facts != null ? facts(ns) : ns == @"root\cimv2" ? LinkedFacts : [],
        Hosts = _ => [new(4711, @"root\CIMV2", "cimwin32", "DefaultNetworkServiceHost")]
    };

    async Task<(Main main, CityView city)> OpenTransit(string choice)
    {
        Main.Settings.Save(Enum.Parse<Choice>(choice));
        var (main, city) = await OpenCityOf(WithTransit());
        for (var i = 0; i < 100 && main.Metro?.Lines.Count is null or 0; i++) await _runner!.AwaitMillis(100);
        await _runner!.AwaitMillis(1500);
        return (main, city);
    }

    async Task<string> SignAt(CityView city, Vector2 tile)
    {
        _runner!.Scene().GetNode<Control>("%Sign").Hide();
        city._GuiInput(new InputEventMouseMotion { Position = city.On(tile) });
        await _runner.AwaitMillis(50);
        var sign = _runner.Scene().GetNode<Control>("%Sign");
        return sign.Visible ? sign.GetNode<Label>("Text").Text : "";
    }
    static Vector2 Tile(Cell c) => new(c.X, c.Y);

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheRailwayJoinsThePlacesAndSaysWhat(string choice)
    {
        var (main, city) = await OpenTransit(choice);
        var (rails, places) = (main.City!.Rails, main.City.Settlements);
        int Of(string path) => places.Select((s, n) => (s, n)).Single(p => p.s.Town.Path == path).n;
        var station = rails.Stations[Of(@"root\DEFAULT")];
        city.Look(Tile(station.Plot), 14);
        await _runner!.AwaitMillis(600);
        Shot(city, $"railway-station-{choice}");
        AssertThat(city.Riding).IsGreater(0);
        AssertThat(await SignAt(city, Tile(station.Plot))).Contains(@"Railway station of root\DEFAULT").Contains("Main line: root and 4 namespaces inside it").Contains("share the provider Consumers");
        // On a track away from everything else.
        var extra = rails.Lines.Single(l => !l.Main);
        var on = extra.Runs[0].Way.First(c => rails.LinesAt(c).Count() == 1 && !main.City.Roads.Contains(c));
        city.Look(Tile(on), 14);
        AssertThat(await SignAt(city, Tile(on))).IsEqual("Railway\nExtra line: root\\DEFAULT, root\\subscription share the provider Consumers");
        // A level crossing.
        city.Look(Tile(rails.Track.Keys.First(main.City.Roads.Contains)), 10);
        await _runner.AwaitMillis(300);
        Shot(city, $"railway-crossing-{choice}");
        city.Look(Tile(places[0].Centre), 120);
        await _runner.AwaitMillis(300);
        Shot(city, $"railway-far-{choice}");
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TramLinesLieInTheStreetsAndSayWhoseTheyAre(string choice)
    {
        var (main, city) = await OpenTransit(choice);
        var trams = main.Trams!;
        AssertThat(string.Join(" ", trams.Lines.Select(l => l.Ancestor).Order())).IsEqual("CIM_Dependency CIM_LogicalElement CIM_Setting");
        var line = trams.Lines[0];
        city.Look(Tile(line.Stops[1]), 12);
        await _runner!.AwaitMillis(600);
        Shot(city, $"trams-{choice}");
        city.Look(Tile(line.Place.Centre), 45);
        await _runner.AwaitMillis(300);
        Shot(city, $"trams-far-{choice}");
        var built = main.City!.Settlements.SelectMany(s => s.Districts).SelectMany(d => d.Buildings).Select(b => b.At).ToHashSet();
        // Not behind a building: in 3D a tall one is in front of the street.
        var on = trams.Track.Keys.First(c => trams.LinesAt(c).Count == 1 && !main.Metro!.Lines.Any(l => l.Street == c) && Enumerable.Range(1, 3).All(n => !built.Contains(new Cell(c.X, c.Y + n))));
        city.Look(Tile(on), 20);
        AssertThat(await SignAt(city, Tile(on))).StartsWith($"Tram line {trams.LinesAt(on)[0].Ancestor}: 30 classes inherit from it");
        // A class's own sign has it too.
        var b = line.Family.First(b => main.Metro!.Of(b) != null);
        city.Look(Tile(b.At), 14);
        AssertThat(await SignAt(city, Tile(b.At))).Contains($"Provider: {main.Metro!.Of(b)!.Provider.Name} (").Contains($"Inherits from {line.Ancestor}").Contains($"Tram line {line.Ancestor}");
    }

    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheUndergroundViewShowsEachProvidersLine(string choice)
    {
        var (main, city) = await OpenTransit(choice);
        var button = main.GetNode<Button>("%Settings").GetParent().GetNode<Button>("Metro");
        var metro = main.Metro!;
        var cimwin = metro.Lines.Single(l => l.Provider.Name == "CIMWin32");
        var (x, y) = cimwin.Point(0);
        Vector2 door = new((float)x, (float)y);
        city.Look(door, 10);
        await _runner!.AwaitMillis(600);
        Shot(city, $"metro-entrance-{choice}");
        AssertThat(await SignAt(city, door)).StartsWith("Metro station\nCIMWin32\ncimwin32.dll\n").Contains(@"classes in root\cimv2");

        city.Look(Tile(cimwin.Place.Centre), 45);
        await _runner.AwaitMillis(200);
        var above = Shot(city, $"metro-above-{choice}");
        button.ButtonPressed = true;
        await _runner.AwaitMillis(800);
        AssertThat(city.Underground && city.ShownLines.Count == metro.Lines.Count).IsTrue();
        AssertThat(string.Join(" ", city.StationNames.Select(n => n.Text).Order())).IsEqual("CIMWin32 DFSProvider MSIProv WmiPerfInst");   // two of them are beside each other
        AssertThat(city.Riding).IsBetween(1, metro.Lines.Count);
        var below = Shot(city, $"metro-{choice}");
        ShotOfAll($"metro-names-{choice}");   // the names are over the picture of the city
        static float Bright(Image img) => Enumerable.Range(0, 400).Average(n => img.GetPixel(n * 37 % img.GetWidth(), n * 91 % img.GetHeight()).Luminance);
        AssertThat(Bright(below)).IsLess(Bright(above) * .75f);
        AssertThat(await SignAt(city, door)).StartsWith("CIMWin32\ncimwin32.dll\n").Contains("Runs now in WmiPrvSE.exe, process 4711");

        // A station shows its own line alone, and the same again goes back up.
        Click(city, city.On(door));
        await _runner.AwaitMillis(300);
        AssertThat(city.Chosen == cimwin && city.ShownLines.Single() == cimwin).IsTrue();
        Shot(city, $"metro-one-{choice}");
        city.Look(door, 12);
        await _runner.AwaitMillis(300);
        Shot(city, $"metro-one-near-{choice}");
        Click(city, city.On(door));
        AssertThat(city.Underground || button.ButtonPressed).IsFalse();

        // From above, an entrance leads to its own line. Escape goes back.
        Click(city, city.On(door));
        AssertThat(city.Chosen == cimwin && button.ButtonPressed).IsTrue();
        main._UnhandledKeyInput(new InputEventAction { Action = "ui_cancel", Pressed = true });
        AssertThat(city.Underground || button.ButtonPressed).IsFalse();
        await _runner.AwaitMillis(300);
        AssertThat(Math.Abs(Bright(Shot(city, $"metro-back-{choice}")) - Bright(above))).IsLess(.15f);
    }

    // The night (#144) is over the city and not under it: the lines are told apart by their colours.
    [TestCase("TwoD")]
    [TestCase("ThreeD")]
    public async Task TheMetrosLinesKeepTheirColoursAtNight(string choice)
    {
        var (main, city) = await OpenTransit(choice);
        var line = main.Metro!.Lines.Single(l => l.Provider.Name == "CIMWin32");
        var (x, y) = line.Point(1);   // a stop under a building. At the first one the entrance stands, which does get dark
        Vector2 stop = new((float)x, (float)y);
        city.Look(stop, 12);
        main.ShowMetro(line);
        async Task<Color> Seen(string name) { await _runner!.AwaitMillis(500); return Shot(city, name).GetPixelv((Vector2I)(city.On(stop) * city.Texture.GetSize() / city.Size)); }
        var day = await Seen($"metro-day-{choice}");
        Main.Clock = () => new DateTime(2027, 1, 1, 23, 0, 0);
        for (var i = 0; i < 100 && (city.Day > 0 || city.Fading); i++) await _runner!.AwaitMillis(100);
        AssertThat(city.Day).IsEqual(0f);
        var night = await Seen($"metro-night-{choice}");
        AssertThat(Math.Max(Math.Abs(day.R - night.R), Math.Max(Math.Abs(day.G - night.G), Math.Abs(day.B - night.B)))).IsLess(.06f);
        AssertThat(day.Luminance).IsGreater(.2f);   // on the line, and not beside it
    }

    // The city is there without it, and the log says why.
    [TestCase]
    public async Task WithoutTheFactsThereIsStillARailway()
    {
        Main.Settings.Save(Choice.TwoD);
        var (main, _) = await OpenCityOf(WithTransit(_ => throw new InvalidOperationException("the planned reason")));
        await _runner!.AwaitMillis(500);
        AssertThat(main.City!.Rails.Stations.Count).IsEqual(6);
        AssertThat(main.Metro!.Lines.Count + main.Trams!.Lines.Count).IsEqual(0);
        var log = File.ReadAllText(Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "CimCity", "app.log"));
        AssertThat(log.Contains("what its classes inherit from and who provides them") && log.Contains("the planned reason")).IsTrue();
    }
}
