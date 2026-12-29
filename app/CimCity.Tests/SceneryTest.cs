// Which model stands where (#84), and the record of every Kenney model (#103). No Godot here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class SceneryTest
{
    static string Repo([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));

    static readonly Lazy<CityMap> Map = new(() => CityMap.Lay(
        [new Town("root", Enumerable.Range(0, 12).Select(n => "Thing" + n).ToList(), null, null), new Town(@"root\big", Enumerable.Range(0, 700).Select(n => "Win32_Service" + n).ToList(), null, null)], 7));
    static IEnumerable<District> Districts => Map.Value.Settlements.SelectMany(s => s.Districts);

    // Version 1 replaces every one of these models, from this record alone (statement 68).
    [TestCase]
    public void EveryModelInTheAppHasACompleteRecord()
    {
        var art = Path.Combine(Repo(), "app", "CimCity", "art");
        var page = File.ReadAllText(Path.Combine(Repo(), "docs", "kenney-models.md"));
        var records = JsonDocument.Parse(File.ReadAllText(Path.Combine(art, "models.json"))).RootElement.EnumerateArray().ToList();
        var shipped = Directory.GetFiles(art, "*.glb").Select(f => Path.GetFileNameWithoutExtension(f)!).Order().ToList();
        AssertThat(shipped.Count).IsGreater(20);
        AssertThat(string.Join(" ", records.Select(r => r.GetProperty("name").GetString()).Order())).IsEqual(string.Join(" ", shipped));
        var missing = new List<string>();
        foreach (var r in records)
        {
            var name = r.GetProperty("name").GetString()!;
            foreach (var field in new[] { "kit", "kitVersion", "file", "fileSha256", "use", "look", "fit", "moving", "size", "scale", "width", "triangles", "materials", "colours" })
                if (!r.TryGetProperty(field, out var v) || v.ValueKind == JsonValueKind.String && v.GetString()!.Trim() == "" || v.ValueKind == JsonValueKind.Array && v.GetArrayLength() == 0) missing.Add($"{name}: {field}");
            // Another model under the same name needs its record made again.
            if (r.GetProperty("glbSha256").GetString() != Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(art, name + ".glb")))).ToLowerInvariant()) missing.Add($"{name}: measured from another file");
            if (!File.Exists(Path.Combine(Repo(), "docs", "kenney-models", name + ".webp"))) missing.Add($"{name}: picture");
            if (!page.Contains($"## {name}\n") || !page.Contains(r.GetProperty("look").GetString()!) || !page.Contains(r.GetProperty("use").GetString()!)) missing.Add($"{name}: in docs/kenney-models.md");
        }
        AssertThat(string.Join("; ", missing)).IsEqual("");
    }

    // This repository is public, and only Kenney's models may be in one. Every picture beside them is one of theirs too.
    [TestCase]
    public void OnlyFreeModelsAreInTheRepository()
    {
        var art = Path.Combine(Repo(), "app", "CimCity", "art");
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(art, "models.json")));
        var records = file.RootElement.EnumerateArray().ToList();
        AssertThat(string.Join(" ", records.Where(r => r.TryGetProperty("pack", out _)).Select(r => r.GetProperty("name").GetString()))).IsEqual("");
        var known = records.Select(r => r.TryGetProperty("texture", out var t) ? t.GetString() : null).Append("top.png").Append("shadows.png").ToHashSet();
        AssertThat(string.Join(" ", Directory.GetFiles(art, "*.png").Select(Path.GetFileName).Where(f => !known.Contains(f)))).IsEqual("");
        AssertThat(File.ReadAllLines(Path.Combine(Repo(), ".gitignore")).Contains("/licensed/")).IsTrue();
    }

    // Nothing Kenney's anywhere else in the app, where the test above wouldn't see it.
    [TestCase]
    public void ModelsAreOnlyInTheArtFolder() => AssertThat(Directory.GetFiles(Path.Combine(Repo(), "app", "CimCity"), "*.*", SearchOption.AllDirectories)
        .Count(f => Path.GetExtension(f).ToLowerInvariant() is ".glb" or ".gltf" or ".fbx" or ".obj" or ".dae" && !f.Contains(Path.DirectorySeparatorChar + "art" + Path.DirectorySeparatorChar))).IsEqual(0);

    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(4, 2)]
    [TestCase(5, 3)]
    [TestCase(19, 3)]
    [TestCase(20, 4)]
    [TestCase(99, 4)]
    [TestCase(100, 5)]
    [TestCase(499, 5)]
    [TestCase(500, 6)]
    [TestCase(1999, 6)]
    [TestCase(2000, 7)]
    [TestCase(1000000, 7)]
    public void TheNumberOfInstancesChoosesTheSizeBand(int instances, int band) => AssertThat(Art.Band(instances)).IsEqual(band);

    [TestCase]
    public void EachBandIsTallerAndWiderThanTheOneBefore()
    {
        List<Model> Of(int band) => Art.Models.Where(m => m.Band == band).ToList();
        for (var b = 1; b < 8; b++)
        {
            AssertThat(Of(b).Count).IsGreater(0);
            AssertThat(Of(b).Min(m => m.Height)).IsGreater(Of(b - 1).Max(m => m.Height));
            AssertThat(Of(b).Min(m => Math.Max(m.Size[0], m.Size[2]) * m.Scale)).IsGreater(Of(b - 1).Max(m => Math.Max(m.Size[0], m.Size[2]) * m.Scale));
        }
    }

    [TestCase]
    public void AClassKeepsItsBuildingAndBothModelsOfABandAreUsed()
    {
        for (var band = 0; band < 8; band++)
        {
            AssertThat(Art.Building("Win32_Process", band)).IsEqual(Art.Building("Win32_Process", band));
            AssertThat(Enumerable.Range(0, 100).Select(n => Art.Building("Class" + n, band)).Distinct().Count()).IsEqual(Art.Models.Count(m => m.Band == band));
        }
    }

    // Every road tile opens to each road beside it, and to nothing else.
    [TestCase]
    public void TheRoadsMeet()
    {
        var wrong = 0;
        foreach (var c in Map.Value.Roads)
        {
            var piece = Scenery.Road(Map.Value, c);
            var opens = Art.Opens(piece.Model, piece.Turn);
            for (var w = 0; w < 4; w++) if ((opens >> w & 1) == 1 != Map.Value.Roads.Contains(c + Cell.Ways[w])) wrong++;
            if (piece.X != c.X || piece.Y != c.Y) wrong++;
        }
        AssertThat(wrong).IsEqual(0);
        AssertThat(Map.Value.Roads.Select(c => Scenery.Road(Map.Value, c).Model).Distinct().Count()).IsEqual(5);
    }

    [TestCase]
    public void EveryBuildingStandsOnItsPlotAndFacesItsStreet()
    {
        foreach (var b in Districts.SelectMany(d => d.Buildings))
        {
            var p = Scenery.House(b, 3);
            AssertThat(new Cell((int)p.X, (int)p.Y) == b.At).IsTrue();
            AssertThat(b.At + Cell.Ways[p.Turn] == b.Front).IsTrue();
        }
        foreach (var m in Art.Models.Where(m => m.Band != null)) AssertThat(Math.Max(m.Size[0], m.Size[2]) * m.Scale).IsLess(1);
    }

    // A plot that can't be read is closed on every side, and plots next to each other are closed as one.
    [TestCase]
    public void WhatCannotBeReadIsClosedOffAllTheWayRound()
    {
        Cell one = new(5, 5), two = new(6, 5);
        foreach (var mark in new[] { Mark.Fence, Mark.Roadworks })
        {
            string[] models = mark == Mark.Fence ? ["fence"] : ["barrier", "beacon", "cone"];
            var alone = Scenery.Around([one], mark).ToList();
            AssertThat(string.Join(" ", alone.Select(p => Art.Models[p.Model].Name).Distinct().Order())).IsEqual(string.Join(" ", models));
            AssertThat(alone.All(p => Math.Max(Math.Abs(p.X - 5), Math.Abs(p.Y - 5)) is > .4f and < .5f)).IsTrue();
            foreach (var way in Cell.Ways) AssertThat(Closed(alone, one, way)).IsGreater(.55);
            var both = Scenery.Around([one, two], mark).ToList();
            AssertThat(Closed(both, one, Cell.Ways[1])).IsEqual(0.0);
            AssertThat(Closed(both, two, Cell.Ways[3])).IsEqual(0.0);
            foreach (var way in new[] { 0, 2, 3 }) AssertThat(Closed(both, one, Cell.Ways[way])).IsGreater(.55);
        }
    }

    // How much of one side of a plot has a fence or a barrier along it.
    static double Closed(List<Piece> pieces, Cell c, Cell way) => pieces.Where(p => Art.Models[p.Model].Name is "fence" or "barrier"
        && Math.Abs(p.X - c.X - way.X * .46) < .05 + Math.Abs(way.Y) * .4 && Math.Abs(p.Y - c.Y - way.Y * .46) < .05 + Math.Abs(way.X) * .4)
        .Sum(p => Art.Models[p.Model] is var m && (way.X != 0) == (p.Turn % 2 == 0) ? m.Size[2] * m.Scale : m.Size[0] * m.Scale);

    [TestCase]
    public void AParkHasTreesInsideItsPlotAndAlwaysTheSame()
    {
        static double Half(Piece t) => Math.Max(Art.Models[t.Model].Size[0], Art.Models[t.Model].Size[2]) * Art.Models[t.Model].Scale / 2;
        var parks = Districts.SelectMany(d => d.Parks).ToList();
        AssertThat(parks.Count).IsGreater(10);
        foreach (var c in parks)
        {
            var trees = Scenery.Park(c).ToList();
            AssertThat(trees.Count).IsEqual(3);
            AssertThat(trees.All(t => Math.Abs(t.X - c.X) + Half(t) <= .5 && Math.Abs(t.Y - c.Y) + Half(t) <= .5)).IsTrue();
            AssertThat(Scenery.Park(c).SequenceEqual(trees)).IsTrue();
        }
    }
}
