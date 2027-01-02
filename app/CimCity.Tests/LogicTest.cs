// No Godot here: plain classes only, so these run in milliseconds (apart from the WMI reads).
using System;
using System.IO;
using System.Linq;
using System.Threading;
using GdUnit4;
using Microsoft.Management.Infrastructure;
using static GdUnit4.Assertions;

[TestSuite]
public class LogicTest
{
    string _dir = "";

    [BeforeTest]
    public void MakeFolder() => _dir = Directory.CreateTempSubdirectory("cimcity-test-").FullName;

    [AfterTest]
    public void RemoveFolder() => Directory.Delete(_dir, true);

    [TestCase]
    public void TheClassesOfCimv2AreListed()
    {
        var names = Wmi.ClassNames(@"root\cimv2", CancellationToken.None);
        AssertThat(names.Contains("Win32_OperatingSystem")).IsTrue();
        AssertThat(names.Contains("Win32_Process")).IsTrue();
        AssertThat(names.Count).IsGreater(500);
    }

    // Statement 52. A dialog of its own has the focus instead of the window, and then the app is still in use.
    [TestCase]
    public void ItIsInTheBackgroundWithoutTheFocusOrMinimised()
    {
        AssertThat(Main.InBackground(false, [true])).IsFalse();
        AssertThat(Main.InBackground(false, [false, true])).IsFalse();
        AssertThat(Main.InBackground(false, [false])).IsTrue();
        AssertThat(Main.InBackground(true, [true])).IsTrue();
    }

    // Counted another way: WMI's own schema query instead of the class enumeration.
    [TestCase]
    public void NoClassIsMissing()
    {
        using var session = CimSession.Create(null);
        var want = session.QueryInstances(@"root\cimv2", "WQL", "SELECT * FROM meta_class")
            .Select(c => c.CimSystemProperties.ClassName).Where(n => !n.StartsWith("__")).ToHashSet();
        var got = Wmi.ClassNames(@"root\cimv2", CancellationToken.None);
        AssertThat(string.Join(", ", want.Except(got))).IsEqual("");
        AssertThat(string.Join(", ", got.Except(want))).IsEqual("");
    }

    [TestCase]
    public void SystemClassesAreLeftOutAndTheRestIsSorted()
    {
        var names = Wmi.ClassNames(@"root\cimv2", CancellationToken.None);
        AssertThat(names.Count).IsGreater(0);
        AssertThat(names.Any(n => n.StartsWith("__"))).IsFalse();
        AssertThat(names.SequenceEqual(names.Order(StringComparer.OrdinalIgnoreCase))).IsTrue();
        AssertThat(names.Distinct().Count()).IsEqual(names.Count);
    }

    [TestCase]
    public void ANamespaceThatIsNotThereIsAnError() =>
        AssertThrown(() => Wmi.ClassNames(@"root\not_a_namespace", CancellationToken.None)).IsInstanceOf<CimException>();

    [TestCase]
    public void RenderersCachesAreRemovedAndSettingsAreKept()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "shader_cache", "EGL"));
        File.WriteAllText(Path.Combine(_dir, "shader_cache", "EGL", "ab.cache"), "x");
        Directory.CreateDirectory(Path.Combine(_dir, "vulkan"));
        File.WriteAllText(Path.Combine(_dir, "vulkan", "pipelines.cache"), "x");
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{}");
        Caches.Remove(_dir);
        AssertThat(string.Join(", ", Directory.GetFileSystemEntries(_dir).Select(Path.GetFileName))).IsEqual("settings.json");
    }

    [TestCase]
    public void RemovingCachesThatAreNotThereDoesNothing() => Caches.Remove(Path.Combine(_dir, "missing"));

    [TestCase]
    public void TheLogHoldsOneLaunch()
    {
        var dir = Path.Combine(_dir, "CimCity");
        new AppLog(dir).Write("first launch");
        new AppLog(dir).Write("second launch");
        var text = File.ReadAllText(Path.Combine(dir, "app.log"));
        AssertThat(text.Contains("second launch")).IsTrue();
        AssertThat(text.Contains("first launch")).IsFalse();
    }

    // A full disk or a denied folder must not stop the app. Here a file stands where the folder should go.
    [TestCase]
    public void ALogThatCannotBeWrittenIsNotAnError()
    {
        var file = Path.Combine(_dir, "taken");
        File.WriteAllText(file, "");
        new AppLog(file).Write("nowhere to go");
        AssertThat(File.ReadAllText(file)).IsEqual("");
    }
}
