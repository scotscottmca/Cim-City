// Finding a class by either of its names, in every namespace (#86, statement 29). No Godot here.
using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class SearchTest
{
    static readonly CityMap Map = CityMap.Lay([
        new Town("root", ["CIM_Error", "__Thing"], null, null),
        new Town(@"root\cimv2", ["CIM_Error", "CIM_Process", "Win32_Process", "Win32_ProcessStartup", "Win32_ProcessorNode", "Win32_LogicalDisk", "Win32_PnPSignedDriver", "Win32_Service"], null, null),
        new Town(@"root\locked", [], new Unreadable(Mark.Fence, "Fenced off", "no entry"), null),
        new Town(@"root\other", ["CIM_Error", "Fine", "MSFT_Process"], null, null)], 7);
    static readonly Search Search = new(Map);

    static string Raw(string text) => string.Join(" ", Search.For(text).Select(f => f.Building.Class));

    // Case, underscores and the order of the words don't matter, and a part of a name is enough.
    [TestCase("Win32_LogicalDisk")]
    [TestCase("win32_logicaldisk")]
    [TestCase("LogicalDisk")]
    [TestCase("Logical Disks Warehouse")]
    [TestCase("logical disk")]
    [TestCase("  disk   logical ")]
    [TestCase("win32 disk")]
    [TestCase("warehouse")]
    public void AClassIsFoundByEitherName(string text) => AssertThat(Raw(text)).IsEqual("Win32_LogicalDisk");

    [TestCase]
    public void EveryClassIsFoundInItsOwnNamespace()
    {
        foreach (var s in Map.Settlements) foreach (var d in s.Districts) foreach (var b in d.Buildings)
            foreach (var name in new[] { b.Class, Names.Friendly(b.Class) })
                AssertThat(Search.For(name).Count(f => f.Building == b && f.Place == s && f.District == d && f.Friendly == Names.Friendly(b.Class))).IsEqual(1);
    }

    // One result for each namespace that has the class, the biggest namespace first.
    [TestCase]
    public void AClassInSeveralNamespacesIsFoundInEach() =>
        AssertThat(string.Join(" ", Search.For("CIM_Error").Select(f => f.Place.Town.Path))).IsEqual(@"root\cimv2 root\other root");

    // The class that's called just that comes first, and Windows' own before the ones it's made from.
    [TestCase]
    public void TheNearestNameComesFirst()
    {
        AssertThat(Raw("process")).IsEqual("Win32_Process CIM_Process MSFT_Process Win32_ProcessorNode Win32_ProcessStartup");
        AssertThat(Raw("CIM_Process")).IsEqual("CIM_Process");
        AssertThat(Raw("drivers")).IsEqual("Win32_PnPSignedDriver");
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("no such class")]
    [TestCase("logical service")]   // both are there, but in no one class
    public void WhatIsNotThereIsNotFound(string text) => AssertThat(Search.For(text).Count).IsEqual(0);
}
