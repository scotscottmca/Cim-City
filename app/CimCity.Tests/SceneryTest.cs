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
    public void TheNumberOfInstancesChoosesTheSizeBand(int instances, int band)
    {
        // Blocks of flats come in more sizes than one for each band (FlatsTest).
        foreach (var n in Enumerable.Range(0, 50)) AssertThat(Art.Models[Art.Building("Class" + n, Art.Size(instances))].Band).IsEqual(band);
    }

    // Both lists of models, the licensed one and the free one, have to name files that are in the app.
    [TestCase]
    public void EveryModelHasItsFile()
    {
        foreach (var m in Art.Models) AssertThat(Art.File((m.SameAs ?? m.Name) + ".glb").Length).IsGreater(0);
    }

    // What moves, runs and is built in the city. Both sets have all of it, and each piece fits a tile, because in 2D it's one picture of that size.
    [TestCase]
    public void TheCitysOwnThingsAreInTheSetAndFitATile()
    {
        foreach (var name in ("car-a car-b car-c car-d car-e car-f bus police ambulance fire-engine garbage tram train-engine train-coach metro-train traffic-light tram-rail-straight tram-rail-bend tram-stop "
            + "metro-entrance rail-straight rail-bend rail-crossing rail-station hospital police-station fire-station garbage-depot yard water-tower water scaffold crane boards").Split(' '))
        {
            var m = Art.Models[Art.Of(name)];
            AssertThat(Math.Max(m.Size[0], m.Size[2]) * m.Scale).IsLess(1.001);
            AssertThat(m.Band == null && !m.Room).IsTrue();
        }
        Model Of(string name) => Art.Models[Art.Of(name)];
        // Rails cross their tile from edge to edge.
        foreach (var name in new[] { "tram-rail-straight", "rail-straight", "rail-crossing" }) AssertThat(Math.Abs(Of(name).Size[2] * Of(name).Scale - 1)).IsLess(.001);
        // The water fits its tower: the same scale, off the ground, narrower, and no higher than the tank.
        Model tower = Of("water-tower"), water = Of("water");
        AssertThat(Math.Abs(water.Scale - tower.Scale)).IsLess(.001);
        AssertThat(water.Low * water.Scale).IsGreater(.3);
        AssertThat(water.Size[0]).IsLess(tower.Size[0]);
        AssertThat((water.Low + water.Size[1]) * water.Scale).IsLess(tower.Height * 1.05);
    }

    // Blocks of flats are compared with each other in FlatsTest, and shops in ShopTest. A block with one entrance is narrower than a house, but taller,
    // and a shop is lower than either: there it's the width of the building that says how much is inside.
    [TestCase]
    public void EachBandIsTallerAndWiderThanTheOneBefore()
    {
        List<Model> Of(int band) => Art.Models.Where(m => m.Band == band).ToList();
        for (var b = 1; b < 8; b++)
        {
            AssertThat(Of(b).Count).IsGreater(0);
            if (Of(b).Any(m => m.Trade != null)) continue;
            if (Of(b).Any(m => m.Flats != null) && Of(b - 1).Any(m => m.Flats != null)) continue;
            AssertThat(Of(b).Min(m => m.Height)).IsGreater(Of(b - 1).Max(m => m.Height));
            if (Of(b).Concat(Of(b - 1)).Any(m => m.Flats != null)) continue;
            AssertThat(Of(b).Min(m => Math.Max(m.Size[0], m.Size[2]) * m.Scale)).IsGreater(Of(b - 1).Max(m => Math.Max(m.Size[0], m.Size[2]) * m.Scale));
        }
    }

    [TestCase]
    public void AClassKeepsItsBuildingAndEveryModelOfASizeIsUsed()
    {
        var used = new HashSet<int>();
        for (var size = 0; size <= Art.Size(Art.Top); size++)
        {
            AssertThat(Art.Building("Win32_Process", size)).IsEqual(Art.Building("Win32_Process", size));
            used.UnionWith(Enumerable.Range(0, 100).Select(n => Art.Building("Class" + n, size)));
        }
        AssertThat(used.Count).IsEqual(Art.Models.Count(m => m.Band != null));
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
            foreach (var n in new[] { 0, 1, 5, 100, 2000 })
            {
                var p = Scenery.House(b, Art.Size(n));
                AssertThat(new Cell((int)p.X, (int)p.Y) == b.At).IsTrue();
                // One that opens never has its front on the far side, where nobody could see in.
                var turned = Art.Models[p.Model].InView != null && Array.IndexOf(Cell.Ways, b.Front - b.At) < 2;
                AssertThat(b.At + Cell.Ways[turned ? (p.Turn + 2) % 4 : p.Turn] == b.Front).IsTrue();
                AssertThat(!turned || p.Turn >= 2).IsTrue();
            }
        }
        foreach (var m in Art.Models.Where(m => m.Band != null)) AssertThat(Math.Max(m.Size[0], m.Size[2]) * m.Scale).IsLess(1);
    }

    // The computer's tower is itself whatever its class counts, stands on its own square, and is taller than anything else. The free models have none.
    [TestCase]
    public void TheComputersTowerIsTheTallest()
    {
        var tower = new Building("Win32_ComputerSystem", new Cell(3, 4), new Cell(3, 5), true);
        if (Art.Computer is not { } n) { AssertThat(Scenery.House(tower, 1).Model).IsEqual(Art.Building(tower.Class, 1)); return; }
        foreach (var size in new[] { 0, 1, Art.Size(Art.Top) }) AssertThat(Scenery.House(tower, size) == new Piece(n, 2, 3, 4)).IsTrue();
        AssertThat(Scenery.House(tower with { Tower = false }, 1).Model == n).IsFalse();
        AssertThat(Scenery.Ground(tower, 1) == null).IsTrue();
        var m = Art.Models[n];
        AssertThat(m.Height).IsGreater(Art.Models.Where(o => o.Band != null).Max(o => o.Height) * 1.4f);
        AssertThat(Math.Max(m.Size[0], m.Size[2]) * m.Scale).IsLess(1);
        // Up there only the tower itself can be pointed at, and not the air over its square.
        AssertThat(m.Covers(.45, .45) && m.Covers(-.45, -.45)).IsTrue();
        var (x, z) = ((m.Narrow![1] + m.Narrow[3]) / 2 * m.Scale, (m.Narrow[2] + m.Narrow[4]) / 2 * m.Scale);
        foreach (var (turn, at) in new[] { (0, (x, z)), (1, (-z, x)), (2, (-x, -z)), (3, (z, -x)) })
        {
            AssertThat(m.Covers(at.Item1, at.Item2, 1, turn)).IsTrue();
            foreach (var corner in new[] { -.45, .45 }) AssertThat(m.Covers(corner, .45, 1, turn) || m.Covers(corner, -.45, 1, turn)).IsFalse();
        }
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
