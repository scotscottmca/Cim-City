// No Godot here: plain classes only, so these run in milliseconds.
using System;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class LogicTest
{
    [TestCase("Microsoft Basic Render Driver", true)]
    [TestCase("ANGLE (Microsoft, Microsoft Basic Render Driver Direct3D11 vs_5_0 ps_5_0)", true)]
    [TestCase("NVIDIA GeForce RTX 2060 SUPER", false)]
    [TestCase("Intel(R) UHD Graphics 630", false)]
    public void SoftwareAdapterMeans2D(string adapter, bool software) => AssertThat(Parts.IsSoftware(adapter)).IsEqual(software);

    [TestCase]
    public void Cimv2IsListed() => AssertThat(Parts.Namespaces().Contains("cimv2", StringComparer.OrdinalIgnoreCase)).IsTrue();
}
