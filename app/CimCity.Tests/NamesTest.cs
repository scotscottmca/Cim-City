// A friendly name for every class (statement 6). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class NamesTest
{
    [TestCase("Win32_PnPSignedDriver", "Signed Drivers Depot")]   // the example in docs/intent/INTENT.md
    [TestCase("Win32_Process", "Processes Factory")]
    [TestCase("Win32_Service", "Services Depot")]
    [TestCase("Win32_LogicalDisk", "Logical Disks Warehouse")]
    [TestCase("Win32_NetworkAdapterConfiguration", "Network Adapter Configurations Exchange")]
    [TestCase("Win32_BIOS", "BIOS Workshop")]
    [TestCase("Win32_Battery", "Batteries Workshop")]
    [TestCase("Win32_PhysicalMemory", "Physical Memory Workshop")]
    [TestCase("Win32_DiskDriveToDiskPartition", "Disk Drive to Disk Partitions Warehouse")]
    [TestCase("Win32_PerfFormattedData_PerfOS_Processor", "Processor Meters")]
    [TestCase("Win32_PerfRawData_PerfOS_Processor", "Raw Processor Meters")]
    [TestCase("Win32_PingStatus", "Ping Status Exchange")]
    [TestCase("Msvm_VirtualEthernetSwitch", "Hyper-V Virtual Ethernet Switches Exchange")]
    [TestCase("MSiSCSIInitiator_TargetClass", "iSCSI Initiator Target Classes Warehouse")]
    [TestCase("CIM_ComputerSystem", "Computer Systems Office")]
    [TestCase("StdRegProv", "Standard Registry Providers Hall")]
    public void AFriendlyNameSaysWhatIsInTheBuilding(string name, string friendly) => AssertThat(Names.Friendly(name)).IsEqual(friendly);

    // Every class of this device has a name that reads like one.
    [TestCase]
    public async Task EveryClassOfThisDeviceHasOne()
    {
        var towns = await Region.Read(Wmi.Reader, _ => { }, TimeSpan.FromSeconds(60), CancellationToken.None);
        var names = towns.SelectMany(t => t.Classes).Distinct().ToList();
        AssertThat(names.Count).IsGreater(1000);
        var bad = names.Where(n => Names.Friendly(n) is var f && (f != f.Trim() || f.Length is < 3 or > 120 || f.Contains('_') || f.Contains("  ") || !char.IsUpper(f[0]) && !char.IsDigit(f[0]) && !f.StartsWith("iSCSI "))).ToList();
        AssertThat(string.Join(", ", bad.Take(10).Select(n => $"{n}: '{Names.Friendly(n)}'"))).IsEqual("");
    }
}
