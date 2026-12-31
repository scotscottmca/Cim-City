// 3D or 2D, from the adapter the app actually got and the user's choice (#81, statements 45 to 47). No Godot here.
using System;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class DrawingTest
{
    string _dir = "";

    [BeforeTest]
    public void MakeFolder() => _dir = Directory.CreateTempSubdirectory("cimcity-test-").FullName;

    [AfterTest]
    public void RemoveFolder() => Directory.Delete(_dir, true);

    // The names Godot gave on WIN-48VHO3RF3R4, DEVLAB and the hosted runners, in each renderer.
    [TestCase("NVIDIA GeForce RTX 2060 SUPER", false)]
    [TestCase("Intel(R) UHD Graphics 630", false)]
    [TestCase("ANGLE (NVIDIA, NVIDIA GeForce RTX 2060 SUPER (0x00001F06) Direct3D11 vs_5_0 ps_5_0, D3D11)", false)]
    [TestCase("Microsoft Basic Render Driver", true)]
    [TestCase("ANGLE (Microsoft, Microsoft Basic Render Driver (0x0000008C) Direct3D11 vs_5_0 ps_5_0, D3D11-10.0.26100.32860)", true)]
    [TestCase("llvmpipe (LLVM 15.0.7, 256 bits)", true)]
    [TestCase("SwiftShader Device (Subzero)", true)]
    [TestCase("", true)]
    public void ASoftwareAdapterOrNoneIsRecognised(string adapter, bool software) =>
        AssertThat(Drawing.IsSoftware(adapter)).IsEqual(software);

    [TestCase("Automatic", "NVIDIA GeForce RTX 2060 SUPER", true)]
    [TestCase("Automatic", "Microsoft Basic Render Driver", false)]
    [TestCase("Automatic", "", false)]
    [TestCase("ThreeD", "Microsoft Basic Render Driver", true)]
    [TestCase("ThreeD", "NVIDIA GeForce RTX 2060 SUPER", true)]
    [TestCase("TwoD", "NVIDIA GeForce RTX 2060 SUPER", false)]
    [TestCase("TwoD", "Microsoft Basic Render Driver", false)]
    public void TheAdapterDecidesUnlessTheUserHas(string choice, string adapter, bool threeD) =>
        AssertThat(Drawing.ThreeD(Enum.Parse<Choice>(choice), adapter)).IsEqual(threeD);

    // The app starts in the 3D renderer, and only a start can change it. "" means it stays as it is.
    [TestCase(false, "forward_plus", "Microsoft Basic Render Driver", false, "--rendering-method gl_compatibility --rendering-driver opengl3_angle")]
    [TestCase(false, "forward_plus", "NVIDIA GeForce RTX 2060 SUPER", false, "--rendering-method gl_compatibility --rendering-driver opengl3")]
    [TestCase(true, "forward_plus", "NVIDIA GeForce RTX 2060 SUPER", false, "")]
    [TestCase(true, "forward_plus", "Microsoft Basic Render Driver", false, "--rendering-method gl_compatibility --rendering-driver opengl3_angle")]   // twice as fast there, and the other one crashes on Arm
    [TestCase(true, "forward_plus", "Microsoft Basic Render Driver", true, "")]
    [TestCase(false, "gl_compatibility", "Microsoft Basic Render Driver", false, "")]
    [TestCase(true, "gl_compatibility", "Intel(R) HD Graphics", false, "")]   // too old for the 3D renderer: Godot chose this one
    [TestCase(false, "forward_plus", "Microsoft Basic Render Driver", true, "")]   // never twice, whatever came up
    public void ItRestartsOnceAtMost(bool threeD, string method, string adapter, bool restarted, string want) =>
        AssertThat(string.Join(" ", Drawing.Restart(threeD, method, adapter, restarted) ?? [])).IsEqual(want);

    [TestCase("Automatic")]
    [TestCase("ThreeD")]
    [TestCase("TwoD")]
    public void TheChoiceIsKept(string name)
    {
        var dir = Path.Combine(_dir, "CimCity");   // not there yet
        new Settings(dir).Save(Choice.TwoD);
        new Settings(dir).Save(Enum.Parse<Choice>(name));
        AssertThat(new Settings(dir).Choice.ToString()).IsEqual(name);
        AssertThat(string.Join(" ", Directory.GetFileSystemEntries(dir, "*"))).IsEqual(Path.Combine(dir, "settings.json"));
    }

    // Whatever is in the file, the app starts.
    [TestCase("")]
    [TestCase("{")]
    [TestCase("[]")]
    [TestCase("null")]
    [TestCase("{\"view\": 7}")]
    [TestCase("{\"view\": \"4d\"}")]
    public void ADamagedSettingsFileMeansAutomatic(string text)
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), text);
        AssertThat(new Settings(_dir).Choice.ToString()).IsEqual("Automatic");
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{\"view\": \"2d\"}");   // control: a good file is read
        AssertThat(new Settings(_dir).Choice.ToString()).IsEqual("TwoD");
    }

    // Statement 31: the tour the first time, and then what the user chose last. Neither setting loses the other.
    [TestCase]
    public void TheWayThereIsKeptBesideTheChoice()
    {
        AssertThat(new Settings(_dir).Travel == Travel.Tour).IsTrue();
        new Settings(_dir).Save(Choice.TwoD);
        AssertThat(new Settings(_dir).Travel == Travel.Tour).IsTrue();
        new Settings(_dir).Save(Travel.Direct);
        AssertThat(new Settings(_dir) is { Travel: Travel.Direct, Choice: Choice.TwoD }).IsTrue();
        new Settings(_dir).Save(Choice.ThreeD);
        AssertThat(new Settings(_dir) is { Travel: Travel.Direct, Choice: Choice.ThreeD }).IsTrue();
        new Settings(_dir).Save(Travel.Tour);
        AssertThat(new Settings(_dir) is { Travel: Travel.Tour, Choice: Choice.ThreeD }).IsTrue();
    }

    // What's damaged falls back to where it started, and the rest of the file still counts.
    [TestCase("", "Automatic", "Tour")]
    [TestCase("{", "Automatic", "Tour")]
    [TestCase("[]", "Automatic", "Tour")]
    [TestCase("null", "Automatic", "Tour")]
    [TestCase("{\"view\": \"2d\"}", "TwoD", "Tour")]
    [TestCase("{\"view\": \"2d\", \"search\": 5}", "TwoD", "Tour")]
    [TestCase("{\"view\": \"2d\", \"search\": \"bus\"}", "TwoD", "Tour")]
    [TestCase("{\"view\": 7, \"search\": \"direct\"}", "Automatic", "Direct")]
    [TestCase("{\"search\": \"direct\"}", "Automatic", "Direct")]
    public void EachSettingIsReadByItself(string text, string choice, string travel)
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), text);
        var read = new Settings(_dir);
        AssertThat($"{read.Choice} {read.Travel}").IsEqual($"{choice} {travel}");
    }
}
