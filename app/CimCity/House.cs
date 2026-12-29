using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// One thing inside a building: which model, the middle of its foot in metres (Z towards the viewer), how far it's turned
// counterclockwise from above, and how far it's stretched each way before that.
readonly record struct Thing(int Model, float X, float Y, float Z, float Degrees = 0, float Wide = 1, float High = 1, float Deep = 1);

// A room: its left edge, its floor, and which resident lives there. Nobody does in the fourth room of a class with three.
sealed record Room(float X, float Y, int? Resident);

// The inside of a class with one to four instances, with the front off: a furnished room for each of them, and the roof of the
// house it is on the map (#85). No Godot here.
sealed class House
{
    public const int Most = 4;
    public const float RoomWide = 4.8f, FloorHigh = 2.45f, Deep = 3.2f;
    public const float Hall = 3;
    const float Slab = .15f;

    public static bool Fits(int instances) => instances is >= 1 and <= Most;

    public IReadOnlyList<Room> Rooms => _rooms;
    public IReadOnlyList<Thing> Things => _things;   // none in a build without the models for it
    public float Wide { get; }
    public float High { get; }
    readonly List<Room> _rooms = [];
    readonly List<Thing> _things = [];

    // model is the house on the map.
    public House(string name, string model, IReadOnlyList<Resident> residents)
    {
        if (!Fits(residents.Count)) throw new ArgumentException($"{residents.Count} residents don't fit in a house");
        var (sides, floors) = (residents.Count == 1 ? 1 : 2, residents.Count > 2 ? 2 : 1);
        for (var n = 0; n < sides * floors; n++) _rooms.Add(new Room(n % sides * (RoomWide + Hall), n / sides * FloorHigh, n < residents.Count ? n : null));
        (Wide, High) = (sides * RoomWide + (sides - 1) * Hall, floors * FloorHigh);
        if (!Art.HasRooms) return;

        var first = Dice.Seed(3, name);   // so that not every class's first room is the same one
        foreach (var r in _rooms)
        {
            var disk = r.Resident is { } n ? Disk.Of(name, residents[n]) : null;
            Shell(r.X, r.Y, RoomWide, disk is { Far: true } ? "room-wall-far" : "room-wall");
            if (r.Resident is not { } who) continue;
            if (disk is { Full: { } full }) Bookcases(r, (int)Math.Round(full * Squares), who); else Left(r, (int)((first + (ulong)who) % 4));
            Right(r, (int)((first + (ulong)who) % 4));
        }
        for (var floor = 0; sides == 2 && floor < floors; floor++)
        {
            Shell(RoomWide, floor * FloorHigh, Hall, "room-wall");
            if (floor + 1 < floors) Put("stairs", RoomWide + Hall / 2, floor * FloorHigh, -.95f, 0, (Hall - .3f) / 3, FloorHigh / 2.3f);
        }
        var roof = Art.Of("roof-" + model["house-".Length..]);
        var size = Art.Models[roof].Size;
        _things.Add(new Thing(roof, Wide / 2, High, 0, 0, (Wide + .9f) / (float)size[0], sides == 1 ? 1 : 1.25f, (Deep + .7f) / (float)size[2]));
    }

    void Put(string model, float x, float y, float z, float degrees = 0, float wide = 1, float high = 1, float deep = 1) => _things.Add(new Thing(Art.Of(model), x, y, z, degrees, wide, high, deep));

    // The back, the two sides and the floor. The walls come in pieces of two metres.
    void Shell(float x, float y, float wide, string wall)
    {
        var pieces = (int)MathF.Round(wide / 2);
        for (var n = 0; n < pieces; n++) Put(wall, x + (n + .5f) * wide / pieces, y, -Deep / 2, -90, deep: wide / pieces / 2);
        foreach (var z in new[] { -Deep / 4, Deep / 4 })
        {
            Put(wall, x + .04f, y, z, 0, deep: Deep / 4);
            Put(wall, x + wide - .04f, y, z, 180, deep: Deep / 4);
        }
        Put("room-floor", x + wide / 2, y - Slab, 0, 0, wide / 2, Slab / .03f, Deep / 2 + .02f);
    }

    // ---------- furniture. It means nothing, except for the books ----------

    const int Squares = 20, Across = 5;   // in five bookcases side by side

    void Bookcases(Room r, int full, int who)
    {
        for (var n = 0; n < Across; n++) Put("bookcase", r.X + .45f + n * .375f, r.Y, -1.33f);
        for (var n = 0; n < full; n++) Put((n * 7 + who) % 2 == 0 ? "books-a" : "books-b", r.X + .45f + n % Across * .375f, r.Y + .06f + n / Across * .405f, -1.28f, 0, 1.55f, 1.55f, 1.55f);
    }

    void Left(Room r, int set)
    {
        void At(string model, float x, float z, float degrees = 0, float up = 0) => Put(model, r.X + x, r.Y + up, z, degrees);
        switch (set)
        {
            case 0: At("cupboard", .65f, -1.35f); At("tall-plant", 1.65f, -1.2f); break;
            case 1: At("tall-plant", .5f, -1.2f); At("armchair", 1.5f, -.8f); break;
            case 2: At("cupboard", .65f, -1.35f); At("cupboard", 1.6f, -1.35f); break;
            default: At("low-table", 1.2f, -1.1f); At("plant", 1.2f, -1.1f, 0, .4f); break;
        }
    }

    void Right(Room r, int set)
    {
        void At(string model, float x, float z, float degrees = 0, float up = 0, float size = 1) => Put(model, r.X + x, r.Y + up, z, degrees, size, size, size);
        switch (set)
        {
            case 0: At("desk", 3.55f, -1.05f); At("monitor", 3.55f, -1.1f, 0, .95f, 1.3f); At("keyboard", 3.55f, -.85f, 0, .955f); At("chair", 3.6f, -.2f, 160); break;
            case 1: At("bed", 3.5f, -.5f, -90); At("lamp", 2.28f, -1.2f); break;
            case 2: At("sofa", 3.5f, -.95f); At("low-table", 3.5f, .3f); At("plant", 3.5f, .3f, 0, .4f); break;
            default: At("tv-table", 3.5f, -1.2f); At("tv", 3.5f, -1.2f, 0, .4f, 1.35f); At("armchair", 2.85f, .3f, 180); At("armchair", 4.0f, .3f, 180); break;
        }
    }

    // ---------- what a resident is called, and what's worth saying about it ----------

    static readonly string[] Names = ["DisplayName", "FriendlyName", "Name", "Caption", "DeviceID", "InstanceID"];

    public static string Title(string name, Resident r, int number)
    {
        // The operating system's name goes on with its folder and its partition.
        string? Best(IEnumerable<string> properties) => properties.Select(p => Resident.Text(r[p]).Split('|')[0].Trim()).FirstOrDefault(t => t != "");
        var title = Best(Names) ?? Best(r.Keys) ?? $"Number {number + 1}";
        return Disk.Of(name, r) is { Label: { Length: > 0 } label } ? $"{title}  {label}" : title;
    }

    public static string Note(string name, Resident r)
    {
        if (Disk.Of(name, r) is not { } d) return "";
        // Never 100% while there's room left.
        var says = d.Full is { } full ? $"{(d.Free > 0 ? Math.Min(99, Math.Round(full * 100)) : 100)}% full, {Bytes(d.Free)} free" : "Nothing in it";
        return d.Far ? "Network, " + (d.Full == null ? "not connected" : says) : says;
    }

    // What the furniture of this class says, or nothing.
    public static string Legend(string name) => Disk.Has(name) ? "Each full square of a bookcase is 5% of the disk. Yellow walls are a disk on the network." : "";

    // As Windows' Explorer counts: 1 KB is 1,024 bytes.
    static string Bytes(ulong n)
    {
        if (n < 1024) return $"{n} bytes";
        var (size, unit) = (n / 1024.0, 0);
        while (size >= 1024 && unit < 4) (size, unit) = (size / 1024, unit + 1);
        var number = size < 10 ? (Math.Floor(size * 10) / 10).ToString("F1", CultureInfo.CurrentCulture) : Math.Floor(size).ToString("F0", CultureInfo.CurrentCulture);
        return $"{number} {new[] { "KB", "MB", "GB", "TB", "PB" }[unit]}";
    }

    // A disk, from either class that has them. Full is a share, or null when there's no disk in the drive.
    sealed record Disk(double? Full, ulong Free, string Label, bool Far)
    {
        static (string size, string label)? Fields(string name) => name.ToLowerInvariant() switch { "win32_logicaldisk" => ("Size", "VolumeName"), "win32_volume" => ("Capacity", "Label"), _ => null };
        public static bool Has(string name) => Fields(name) != null;

        public static Disk? Of(string name, Resident r)
        {
            if (Fields(name) is not { } f) return null;
            double? full = r[f.size] is ulong size and > 0 && r["FreeSpace"] is ulong left ? Math.Clamp(1 - left / (double)size, 0, 1) : null;
            return new Disk(full, r["FreeSpace"] as ulong? ?? 0, Resident.Text(r[f.label]).Trim(), r["DriveType"] is uint and 4);
        }
    }
}
