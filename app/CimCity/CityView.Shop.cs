// What stands in a shop or in the warehouse (#85). There can be thousands of products, so each kind is one MultiMesh, and a question only changes
// their colours.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class CityView
{
    // The Compatibility renderer multiplies the colours as they look, and not as light: there the same number is far darker.
    static readonly bool AsItLooks = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
    static readonly Color Dark = AsItLooks ? new(.3f, .3f, .33f) : new(.1f, .1f, .12f), Blue = new(.25f, .6f, 1.6f);

    readonly List<(MultiMesh Many, int[] Goods)> _stock = [];
    readonly List<GeometryInstance3D> _shelves = [];
    bool[] _lit = [];

    internal Shop? Shop => _house as Shop;
    internal Vector2 Spot(float x, float y, float z) => InPicture(new Vector3(x, y, z));
    internal bool IsLit(int good) => _lit[good];

    void Stock(Shop shop)
    {
        MultiMesh Bring(int model, int count, bool coloured)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = coloured, Mesh = MeshOf(model), InstanceCount = count };
            if (coloured) for (var s = 0; s < many.Mesh.GetSurfaceCount(); s++) ((BaseMaterial3D)many.Mesh.SurfaceGetMaterial(s)).VertexColorUseAsAlbedo = true;
            var node = new MultiMeshInstance3D { Multimesh = many, Visible = _time > Flight };
            _port.AddChild(node);
            _visit.Add(node);
            _shelves.Add(node);
            _within.Add((node, Vector3.Zero));
            return many;
        }
        Transform3D Place(float x, float y, float z, float degrees) => _place * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(degrees)), new Vector3(x, y, z));

        var shelves = Bring(shop.Stand, shop.Shelves.Count, false);
        for (var n = 0; n < shop.Shelves.Count; n++) shelves.SetInstanceTransform(n, shop.Shelves[n] is var s ? Place(s.X, 0, s.Z, s.Degrees) : default);
        foreach (var kind in Enumerable.Range(0, shop.Goods.Count).GroupBy(n => shop.Goods[n].Model))
        {
            var all = kind.ToArray();
            var many = Bring(kind.Key, all.Length, true);
            for (var n = 0; n < all.Length; n++) many.SetInstanceTransform(n, shop.Goods[all[n]] is var g ? Place(g.X, g.Y, g.Z, g.Degrees) : default);
            _stock.Add((many, all));
        }
        Light(null, null);
    }

    // The same shop with everything on other shelves.
    internal void Restock(Shop shop)
    {
        foreach (var n in _shelves) { _visit.Remove(n); n.QueueFree(); }
        _within.RemoveAll(w => _shelves.Contains(w.node));
        _shelves.Clear();
        _stock.Clear();
        _house = shop;
        Stock(shop);
        Posed?.Invoke();
    }

    // Which products keep their colour, or null for all of them, and the one that's chosen.
    internal void Light(Func<Good, bool>? on, int? chosen)
    {
        if (Shop is not { } shop) return;
        _lit = [.. shop.Goods.Select(g => on == null || on(g))];
        foreach (var (many, goods) in _stock) for (var n = 0; n < goods.Length; n++) many.SetInstanceColor(n, goods[n] == chosen ? Blue : _lit[goods[n]] ? Colors.White : Dark);
        Redraw();
    }

    // The product under a point: the first one that the line of sight comes close to.
    int? GoodAt(Shop shop, Vector3 from, Vector3 way)
    {
        (int, float)? best = null;
        way = way.Normalized();
        for (var n = 0; n < shop.Goods.Count; n++)
        {
            var g = shop.Goods[n];
            var (middle, size) = n < shop.OnTheFloor ? (.22f, .34f) : shop.IsWarehouse ? (.15f, .22f) : (.13f, .14f);
            var to = new Vector3(g.X, g.Y + middle, g.Z) - from;
            var far = to.Dot(way);
            if ((to - way * far).Length() < size && (best is not { } b || far < b.Item2)) best = (n, far);
        }
        return best?.Item1;
    }
}
